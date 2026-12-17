using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

public sealed record TokoSuratBaris(TokoBarangBeli Item, double Jumlah, double Harga, double DiskonPersen);
public sealed record TokoSuratIsi(string Suplier, double Meterai, double PpnPersen, List<TokoSuratBaris> Baris);

/// <summary>
/// Penerimaan barang toko (legacy TokoPemesanan): faktur masuk dari suplier berdasarkan no. order. Stok naik, riwayat 'Penerimaan',
/// harga barang opsional, jurnal (debit Penerimaan_Toko + meterai, debit PPN_Masukan, kredit Kontra_Penerimaan_Toko = hutang).
/// Status faktur 'Belum Dibayar'. Harga pokok dan jual awalnya terisi harga sekarang (Java mengisi 0).
/// </summary>
public class TokoPenerimaanService(DatabaseSettings settings)
{
    private const string Nomor = "SELECT IFNULL(MAX(CONVERT(RIGHT(no_faktur,3),SIGNED)),0) FROM tokopemesanan WHERE tgl_pesan=@p0";

    public async Task<string> NomorBerikutnyaAsync(DateTime t)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync(Nomor, "PNT" + t.ToString("yyyyMMdd"), 3, t.Date);
    }

    public async Task<List<(string Kode, string Nama)>> SuplierAsync()
        => (await new TokoPengadaanService(settings).ReferensiAsync()).Suplier;

    public Task<List<TokoBarangBeli>> BarangAsync(string? cari) => new TokoPengadaanService(settings).BarangAsync(cari);

    public async Task<List<(string No, string Label)>> SuratTerbukaAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("""
            SELECT s.no_pemesanan, COALESCE(p.nama_suplier,'') AS nama_suplier FROM toko_surat_pemesanan s
            LEFT JOIN tokosuplier p ON p.kode_suplier=s.kode_suplier WHERE s.status='Proses Pesan' ORDER BY s.tanggal DESC, s.no_pemesanan DESC LIMIT 300
            """)).Select(r => (r.S("no_pemesanan"), $"{r.S("no_pemesanan")} · {r.S("nama_suplier")}")).ToList();
    }

    public async Task<TokoSuratIsi> BacaSuratAsync(string noPemesanan)
    {
        await using var db = await Db.OpenAsync(settings);
        var h = await db.FirstAsync("SELECT kode_suplier, meterai, ppn, total FROM toko_surat_pemesanan WHERE no_pemesanan=@p0", noPemesanan)
            ?? throw new InvalidOperationException($"Surat pemesanan {noPemesanan} tidak ditemukan.");
        double D(Row r, string c) => Convert.ToDouble(r[c] ?? 0d);
        var rows = await db.QueryAsync("""
            SELECT b.kode_brng,b.nama_brng,d.kode_sat,b.h_beli,b.dasar,b.distributor,b.grosir,b.retail,b.stok,d.jumlah,d.h_pesan,d.dis
            FROM toko_detail_surat_pemesanan d JOIN tokobarang b ON b.kode_brng=d.kode_brng WHERE d.no_pemesanan=@p0 ORDER BY b.nama_brng
            """, noPemesanan);
        var baris = rows.Select(r => new TokoSuratBaris(new TokoBarangBeli(r.S("kode_brng"), r.S("nama_brng"), r.S("kode_sat"), D(r, "h_beli"), D(r, "dasar"),
            D(r, "distributor"), D(r, "grosir"), D(r, "retail"), D(r, "stok")), D(r, "jumlah"), D(r, "h_pesan"), D(r, "dis"))).ToList();
        var total = D(h, "total");
        return new TokoSuratIsi(h.S("kode_suplier"), D(h, "meterai"), total > 0 ? Math.Round(D(h, "ppn") / total * 100, 2) : 0, baris);
    }

    /// <summary>Mengembalikan no_faktur baru.</summary>
    public async Task<string> SimpanAsync(LogistikTerimaHeader h, IReadOnlyList<TokoBeliBaris> baris, string petugas, bool boleUbahHarga)
    {
        if (string.IsNullOrWhiteSpace(h.NoOrder)) throw new ArgumentException("No. order wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.Suplier)) throw new ArgumentException("Suplier wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.Nip)) throw new ArgumentException("Petugas wajib diisi.");
        if (h.Meterai < 0 || h.PpnPersen < 0) throw new ArgumentException("PPN dan meterai tidak boleh negatif.");
        var dipakai = baris.Where(b => b.Jumlah > 0).ToList();
        if (dipakai.Count == 0) throw new ArgumentException("Belum ada barang yang diterima.");
        if (dipakai.Any(b => b.Harga < 0 || b.DiskonPersen < 0 || b.DiskonPersen > 100)) throw new ArgumentException("Harga atau diskon tidak valid.");
        if (dipakai.GroupBy(b => b.Kode).Any(g => g.Count() > 1)) throw new ArgumentException("Satu barang hanya boleh satu baris per faktur.");
        if (dipakai.Any(b => b.UbahHarga && (b.Dasar < 0 || b.Distributor < 0 || b.Grosir < 0 || b.Retail < 0))) throw new ArgumentException("Harga barang tidak boleh negatif.");
        var t = TokoPengadaanService.Hitung(dipakai, h.PpnPersen, h.Meterai);
        if (t.Total <= 0) throw new ArgumentException("Total penerimaan harus lebih dari 0.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var no = await db.AutoNomorAsync(Nomor, "PNT" + h.TglPesan.ToString("yyyyMMdd"), 3, h.TglPesan.Date);
            await db.ExecAsync("""
                INSERT INTO tokopemesanan(no_faktur,no_order,kode_suplier,nip,tgl_pesan,tgl_faktur,tgl_tempo,total1,potongan,total2,ppn,meterai,tagihan,status)
                VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,'Belum Dibayar')
                """, no, h.NoOrder.Trim(), h.Suplier, h.Nip, h.TglPesan.Date, h.TglFaktur.Date, h.TglTempo.Date,
                t.Subtotal, t.Potongan, t.Total, t.Ppn, h.Meterai, t.Tagihan);
            foreach (var l in dipakai)
            {
                var b = await db.FirstAsync("SELECT kode_sat, stok FROM tokobarang WHERE kode_brng=@p0 FOR UPDATE", l.Kode)
                    ?? throw new InvalidOperationException($"Barang {l.Kode} tidak ditemukan.");
                var sub = l.Jumlah * l.Harga;
                var besar = Math.Round(sub * l.DiskonPersen / 100, MidpointRounding.AwayFromZero);
                var stok = Convert.ToDouble(b["stok"] ?? 0d);
                await db.ExecAsync("INSERT INTO toko_detail_pesan(no_faktur,kode_brng,kode_sat,jumlah,harga,subtotal,dis,besardis,total) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8)",
                    no, l.Kode, b.S("kode_sat"), l.Jumlah, l.Harga, sub, l.DiskonPersen, besar, sub - besar);
                await db.ExecAsync("""
                    INSERT INTO toko_riwayat_barang(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
                    VALUES(@p0,@p1,@p2,0,@p3,'Penerimaan',CURRENT_DATE(),CURRENT_TIME(),@p4,'Simpan')
                    """, l.Kode, stok, l.Jumlah, stok + l.Jumlah, petugas);
                await db.ExecAsync("UPDATE tokobarang SET stok=stok+@p0 WHERE kode_brng=@p1", l.Jumlah, l.Kode);
                if (l.UbahHarga && boleUbahHarga)
                    await db.ExecAsync("UPDATE tokobarang SET dasar=@p0,h_beli=@p1,distributor=@p2,grosir=@p3,retail=@p4 WHERE kode_brng=@p5",
                        l.Dasar, l.Harga + h.PpnPersen / 100 * l.Harga, l.Distributor, l.Grosir, l.Retail, l.Kode);
            }
            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
            List<JurnalLine> jurnal = [new(akun.GetValueOrDefault("Penerimaan_Toko", ""), "PERSEDIAAN BARANG TOKO", t.Total + h.Meterai, 0)];
            if (t.Ppn > 0) jurnal.Add(new(akun.GetValueOrDefault("PPN_Masukan", ""), "PPN Masukan Toko", t.Ppn, 0));
            jurnal.Add(new(akun.GetValueOrDefault("Kontra_Penerimaan_Toko", ""), "HUTANG BARANG TOKO", 0, t.Total + t.Ppn + h.Meterai));
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, "PENERIMAAN BARANG TOKO, OLEH " + petugas, jurnal);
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
            SELECT h.no_faktur,h.tgl_pesan,s.nama_suplier,p.nama AS petugas,x.kode_brng,b.nama_brng,x.jumlah,x.harga,x.dis,x.total,h.no_order,h.tgl_tempo,h.status,h.total2 AS total_faktur,h.ppn,h.meterai,h.tagihan
            FROM tokopemesanan h JOIN toko_detail_pesan x ON x.no_faktur=h.no_faktur
            LEFT JOIN tokobarang b ON b.kode_brng=x.kode_brng LEFT JOIN tokosuplier s ON s.kode_suplier=h.kode_suplier LEFT JOIN petugas p ON p.nip=h.nip
            WHERE h.tgl_pesan BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_faktur,s.nama_suplier,p.nama,x.kode_brng,b.nama_brng) LIKE @p2
            ORDER BY h.tgl_pesan DESC,h.no_faktur DESC,b.nama_brng LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }
}
