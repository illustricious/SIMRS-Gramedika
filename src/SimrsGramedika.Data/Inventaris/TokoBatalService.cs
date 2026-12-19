using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

/// <summary>
/// Batal (hapus) transaksi Toko seperti jendela <c>TokoCari*</c> dan <c>TokoBayarPiutang</c> Khanza: stok dikembalikan,
/// riwayat berstatus 'Hapus', jurnal balik, lalu dokumen dihapus, semuanya dalam satu transaksi.
/// Beda dari Java (lebih ketat): nota yang sudah punya retur atau pembayaran ditolak, stok tidak boleh menjadi minus,
/// dan penerimaan hanya bisa dibatalkan selama Belum Dibayar. Harga barang yang diubah saat pengadaan tidak dikembalikan (seperti Java).
/// </summary>
public class TokoBatalService(DatabaseSettings settings)
{
    public Task PenjualanAsync(string nota, string petugas) => JalankanAsync(async db =>
    {
        var h = await db.FirstAsync("SELECT kd_rek,total FROM tokopenjualan WHERE nota_jual=@p0 FOR UPDATE", nota) ?? Hilang(nota);
        await TolakAsync(db, "SELECT COUNT(*) FROM toko_detail_returjual WHERE nota_jual=@p0", nota, "Nota ini sudah punya retur jual. Batalkan returnya dulu.");
        var detail = await db.QueryAsync("SELECT kode_brng,jumlah,h_beli FROM toko_detail_jual WHERE nota_jual=@p0", nota);
        foreach (var d in detail) await StokAsync(db, d.S("kode_brng"), Angka(d, "jumlah"), "Penjualan", petugas);
        var total = Angka(h, "total");
        var hpp = detail.Sum(d => Angka(d, "h_beli") * Angka(d, "jumlah"));
        var akun = await AkunAsync(db);
        await JurnalAsync(db, nota, "BATAL PENJUALAN BARANG TOKO, OLEH " + petugas,
            new(akun("Penjualan_Toko"), "PENJUALAN TOKO", total, 0), new(h.S("kd_rek"), "KAS DI TANGAN", 0, total),
            new(akun("HPP_Barang_Toko"), "HPP Barang Toko", 0, hpp), new(akun("Persediaan_Barang_Toko"), "Persediaan Barang Toko", hpp, 0));
        await db.ExecAsync("DELETE FROM toko_detail_jual WHERE nota_jual=@p0", nota);
        await db.ExecAsync("DELETE FROM tokopenjualan WHERE nota_jual=@p0", nota);
    });

    public Task PiutangAsync(string nota, string petugas) => JalankanAsync(async db =>
    {
        var h = await db.FirstAsync("SELECT sisapiutang FROM tokopiutang WHERE nota_piutang=@p0 FOR UPDATE", nota) ?? Hilang(nota);
        await TolakAsync(db, "SELECT COUNT(*) FROM toko_bayar_piutang WHERE nota_piutang=@p0", nota, "Piutang ini sudah punya cicilan. Batalkan pembayarannya dulu.");
        await TolakAsync(db, "SELECT COUNT(*) FROM toko_detail_returpiutang WHERE nota_piutang=@p0", nota, "Piutang ini sudah punya retur. Batalkan returnya dulu.");
        foreach (var d in await db.QueryAsync("SELECT kode_brng,jumlah FROM toko_detail_piutang WHERE nota_piutang=@p0", nota))
            await StokAsync(db, d.S("kode_brng"), Angka(d, "jumlah"), "Piutang", petugas);
        var sisa = Angka(h, "sisapiutang");
        var akun = await AkunAsync(db);
        await JurnalAsync(db, nota, "BATAL PIUTANG BARANG TOKO, OLEH " + petugas,
            new(akun("Piutang_Toko"), "PIUTANG TOKO", 0, sisa), new(akun("Kontra_Piutang_Toko"), "Persediaan Barang Toko", sisa, 0));
        await db.ExecAsync("DELETE FROM toko_detail_piutang WHERE nota_piutang=@p0", nota);
        await db.ExecAsync("DELETE FROM tokopiutang WHERE nota_piutang=@p0", nota);
    });

    public Task PengadaanAsync(string faktur, string petugas) => JalankanAsync(async db =>
    {
        var h = await db.FirstAsync("SELECT kd_rek,total,ppn,meterai,tagihan FROM tokopembelian WHERE no_faktur=@p0 FOR UPDATE", faktur) ?? Hilang(faktur);
        await TolakAsync(db, "SELECT COUNT(*) FROM toko_detail_returbeli WHERE no_faktur=@p0", faktur, "Faktur ini sudah punya retur ke suplier. Batalkan returnya dulu.");
        foreach (var d in await db.QueryAsync("SELECT kode_brng,jumlah FROM toko_detail_beli WHERE no_faktur=@p0", faktur))
            await StokAsync(db, d.S("kode_brng"), -Angka(d, "jumlah"), "Pengadaan", petugas);
        var akun = await AkunAsync(db);
        await JurnalAsync(db, faktur, "PEMBATALAN PENGADAAN BARANG TOKO, OLEH " + petugas,
            new(akun("Pengadaan_Toko"), "PERSEDIAAN BARANG TOKO", 0, Angka(h, "total") + Angka(h, "meterai")),
            new(akun("PPN_Masukan"), "PPN Masukan Toko", 0, Angka(h, "ppn")),
            new(h.S("kd_rek"), "KAS DI TANGAN", Angka(h, "tagihan"), 0));
        await db.ExecAsync("DELETE FROM toko_detail_beli WHERE no_faktur=@p0", faktur);
        await db.ExecAsync("DELETE FROM tokopembelian WHERE no_faktur=@p0", faktur);
    });

