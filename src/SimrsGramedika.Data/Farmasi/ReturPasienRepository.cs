using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Farmasi;

/// <summary>
/// Hapus Retur Obat Ranap (DlgReturObatPasien.BtnHapus): menghapus returpasien lalu mengurangi stok depo asal
/// (depo diambil dari stok_obat_pasien) dan mencatat riwayat 'Retur Pasien' status 'Hapus'.
/// Beda dari Java: satu transaksi, stok depo tidak boleh minus, dan billing yang sudah dibayar atau punya nota menolak.
/// Input retur tetap berasal dari layar Pemberian Obat Ranap (DlgCariObat3).
/// </summary>
public static class ReturPasienRepository
{
    public static async Task HapusAsync(DatabaseSettings settings, Dictionary<string, object?> keys, string petugas)
    {
        var tanggal = Convert.ToDateTime(keys["tanggal"]).Date;
        var noRawat = Convert.ToString(keys["no_rawat"]) ?? "";
        var kode = Convert.ToString(keys["kode_brng"]) ?? "";
        var batchRow = Convert.ToString(keys["no_batch"]) ?? "";
        var fakturRow = Convert.ToString(keys["no_faktur"]) ?? "";

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var retur = await db.FirstAsync("""
            SELECT jml FROM returpasien WHERE tanggal=@p0 AND no_rawat=@p1 AND kode_brng=@p2 AND no_batch=@p3 AND no_faktur=@p4 FOR UPDATE
            """, tanggal, noRawat, kode, batchRow, fakturRow)
            ?? throw new InvalidOperationException("Data retur sudah tidak ada. Muat ulang daftar.");
        var jumlah = retur.D("jml");

        var reg = await db.FirstAsync("""
            SELECT g.status_bayar,p.no_rkm_medis,p.nm_pasien FROM reg_periksa g JOIN pasien p ON p.no_rkm_medis=g.no_rkm_medis
            WHERE g.no_rawat=@p0 FOR UPDATE
            """, noRawat) ?? throw new InvalidOperationException("Registrasi retur tidak ditemukan.");
        if (reg.S("status_bayar") == "Sudah Bayar"
            || await db.CountAsync("SELECT (SELECT COUNT(*) FROM nota_inap WHERE no_rawat=@p0)+(SELECT COUNT(*) FROM nota_jalan WHERE no_rawat=@p0)", noRawat) > 0)
            throw new InvalidOperationException("Data billing sudah terverifikasi, retur tidak boleh dihapus. Hubungi bagian kasir/keuangan.");

        var depo = await db.StrAsync("""
            SELECT kd_bangsal FROM stok_obat_pasien WHERE kode_brng=@p0 AND no_batch=@p1 AND no_faktur=@p2 AND kd_bangsal<>'' LIMIT 1
            """, kode, batchRow, fakturRow);
        if (depo.Length == 0)
            throw new InvalidOperationException("Stok obat pasien ranap untuk obat ini tidak ditemukan, depo asal tidak diketahui.");

        var batch = settings.AktifkanBatchObat;
        var gBatch = batch ? batchRow : "";
        var gFaktur = batch ? fakturRow : "";
        var stok = await db.FirstAsync("""
            SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3 FOR UPDATE
            """, kode, depo, gBatch, gFaktur);
        var sebelum = stok?.D("stok") ?? 0;
        if (sebelum < jumlah)
            throw new InvalidOperationException($"Stok depo sisa {sebelum:0.##}, kurang dari {jumlah:0.##} retur; sebagian sudah terpakai, retur tidak bisa dihapus.");

        await db.ExecAsync("DELETE FROM returpasien WHERE tanggal=@p0 AND no_rawat=@p1 AND kode_brng=@p2 AND no_batch=@p3 AND no_faktur=@p4",
            tanggal, noRawat, kode, batchRow, fakturRow);
        if (batch)
        {
            var dibuat = await db.ExecAsync("UPDATE data_batch SET sisa=sisa-@p0 WHERE no_batch=@p1 AND no_faktur=@p2 AND kode_brng=@p3",
                jumlah, batchRow, fakturRow, kode);
            if (dibuat != 1) throw new InvalidOperationException($"Batch {batchRow} tidak ditemukan; retur tidak dihapus.");
        }
        await db.ExecAsync("UPDATE gudangbarang SET stok=stok-@p0 WHERE kode_brng=@p1 AND kd_bangsal=@p2 AND no_batch=@p3 AND no_faktur=@p4",
            jumlah, kode, depo, gBatch, gFaktur);
        await db.ExecAsync("""
            INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan)
            VALUES(@p0,@p1,0,@p2,@p3,'Retur Pasien',CURRENT_DATE(),CURRENT_TIME(),@p4,@p5,'Hapus',@p6,@p7,@p8)
            """, kode, sebelum, jumlah, sebelum - jumlah, petugas, depo, gBatch, gFaktur,
            $"{noRawat} {reg.S("no_rkm_medis")} {reg.S("nm_pasien")}");
        await db.CommitAsync();
    }
}
