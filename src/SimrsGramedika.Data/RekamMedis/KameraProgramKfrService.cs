using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.RekamMedis;

/// <summary>
/// Bukti foto sesi Layanan Program KFR (<c>RMLayananProgramKFR</c>, tombol Ambil Photo). Java mengosongkan
/// <c>antrilayananprogramkfr</c>, mengantrekan sesi terpilih lalu menghapus bukti lama agar aplikasi kamera web
/// mengisinya; Gramedika menulis antrean yang sama dan menyimpan foto sendiri di <c>gramedika_bukti_foto_program_kfr</c>.
/// </summary>
public sealed class KameraProgramKfrService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "layanan_program_kfr";
    public const int UkuranMaks = 8 * 1024 * 1024;

    private void PastikanIzin()
    {
        if (!user.HasPermission(Izin)) throw new UnauthorizedAccessException("Akun ini tidak memiliki izin Layanan Program KFR.");
    }

    private static async Task PastikanSesiAsync(Db db, string noRawat)
    {
        if (await db.CountAsync("SELECT COUNT(*) FROM layanan_program_kfr WHERE no_rawat=@p0", noRawat) == 0)
            throw new InvalidOperationException("Sesi layanan program KFR sudah tidak ada. Muat ulang daftar.");
    }

    /// <summary>Mengantrekan sesi dan menghapus bukti lamanya, baik bukti Khanza maupun foto Gramedika.</summary>
    public async Task KirimAsync(string noRawat)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        await PastikanSesiAsync(db, noRawat);
        await db.ExecAsync("DELETE FROM antrilayananprogramkfr");
        await db.ExecAsync("INSERT INTO antrilayananprogramkfr(no_rawat) VALUES(@p0)", noRawat);
        await db.ExecAsync("DELETE FROM bukti_layanan_program_kfr WHERE no_rawat=@p0", noRawat);
        try { await db.ExecAsync("DELETE FROM gramedika_bukti_foto_program_kfr WHERE no_rawat=@p0", noRawat); }
        catch (MySqlConnector.MySqlException ex) when (ex.Number == 1146) { /* migrasi foto belum dipasang */ }
    }

    public async Task SimpanFotoAsync(string noRawat, byte[] foto)
    {
        PastikanIzin();
        if (foto.Length is 0 or > UkuranMaks) throw new ArgumentException("Ukuran foto maksimal 8 MB.");
        await using var db = await Db.OpenAsync(settings);
        await PastikanSesiAsync(db, noRawat);
        try
        {
            await db.ExecAsync("INSERT INTO gramedika_bukti_foto_program_kfr(no_rawat,foto) VALUES(@p0,@p1) ON DUPLICATE KEY UPDATE foto=VALUES(foto)", noRawat, foto);
        }
        catch (MySqlConnector.MySqlException ex) when (ex.Number == 1146)
        {
            throw new InvalidOperationException("Penyimpanan foto memerlukan migrasi 20261211_bukti_foto_program_kfr.sql.", ex);
        }
    }

    public async Task<byte[]?> BacaFotoAsync(string noRawat)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        try { return await db.ScalarAsync("SELECT foto FROM gramedika_bukti_foto_program_kfr WHERE no_rawat=@p0", noRawat) as byte[]; }
        catch (MySqlConnector.MySqlException ex) when (ex.Number == 1146)
        {
            throw new InvalidOperationException("Penyimpanan foto memerlukan migrasi 20261211_bukti_foto_program_kfr.sql.", ex);
        }
    }

    /// <summary>Bukti lama dari Khanza (path foto terisi).</summary>
    public async Task<bool> AdaBuktiKhanzaAsync(string noRawat)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return await db.FirstAsync("SELECT photo FROM bukti_layanan_program_kfr WHERE no_rawat=@p0 AND TRIM(photo)<>''", noRawat) is not null;
    }
}