    public Task PenerimaanAsync(string faktur, string petugas) => JalankanAsync(async db =>
    {
        var h = await db.FirstAsync("SELECT total2,ppn,meterai,tagihan,status FROM tokopemesanan WHERE no_faktur=@p0 FOR UPDATE", faktur) ?? Hilang(faktur);
        if (h.S("status") != "Belum Dibayar") throw new InvalidOperationException($"Faktur berstatus {h.S("status")} tidak bisa dibatalkan.");
        await TolakAsync(db, "SELECT COUNT(*) FROM toko_bayar_pemesanan WHERE no_faktur=@p0", faktur, "Faktur ini sudah punya pembayaran.");
        await TolakAsync(db, "SELECT COUNT(*) FROM toko_detail_returbeli WHERE no_faktur=@p0", faktur, "Faktur ini sudah punya retur ke suplier. Batalkan returnya dulu.");
        foreach (var d in await db.QueryAsync("SELECT kode_brng,jumlah FROM toko_detail_pesan WHERE no_faktur=@p0", faktur))
            await StokAsync(db, d.S("kode_brng"), -Angka(d, "jumlah"), "Penerimaan", petugas);
        var akun = await AkunAsync(db);
        await JurnalAsync(db, faktur, "BATAL TRANSAKSI PENERIMAAN TOKO, OLEH " + petugas,
            new(akun("Penerimaan_Toko"), "PERSEDIAAN BARANG TOKO", 0, Angka(h, "total2") + Angka(h, "meterai")),
            new(akun("PPN_Masukan"), "PPN Masukan Toko", 0, Angka(h, "ppn")),
            new(akun("Kontra_Penerimaan_Toko"), "HUTANG BARANG TOKO", Angka(h, "tagihan"), 0));
        await db.ExecAsync("DELETE FROM toko_detail_pesan WHERE no_faktur=@p0", faktur);
        await db.ExecAsync("DELETE FROM tokopemesanan WHERE no_faktur=@p0", faktur);
    });

    public Task ReturBeliAsync(string no, string petugas) => JalankanAsync(async db =>
    {
        var h = await db.FirstAsync("SELECT total FROM tokoreturbeli WHERE no_retur_beli=@p0 FOR UPDATE", no) ?? Hilang(no);
        foreach (var d in await db.QueryAsync("SELECT kode_brng,jml_retur FROM toko_detail_returbeli WHERE no_retur_beli=@p0", no))
            await StokAsync(db, d.S("kode_brng"), Angka(d, "jml_retur"), "Retur Beli", petugas);
        var akun = await AkunAsync(db);
        await JurnalAsync(db, no, "BATAL TRANSAKSI RETUR BELI TOKO, OLEH " + petugas,
            new(akun("Retur_Beli_Toko"), "RETUR BELI TOKO", Angka(h, "total"), 0),
            new(akun("Kontra_Retur_Beli_Toko"), "KONTRA RETUR BELI TOKO", 0, Angka(h, "total")));
        await db.ExecAsync("DELETE FROM toko_detail_returbeli WHERE no_retur_beli=@p0", no);
        await db.ExecAsync("DELETE FROM tokoreturbeli WHERE no_retur_beli=@p0", no);
    });

    public Task ReturJualAsync(string no, string petugas) => JalankanAsync(async db =>
    {
        var h = await db.FirstAsync("SELECT total FROM tokoreturjual WHERE no_retur_jual=@p0 FOR UPDATE", no) ?? Hilang(no);
        foreach (var d in await db.QueryAsync("SELECT kode_brng,jml_retur FROM toko_detail_returjual WHERE no_retur_jual=@p0", no))
            await StokAsync(db, d.S("kode_brng"), -Angka(d, "jml_retur"), "Retur Jual", petugas);
        var akun = await AkunAsync(db);
        await JurnalAsync(db, no, "BATAL TRANSAKSI RETUR JUAL TOKO, OLEH " + petugas,
            new(akun("Retur_Jual_Toko"), "RETUR JUAL TOKO", 0, Angka(h, "total")),
            new(akun("Kontra_Retur_Jual_Toko"), "KONTRA RETUR JUAL TOKO", Angka(h, "total"), 0));
        await db.ExecAsync("DELETE FROM toko_detail_returjual WHERE no_retur_jual=@p0", no);
        await db.ExecAsync("DELETE FROM tokoreturjual WHERE no_retur_jual=@p0", no);
    });

