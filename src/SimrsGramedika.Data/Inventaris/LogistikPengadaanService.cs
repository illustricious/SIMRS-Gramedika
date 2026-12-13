using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

/// <summary>One purchase line. DiskonPersen is the per-line discount; UbahHarga also updates the barang price (Khanza: needs the barang right).</summary>
public sealed record LogistikBeliBaris(string Kode, double Jumlah, double Harga, double DiskonPersen, bool UbahHarga);

public sealed record LogistikBeliHeader(string Suplier, string Nip, DateTime Tanggal, string NamaAkunBayar, double PpnPersen, double Meterai);

/// <summary>
/// Pengadaan (pembelian) barang non medis / dapur (legacy IPSRSPembelian, DapurPembelian): header + detail, stock raised,
/// riwayat 'Pengadaan', optional barang price update, and the journal (debit Pengadaan_* + meterai, debit PPN_Masukan,
/// credit the akun bayar). Totals are recomputed here with Khanza's rounding, one transaction.
/// </summary>
public class LogistikPengadaanService(DatabaseSettings settings, LogistikGudang gudang)
{
    private bool Dapur => gudang == LogistikGudang.Dapur;
    private string Prefix => Dapur ? "dapur" : "ipsrs";
    private string Barang => Prefix + "barang";
    private string Header => Prefix + "pembelian";
    private string Detail => Prefix + "detailbeli";
    private string Suplier => Prefix + "suplier";
    private string Riwayat => Dapur ? "dapur_riwayat_barang" : "ipsrs_riwayat_barang";

    /// <summary>Khanza's grid maths: subtotal = jumlah*harga, besardis = round(subtotal*dis/100), total = subtotal-besardis; ppn = round(ppn%*total).</summary>
    public static (double Subtotal, double Potongan, double Total, double Ppn, double Tagihan) Hitung(IEnumerable<LogistikBeliBaris> baris, double ppnPersen, double meterai)
    {
        double sub = 0, pot = 0;
        foreach (var b in baris.Where(b => b.Jumlah > 0))
        {
            var s = b.Jumlah * b.Harga;
            sub += s;
            pot += Math.Round(s * b.DiskonPersen / 100, MidpointRounding.AwayFromZero);
        }
        var ttl = sub - pot;
        var ppn = Math.Round(ppnPersen / 100 * ttl, MidpointRounding.AwayFromZero);
        return (sub, pot, ttl, ppn, ttl + ppn + meterai);
    }

