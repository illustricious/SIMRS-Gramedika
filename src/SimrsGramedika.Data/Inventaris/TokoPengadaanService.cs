using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

/// <summary>Barang toko untuk pengadaan: HBeli harga beli terakhir, Dasar harga pokok, lalu tiga tingkat harga jual.</summary>
public sealed record TokoBarangBeli(string Kode, string Nama, string Satuan, double HBeli, double Dasar, double Distributor, double Grosir, double Retail, double Stok);

/// <summary>Satu baris pengadaan. Bila UbahHarga, harga pokok dan tiga harga jual barang diganti (Khanza: perlu hak toko_barang).</summary>
public sealed record TokoBeliBaris(string Kode, double Jumlah, double Harga, double DiskonPersen, bool UbahHarga, double Dasar, double Distributor, double Grosir, double Retail);

public sealed record TokoBeliHeader(string Suplier, string Nip, DateTime Tanggal, string NamaAkunBayar, double PpnPersen, double Meterai);

/// <summary>
/// Pengadaan barang toko (legacy TokoPembelian): faktur + detail, stok bertambah, riwayat 'Pengadaan', harga barang opsional,
/// dan jurnal (debit Pengadaan_Toko + meterai, debit PPN_Masukan, kredit akun bayar). Satu transaksi.
/// Beda dari Khanza: harga pokok dan harga jual awalnya terisi harga barang sekarang (Java mengisi 0, sehingga lupa mengisi berarti harga jadi 0).
/// </summary>
public class TokoPengadaanService(DatabaseSettings settings)
{
    public static (double Subtotal, double Potongan, double Total, double Ppn, double Tagihan) Hitung(IEnumerable<TokoBeliBaris> baris, double ppnPersen, double meterai)
        => LogistikPengadaanService.Hitung(baris.Select(b => new LogistikBeliBaris(b.Kode, b.Jumlah, b.Harga, b.DiskonPersen, b.UbahHarga)), ppnPersen, meterai);