    public Task ReturPiutangAsync(string no, string petugas) => JalankanAsync(async db =>
    {
        var h = await db.FirstAsync("SELECT total FROM tokoreturpiutang WHERE no_retur_piutang=@p0 FOR UPDATE", no) ?? Hilang(no);
        foreach (var d in await db.QueryAsync("SELECT kode_brng,jml_retur FROM toko_detail_returpiutang WHERE no_retur_piutang=@p0", no))
            await StokAsync(db, d.S("kode_brng"), -Angka(d, "jml_retur"), "Retur Piutang", petugas);
        var akun = await AkunAsync(db);
        await JurnalAsync(db, no, "BATAL TRANSAKSI RETUR PIUTANG TOKO, OLEH " + petugas,
            new(akun("Retur_Piutang_Toko"), "RETUR PIUTANG TOKO", 0, Angka(h, "total")),
            new(akun("Kontra_Retur_Piutang_Toko"), "KONTRA RETUR PIUTANG TOKO", Angka(h, "total"), 0));
        await db.ExecAsync("DELETE FROM toko_detail_returpiutang WHERE no_retur_piutang=@p0", no);
        await db.ExecAsync("DELETE FROM tokoreturpiutang WHERE no_retur_piutang=@p0", no);
    });

    /// <summary>Satu cicilan dikenali dari kunci utamanya.</summary>
    public Task BayarPiutangAsync(DateTime tanggal, string member, string nota, string rekening, string kontra, string petugas) => JalankanAsync(async db =>
    {
        const string kunci = "tgl_bayar=@p0 AND no_member=@p1 AND nota_piutang=@p2 AND kd_rek=@p3 AND kd_rek_kontra=@p4";
        object?[] nilai = [tanggal.Date, member, nota, rekening, kontra];
        var h = await db.FirstAsync("SELECT besar_cicilan FROM toko_bayar_piutang WHERE " + kunci + " FOR UPDATE", nilai) ?? Hilang(nota);
        var cicilan = Angka(h, "besar_cicilan");
        await db.ExecAsync("DELETE FROM toko_bayar_piutang WHERE tgl_bayar=@p0 AND no_member=@p1 AND nota_piutang=@p2 AND kd_rek=@p3 AND kd_rek_kontra=@p4", nilai);
        await JurnalAsync(db, nota, "PEMBATALAN BAYAR PIUTANG TOKO, OLEH " + petugas,
            new(kontra, "BAYAR PIUTANG TOKO", cicilan, 0), new(rekening, "Kontra Akun", 0, cicilan));
    });

    private async Task JalankanAsync(Func<Db, Task> kerja)
    {
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            await kerja(db);
            await db.CommitAsync();
        }
        catch
        {
            await db.DisposeTxAsync();
            throw;
        }
    }

    private static Row Hilang(string no) => throw new InvalidOperationException($"Transaksi {no} sudah tidak ada. Muat ulang daftar.");

    private static double Angka(Row r, string kolom) => Convert.ToDouble(r[kolom] ?? 0d);

    private static async Task TolakAsync(Db db, string sql, string no, string pesan)
    {
        if (await db.CountAsync(sql, no) > 0) throw new InvalidOperationException(pesan);
    }

    /// <summary>Mengubah stok (positif = barang kembali) dan mencatat riwayat 'Hapus'.</summary>
    private static async Task StokAsync(Db db, string kode, double ubah, string posisi, string petugas)
    {
        var b = await db.FirstAsync("SELECT nama_brng,stok FROM tokobarang WHERE kode_brng=@p0 FOR UPDATE", kode)
            ?? throw new InvalidOperationException($"Barang {kode} tidak ditemukan.");
        var stok = Angka(b, "stok");
        if (stok + ubah < 0) throw new InvalidOperationException($"Stok {b.S("nama_brng")} tidak mencukupi untuk membatalkan (sisa {stok:0.##}).");
        await db.ExecAsync("""
            INSERT INTO toko_riwayat_barang(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
            VALUES(@p0,@p1,@p2,@p3,@p4,@p5,CURRENT_DATE(),CURRENT_TIME(),@p6,'Hapus')
            """, kode, stok, Math.Max(ubah, 0), Math.Max(-ubah, 0), stok + ubah, posisi, petugas);
        await db.ExecAsync("UPDATE tokobarang SET stok=stok+@p0 WHERE kode_brng=@p1", ubah, kode);
    }

    private static async Task<Func<string, string>> AkunAsync(Db db)
    {
        var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
        return nama => akun.GetValueOrDefault(nama, "");
    }

    /// <summary>Baris bernilai nol (mis. tanpa PPN atau lunas uang muka) tidak dijurnal.</summary>
    private static async Task JurnalAsync(Db db, string no, string keterangan, params JurnalLine[] baris)
    {
        var isi = baris.Where(l => l.Debet != 0 || l.Kredit != 0).ToList();
        if (isi.Count > 0) await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, keterangan, isi);
    }
}
