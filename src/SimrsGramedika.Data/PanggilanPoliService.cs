using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

public sealed record PanggilanPoli(string NoRawat, string NoReg, string Dokter, string Poli);

/// <summary>Menu Antrian Masuk Poli pada DlgKasirRalan Khanza.</summary>
public sealed class PanggilanPoliService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "kasir_ralan";

    public async Task<PanggilanPoli> PanggilAsync(string noRawat)
    {
        if (!user.HasPermission(Izin)) throw new InvalidOperationException("Hak Kasir Rawat Jalan diperlukan.");
        if (string.IsNullOrWhiteSpace(noRawat)) throw new ArgumentException("Pilih kunjungan terlebih dahulu.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var reg = await db.FirstAsync("SELECT no_rawat,no_reg,kd_dokter,kd_poli,tgl_registrasi,status_lanjut,stts FROM reg_periksa WHERE no_rawat=@p0 FOR UPDATE", noRawat)
            ?? throw new InvalidOperationException("Registrasi tidak ditemukan lagi.");
        if (!string.Equals(reg.S("status_lanjut"), "Ralan", StringComparison.OrdinalIgnoreCase) || reg.S("stts") == "Batal")
            throw new InvalidOperationException("Panggilan hanya untuk registrasi rawat jalan yang tidak batal.");
        if (reg.Dt("tgl_registrasi")?.Date != DateTime.Today)
            throw new InvalidOperationException("Papan poli menampilkan registrasi hari ini; pilih kunjungan hari ini.");
        var dokter = reg.S("kd_dokter"); var poli = reg.S("kd_poli");
        if (dokter.Length == 0 || poli.Length == 0) throw new InvalidOperationException("Dokter dan poli harus terisi pada registrasi.");
        await db.ExecAsync("""
            INSERT INTO mutasi_berkas(no_rawat,status,dikirim,diterima,kembali,tidakada,ranap)
            VALUES(@p0,'Sudah Diterima',NOW(),NOW(),'0000-00-00 00:00:00','0000-00-00 00:00:00','0000-00-00 00:00:00')
            ON DUPLICATE KEY UPDATE status='Sudah Diterima',diterima=NOW()
            """, noRawat);
        await db.CommitAsync();
        // antripoli adalah MyISAM pada skema Khanza: transaksi InnoDB tidak menjamin delete+insert atomik.
        try
        {
            await db.ExecAsync("DELETE FROM antripoli WHERE kd_dokter=@p0 AND kd_poli=@p1", dokter, poli);
            await db.ExecAsync("INSERT INTO antripoli(kd_dokter,kd_poli,status,no_rawat) VALUES(@p0,@p1,'1',@p2)", dokter, poli, noRawat);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Penerimaan berkas sudah tercatat, tetapi sinyal panggilan poli gagal dikirim. Periksa koneksi sebelum memanggil ulang.", ex);
        }
        return new PanggilanPoli(noRawat, reg.S("no_reg"), dokter, poli);
    }
}