    public async Task<string> NomorBerikutnyaAsync(DateTime t)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(no_faktur,3),SIGNED)),0) FROM tokopembelian WHERE tgl_beli=@p0",
            "PT" + t.ToString("yyyyMMdd"), 3, t.Date);
    }

    public async Task<(List<(string Kode, string Nama)> Suplier, List<string> AkunBayar)> ReferensiAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        var sup = (await db.QueryAsync("SELECT kode_suplier,nama_suplier FROM tokosuplier ORDER BY nama_suplier")).Select(r => (r.S("kode_suplier"), r.S("nama_suplier"))).ToList();
        var akun = (await db.QueryAsync("SELECT nama_bayar FROM akun_bayar ORDER BY nama_bayar")).Select(r => r.S("nama_bayar")).ToList();
        return (sup, akun);
    }

    public async Task<List<TokoBarangBeli>> BarangAsync(string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        var like = "%" + (cari ?? "").Trim() + "%";
        var rows = await db.QueryAsync("""
            SELECT kode_brng,nama_brng,kode_sat,h_beli,dasar,distributor,grosir,retail,stok FROM tokobarang
            WHERE status='1' AND (kode_brng LIKE @p0 OR nama_brng LIKE @p0 OR jenis LIKE @p0) ORDER BY nama_brng LIMIT 500
            """, like);
        double D(Row r, string c) => Convert.ToDouble(r[c] ?? 0d);
        return rows.Select(r => new TokoBarangBeli(r.S("kode_brng"), r.S("nama_brng"), r.S("kode_sat"), D(r, "h_beli"), D(r, "dasar"), D(r, "distributor"), D(r, "grosir"), D(r, "retail"), D(r, "stok"))).ToList();
    }

    /// <summary>Mengembalikan no_faktur baru. petugas = kode login yang dicatat di riwayat dan keterangan jurnal.</summary>
    public async Task<string> SimpanAsync(TokoBeliHeader h, IReadOnlyList<TokoBeliBaris> baris, string petugas, bool boleUbahHarga)
    {
        if (string.IsNullOrWhiteSpace(h.Suplier)) throw new ArgumentException("Suplier wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.Nip)) throw new ArgumentException("Petugas wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.NamaAkunBayar)) throw new ArgumentException("Akun bayar wajib diisi.");
        if (h.Meterai < 0 || h.PpnPersen < 0) throw new ArgumentException("PPN dan meterai tidak boleh negatif.");
        var dipakai = baris.Where(b => b.Jumlah > 0).ToList();
        if (dipakai.Count == 0) throw new ArgumentException("Belum ada barang yang dibeli.");
        if (dipakai.Any(b => b.Harga < 0 || b.DiskonPersen < 0 || b.DiskonPersen > 100)) throw new ArgumentException("Harga atau diskon tidak valid.");
        if (dipakai.Any(b => b.UbahHarga && (b.Dasar < 0 || b.Distributor < 0 || b.Grosir < 0 || b.Retail < 0))) throw new ArgumentException("Harga barang tidak boleh negatif.");
        if (dipakai.GroupBy(b => b.Kode).Any(g => g.Count() > 1)) throw new ArgumentException("Satu barang hanya boleh satu baris per faktur.");
        var t = Hitung(dipakai, h.PpnPersen, h.Meterai);
        if (t.Total <= 0) throw new ArgumentException("Total pembelian harus lebih dari 0.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var akunBayar = await db.StrAsync("SELECT kd_rek FROM akun_bayar WHERE nama_bayar=@p0", h.NamaAkunBayar);
            if (string.IsNullOrEmpty(akunBayar)) throw new InvalidOperationException($"Akun bayar {h.NamaAkunBayar} belum punya rekening.");
            if (string.IsNullOrEmpty(await db.StrAsync("SELECT kode_suplier FROM tokosuplier WHERE kode_suplier=@p0", h.Suplier)))
                throw new InvalidOperationException($"Suplier {h.Suplier} tidak ditemukan.");
            var no = await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(no_faktur,3),SIGNED)),0) FROM tokopembelian WHERE tgl_beli=@p0",
                "PT" + h.Tanggal.ToString("yyyyMMdd"), 3, h.Tanggal.Date);
            await db.ExecAsync("""
                INSERT INTO tokopembelian(no_faktur,kode_suplier,nip,tgl_beli,subtotal,potongan,total,ppn,meterai,tagihan,kd_rek)
                VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10)
                """, no, h.Suplier, h.Nip, h.Tanggal.Date, t.Subtotal, t.Potongan, t.Total, t.Ppn, h.Meterai, t.Tagihan, akunBayar);
            foreach (var l in dipakai)
            {
                var b = await db.FirstAsync("SELECT kode_sat, stok FROM tokobarang WHERE kode_brng=@p0 FOR UPDATE", l.Kode)
                    ?? throw new InvalidOperationException($"Barang {l.Kode} tidak ditemukan.");
                var sub = l.Jumlah * l.Harga;
                var besar = Math.Round(sub * l.DiskonPersen / 100, MidpointRounding.AwayFromZero);
                var stok = Convert.ToDouble(b["stok"] ?? 0d);
                await db.ExecAsync("INSERT INTO toko_detail_beli(no_faktur,kode_brng,kode_sat,jumlah,harga,subtotal,dis,besardis,total) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8)",
                    no, l.Kode, b.S("kode_sat"), l.Jumlah, l.Harga, sub, l.DiskonPersen, besar, sub - besar);
                await db.ExecAsync("""
                    INSERT INTO toko_riwayat_barang(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
                    VALUES(@p0,@p1,@p2,0,@p3,'Pengadaan',CURRENT_DATE(),CURRENT_TIME(),@p4,'Simpan')
                    """, l.Kode, stok, l.Jumlah, stok + l.Jumlah, petugas);
                await db.ExecAsync("UPDATE tokobarang SET stok=stok+@p0 WHERE kode_brng=@p1", l.Jumlah, l.Kode);
                if (l.UbahHarga && boleUbahHarga)
                    await db.ExecAsync("UPDATE tokobarang SET dasar=@p0,h_beli=@p1,distributor=@p2,grosir=@p3,retail=@p4 WHERE kode_brng=@p5",
                        l.Dasar, l.Harga + h.PpnPersen / 100 * l.Harga, l.Distributor, l.Grosir, l.Retail, l.Kode);
            }
            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
            List<JurnalLine> jurnal = [new(akun.GetValueOrDefault("Pengadaan_Toko", ""), "PERSEDIAAN BARANG TOKO", t.Total + h.Meterai, 0)];
            if (t.Ppn > 0) jurnal.Add(new(akun.GetValueOrDefault("PPN_Masukan", ""), "PPN Masukan Toko", t.Ppn, 0));
            jurnal.Add(new(akunBayar, "KAS KELUAR", 0, t.Total + t.Ppn + h.Meterai));
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, "PEMBELIAN BARANG TOKO, OLEH " + petugas, jurnal);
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
        return await db.QueryAsync("""
            SELECT h.no_faktur,h.tgl_beli,s.nama_suplier,p.nama AS petugas,x.kode_brng,b.nama_brng,x.jumlah,x.harga,x.dis,x.total,h.total AS total_faktur,h.ppn,h.meterai,h.tagihan
            FROM tokopembelian h JOIN toko_detail_beli x ON x.no_faktur=h.no_faktur
            LEFT JOIN tokobarang b ON b.kode_brng=x.kode_brng LEFT JOIN tokosuplier s ON s.kode_suplier=h.kode_suplier LEFT JOIN petugas p ON p.nip=h.nip
            WHERE h.tgl_beli BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_faktur,s.nama_suplier,p.nama,x.kode_brng,b.nama_brng) LIKE @p2
            ORDER BY h.tgl_beli DESC,h.no_faktur DESC,b.nama_brng LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }
}
