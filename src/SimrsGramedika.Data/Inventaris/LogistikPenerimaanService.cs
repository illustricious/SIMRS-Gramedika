using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

public sealed record LogistikTerimaHeader(string NoOrder, string Suplier, string Nip, DateTime TglPesan, DateTime TglFaktur, DateTime TglTempo, double PpnPersen, double Meterai);

/// <summary>One line of a surat pemesanan, ready to be received.</summary>
public sealed record LogistikSuratBaris(LogistikOpnameBaris Item, double Jumlah, double Harga, double DiskonPersen);

public sealed record LogistikSuratIsi(string Suplier, double Meterai, double PpnPersen, List<LogistikSuratBaris> Baris);

/// <summary>
/// Penerimaan barang non medis / dapur (legacy IPSRSPemesanan, DapurPemesanan): faktur masuk dari suplier berdasarkan surat
/// pemesanan. Header + detail, stok naik, riwayat 'Penerimaan', harga barang opsional, jurnal (debit Penerimaan_* + meterai,
/// debit PPN_Masukan, kredit Kontra_Penerimaan_* = hutang). Status faktur 'Belum Dibayar'; dilunasi di Bayar Pemesanan.
/// </summary>
public class LogistikPenerimaanService(DatabaseSettings settings, LogistikGudang gudang)
{
    private bool Dapur => gudang == LogistikGudang.Dapur;
    private string Prefix => Dapur ? "dapur" : "ipsrs";
    private string Barang => Prefix + "barang";
    private string Header => Prefix + "pemesanan";
    private string Detail => Prefix + "detailpesan";
    private string Suplier => Prefix + "suplier";
    private string Riwayat => Dapur ? "dapur_riwayat_barang" : "ipsrs_riwayat_barang";
    private string Surat => Dapur ? "surat_pemesanan_dapur" : "surat_pemesanan_non_medis";
    private string SuratDetail => Dapur ? "detail_surat_pemesanan_dapur" : "detail_surat_pemesanan_non_medis";
    private string NoPrefix => Dapur ? "PD" : "PNM";