    public async Task<string> NomorBerikutnyaAsync(DateTime t)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_faktur,3),SIGNED)),0) FROM {Header} WHERE tgl_beli=@p0",
            (Dapur ? "PD" : "PI") + t.ToString("yyyyMMdd"), 3, t.Date);
    }

    public async Task<(List<(string Kode, string Nama)> Suplier, List<string> AkunBayar)> ReferensiAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        var sup = (await db.QueryAsync($"SELECT kode_suplier,nama_suplier FROM {Suplier} ORDER BY nama_suplier"))
            .Select(r => (r.S("kode_suplier"), r.S("nama_suplier"))).ToList();
        var akun = (await db.QueryAsync("SELECT nama_bayar FROM akun_bayar ORDER BY nama_bayar")).Select(r => r.S("nama_bayar")).ToList();
        return (sup, akun);
    }

    public async Task<List<LogistikOpnameBaris>> BarangAsync(string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        var like = "%" + (cari ?? "").Trim() + "%";
        var rows = await db.QueryAsync($"""
            SELECT kode_brng, nama_brng, COALESCE(jenis,'') AS jenis, kode_sat, harga, stok FROM {Barang}
            WHERE status='1' AND (kode_brng LIKE @p0 OR nama_brng LIKE @p0 OR jenis LIKE @p0) ORDER BY nama_brng LIMIT 500
            """, like);
        return rows.Select(r => new LogistikOpnameBaris(r.S("kode_brng"), r.S("nama_brng"), r.S("jenis"), r.S("kode_sat"),
            Convert.ToDouble(r["harga"] ?? 0d), Convert.ToDouble(r["stok"] ?? 0d))).ToList();
    }

    /// <summary>Returns the new no_faktur. petugas = akses.getkode() recorded in riwayat and the journal text.</summary>
    public async Task<string> SimpanAsync(LogistikBeliHeader h, IReadOnlyList<LogistikBeliBaris> baris, string petugas, bool boleUbahHarga)
    {
        if (string.IsNullOrWhiteSpace(h.Suplier)) throw new ArgumentException("Suplier wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.Nip)) throw new ArgumentException("Petugas wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.NamaAkunBayar)) throw new ArgumentException("Akun bayar wajib diisi.");
        if (h.Meterai < 0 || h.PpnPersen < 0) throw new ArgumentException("PPN dan meterai tidak boleh negatif.");
        var dipakai = baris.Where(b => b.Jumlah > 0).ToList();
        if (dipakai.Count == 0) throw new ArgumentException("Belum ada barang yang dibeli.");
        if (dipakai.Any(b => b.Harga < 0 || b.DiskonPersen < 0 || b.DiskonPersen > 100)) throw new ArgumentException("Harga atau diskon tidak valid.");
        if (dipakai.GroupBy(b => b.Kode).Any(g => g.Count() > 1)) throw new ArgumentException("Satu barang hanya boleh satu baris per faktur.");
        var t = Hitung(dipakai, h.PpnPersen, h.Meterai);
        if (t.Total <= 0) throw new ArgumentException("Total pembelian harus lebih dari 0.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var akunBayar = await db.StrAsync("SELECT kd_rek FROM akun_bayar WHERE nama_bayar=@p0", h.NamaAkunBayar);
            if (string.IsNullOrEmpty(akunBayar)) throw new InvalidOperationException($"Akun bayar {h.NamaAkunBayar} belum punya rekening.");
            var no = await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_faktur,3),SIGNED)),0) FROM {Header} WHERE tgl_beli=@p0",
                (Dapur ? "PD" : "PI") + h.Tanggal.ToString("yyyyMMdd"), 3, h.Tanggal.Date);
            await db.ExecAsync($"""
                INSERT INTO {Header}(no_faktur,kode_suplier,nip,tgl_beli,subtotal,potongan,total,ppn,meterai,tagihan,kd_rek)
                VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10)
                """, no, h.Suplier, h.Nip, h.Tanggal.Date, t.Subtotal, t.Potongan, t.Total, t.Ppn, h.Meterai, t.Tagihan, akunBayar);
            foreach (var l in dipakai)
            {
                var b = await db.FirstAsync($"SELECT nama_brng, kode_sat, stok FROM {Barang} WHERE kode_brng=@p0 FOR UPDATE", l.Kode)
                    ?? throw new InvalidOperationException($"Barang {l.Kode} tidak ditemukan.");
                var sub = l.Jumlah * l.Harga;
                var besar = Math.Round(sub * l.DiskonPersen / 100, MidpointRounding.AwayFromZero);
                var total = sub - besar;
                var stok = Convert.ToDouble(b["stok"] ?? 0d);
                await db.ExecAsync($"INSERT INTO {Detail}(no_faktur,kode_brng,kode_sat,jumlah,harga,subtotal,dis,besardis,total) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8)",
                    no, l.Kode, b.S("kode_sat"), l.Jumlah, l.Harga, sub, l.DiskonPersen, besar, total);
                await db.ExecAsync($"""
                    INSERT INTO {Riwayat}(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
                    VALUES(@p0,@p1,@p2,0,@p3,'Pengadaan',CURRENT_DATE(),CURRENT_TIME(),@p4,'Simpan')
                    """, l.Kode, stok, l.Jumlah, stok + l.Jumlah, petugas);
                await db.ExecAsync($"UPDATE {Barang} SET stok=stok+@p0 WHERE kode_brng=@p1", l.Jumlah, l.Kode);
                if (l.UbahHarga && boleUbahHarga)
                {
                    var hargaDiskon = total / l.Jumlah;
                    await db.ExecAsync($"UPDATE {Barang} SET harga=@p0 WHERE kode_brng=@p1", hargaDiskon + h.PpnPersen / 100 * hargaDiskon, l.Kode);
                }
            }
            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
            List<JurnalLine> jurnal = [new(akun.GetValueOrDefault(Dapur ? "Pengadaan_Dapur" : "Pengadaan_Ipsrs", ""), "PEMBELIAN", t.Total + h.Meterai, 0)];
            if (t.Ppn > 0) jurnal.Add(new(akun.GetValueOrDefault("PPN_Masukan", ""), Dapur ? "PPN Masukan Dapur" : "PPN Masukan IPSRS", t.Ppn, 0));
            jurnal.Add(new(akunBayar, "KAS KELUAR", 0, t.Total + t.Ppn + h.Meterai));
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no,
                (Dapur ? "PEMBELIAN BARANG DAPUR KERING & BASAH " : "PEMBELIAN BARANG NON MEDIS DAN PENUNJANG(LAB & RAD) ") + ", OLEH " + petugas, jurnal);
            await db.CommitAsync();
            return no;
        }
        catch
        {
            await db.DisposeTxAsync();
            throw;
        }
    }

    public async Task<List<Row>> DaftarAsync(DateTime dari, DateTime sampai, string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT h.no_faktur,h.tgl_beli,s.nama_suplier,p.nama AS petugas,x.kode_brng,b.nama_brng,x.jumlah,x.harga,x.dis,x.total,h.total AS total_faktur,h.ppn,h.meterai,h.tagihan
            FROM {Header} h JOIN {Detail} x ON x.no_faktur=h.no_faktur
            LEFT JOIN {Barang} b ON b.kode_brng=x.kode_brng LEFT JOIN {Suplier} s ON s.kode_suplier=h.kode_suplier LEFT JOIN petugas p ON p.nip=h.nip
            WHERE h.tgl_beli BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_faktur,s.nama_suplier,p.nama,x.kode_brng,b.nama_brng) LIKE @p2
            ORDER BY h.tgl_beli DESC,h.no_faktur DESC,b.nama_brng LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }
}