    public async Task<string> NomorBerikutnyaAsync(DateTime t)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_faktur,3),SIGNED)),0) FROM {Header} WHERE tgl_pesan=@p0",
            NoPrefix + t.ToString("yyyyMMdd"), 3, t.Date);
    }

    public async Task<List<(string Kode, string Nama)>> SuplierAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync($"SELECT kode_suplier,nama_suplier FROM {Suplier} ORDER BY nama_suplier"))
            .Select(r => (r.S("kode_suplier"), r.S("nama_suplier"))).ToList();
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

    /// <summary>Surat pemesanan yang masih menunggu barang (status 'Proses Pesan').</summary>
    public async Task<List<(string No, string Label)>> SuratTerbukaAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        var rows = await db.QueryAsync($"""
            SELECT s.no_pemesanan, s.tanggal, COALESCE(p.nama_suplier,'') AS nama_suplier, s.tagihan FROM {Surat} s
            LEFT JOIN {Suplier} p ON p.kode_suplier=s.kode_suplier WHERE s.status='Proses Pesan' ORDER BY s.tanggal DESC, s.no_pemesanan DESC LIMIT 300
            """);
        return rows.Select(r => (r.S("no_pemesanan"), $"{r.S("no_pemesanan")} · {r.S("nama_suplier")}")).ToList();
    }

    /// <summary>Legacy tampil(noorder): suplier, meterai, and lines (jumlah, h_pesan, dis) of the surat.</summary>
    public async Task<LogistikSuratIsi> BacaSuratAsync(string noPemesanan)
    {
        await using var db = await Db.OpenAsync(settings);
        var h = await db.FirstAsync($"SELECT kode_suplier, meterai, ppn, total FROM {Surat} WHERE no_pemesanan=@p0", noPemesanan)
            ?? throw new InvalidOperationException($"Surat pemesanan {noPemesanan} tidak ditemukan.");
        var total = Convert.ToDouble(h["total"] ?? 0d);
        var ppn = Convert.ToDouble(h["ppn"] ?? 0d);
        var rows = await db.QueryAsync($"""
            SELECT d.kode_brng, b.nama_brng, COALESCE(b.jenis,'') AS jenis, d.kode_sat, b.harga, b.stok, d.jumlah, d.h_pesan, d.dis
            FROM {SuratDetail} d JOIN {Barang} b ON b.kode_brng=d.kode_brng WHERE d.no_pemesanan=@p0 ORDER BY b.nama_brng
            """, noPemesanan);
        var baris = rows.Select(r => new LogistikSuratBaris(
            new LogistikOpnameBaris(r.S("kode_brng"), r.S("nama_brng"), r.S("jenis"), r.S("kode_sat"), Convert.ToDouble(r["harga"] ?? 0d), Convert.ToDouble(r["stok"] ?? 0d)),
            Convert.ToDouble(r["jumlah"] ?? 0d), Convert.ToDouble(r["h_pesan"] ?? 0d), Convert.ToDouble(r["dis"] ?? 0d))).ToList();
        return new LogistikSuratIsi(h.S("kode_suplier"), Convert.ToDouble(h["meterai"] ?? 0d), total > 0 ? Math.Round(ppn / total * 100, 2) : 11, baris);
    }

    /// <summary>Returns the new no_faktur. petugas = akses.getkode() recorded in riwayat and the journal text.</summary>
    public async Task<string> SimpanAsync(LogistikTerimaHeader h, IReadOnlyList<LogistikBeliBaris> baris, string petugas, bool boleUbahHarga)
    {
        if (string.IsNullOrWhiteSpace(h.NoOrder)) throw new ArgumentException("No. order wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.Suplier)) throw new ArgumentException("Suplier wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.Nip)) throw new ArgumentException("Petugas wajib diisi.");
        if (h.Meterai < 0 || h.PpnPersen < 0) throw new ArgumentException("PPN dan meterai tidak boleh negatif.");
        var dipakai = baris.Where(b => b.Jumlah > 0).ToList();
        if (dipakai.Count == 0) throw new ArgumentException("Belum ada barang yang diterima.");
        if (dipakai.Any(b => b.Harga < 0 || b.DiskonPersen < 0 || b.DiskonPersen > 100)) throw new ArgumentException("Harga atau diskon tidak valid.");
        if (dipakai.GroupBy(b => b.Kode).Any(g => g.Count() > 1)) throw new ArgumentException("Satu barang hanya boleh satu baris per faktur.");
        var t = LogistikPengadaanService.Hitung(dipakai, h.PpnPersen, h.Meterai);
        if (t.Total <= 0) throw new ArgumentException("Total penerimaan harus lebih dari 0.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var no = await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_faktur,3),SIGNED)),0) FROM {Header} WHERE tgl_pesan=@p0",
                NoPrefix + h.TglPesan.ToString("yyyyMMdd"), 3, h.TglPesan.Date);
            await db.ExecAsync($"""
                INSERT INTO {Header}(no_faktur,no_order,kode_suplier,nip,tgl_pesan,tgl_faktur,tgl_tempo,total1,potongan,total2,ppn,meterai,tagihan,status)
                VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,'Belum Dibayar')
                """, no, h.NoOrder.Trim(), h.Suplier, h.Nip, h.TglPesan.Date, h.TglFaktur.Date, h.TglTempo.Date,
                t.Subtotal, t.Potongan, t.Total, t.Ppn, h.Meterai, t.Tagihan);
            foreach (var l in dipakai)
            {
                var b = await db.FirstAsync($"SELECT kode_sat, stok FROM {Barang} WHERE kode_brng=@p0 FOR UPDATE", l.Kode)
                    ?? throw new InvalidOperationException($"Barang {l.Kode} tidak ditemukan.");
                var sub = l.Jumlah * l.Harga;
                var besar = Math.Round(sub * l.DiskonPersen / 100, MidpointRounding.AwayFromZero);
                var total = sub - besar;
                var stok = Convert.ToDouble(b["stok"] ?? 0d);
                await db.ExecAsync($"INSERT INTO {Detail}(no_faktur,kode_brng,kode_sat,jumlah,harga,subtotal,dis,besardis,total) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8)",
                    no, l.Kode, b.S("kode_sat"), l.Jumlah, l.Harga, sub, l.DiskonPersen, besar, total);
                await db.ExecAsync($"""
                    INSERT INTO {Riwayat}(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
                    VALUES(@p0,@p1,@p2,0,@p3,'Penerimaan',CURRENT_DATE(),CURRENT_TIME(),@p4,'Simpan')
                    """, l.Kode, stok, l.Jumlah, stok + l.Jumlah, petugas);
                await db.ExecAsync($"UPDATE {Barang} SET stok=stok+@p0 WHERE kode_brng=@p1", l.Jumlah, l.Kode);
                if (l.UbahHarga && boleUbahHarga)
                {
                    var hargaDiskon = total / l.Jumlah;
                    await db.ExecAsync($"UPDATE {Barang} SET harga=@p0 WHERE kode_brng=@p1", hargaDiskon + h.PpnPersen / 100 * hargaDiskon, l.Kode);
                }
            }
            // Khanza: non medis reads all three accounts from set_akun; dapur reads PPN_Masukan from set_akun and the other two from set_akun2.
            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
            var akun2 = Dapur ? await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun2") : akun;
            var persediaan = akun2.GetValueOrDefault(Dapur ? "Penerimaan_Dapur" : "Penerimaan_NonMedis", "");
            var hutang = akun2.GetValueOrDefault(Dapur ? "Kontra_Penerimaan_Dapur" : "Kontra_Penerimaan_NonMedis", "");
            List<JurnalLine> jurnal = [new(persediaan, Dapur ? "PERSEDIAAN BARANG DAPUR" : "PERSEDIAAN BARANG NON MEDIS", t.Total + h.Meterai, 0)];
            if (t.Ppn > 0) jurnal.Add(new(akun.GetValueOrDefault("PPN_Masukan", ""), Dapur ? "PPN Masukan Barang Dapur" : "PPN Masukan Barang Non Medis", t.Ppn, 0));
            jurnal.Add(new(hutang, "HUTANG BARANG NON MEDIS", 0, t.Total + t.Ppn + h.Meterai));
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no,
                (Dapur ? "PENERIMAAN BARANG DAPUR" : "PENERIMAAN BARANG NON MEDIS/PENUNJANG") + ", OLEH " + petugas, jurnal);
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
            SELECT h.no_faktur,h.no_order,h.tgl_pesan,h.tgl_faktur,h.tgl_tempo,s.nama_suplier,p.nama AS petugas,x.kode_brng,b.nama_brng,x.jumlah,x.harga,x.dis,x.total,
                   h.total2 AS total_faktur,h.ppn,h.meterai,h.tagihan,h.status
            FROM {Header} h JOIN {Detail} x ON x.no_faktur=h.no_faktur
            LEFT JOIN {Barang} b ON b.kode_brng=x.kode_brng LEFT JOIN {Suplier} s ON s.kode_suplier=h.kode_suplier LEFT JOIN petugas p ON p.nip=h.nip
            WHERE h.tgl_pesan BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_faktur,h.no_order,s.nama_suplier,p.nama,x.kode_brng,b.nama_brng) LIKE @p2
            ORDER BY h.tgl_pesan DESC,h.no_faktur DESC,b.nama_brng LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }
}
