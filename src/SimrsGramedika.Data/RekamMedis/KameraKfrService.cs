using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.RekamMedis;

public sealed class KameraKfrService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const int UkuranMaks = 8 * 1024 * 1024;

    public async Task SimpanFotoAsync(string noRawat, byte[] foto, bool ganti)
    {
        PastikanIzin();
        if (foto.Length is 0 or > UkuranMaks) throw new ArgumentException("Ukuran foto maksimal 8 MB.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.FirstAsync("""
            SELECT no_rawat FROM layanan_kedokteran_fisik_rehabilitasi WHERE no_rawat=@p0 FOR UPDATE
            """, noRawat) is null)
            throw new InvalidOperationException("Catatan layanan KFR sudah tidak ada. Muat ulang daftar.");
        if (!ganti && await db.FirstAsync("SELECT no_rawat FROM gramedika_bukti_foto_kfr WHERE no_rawat=@p0", noRawat) is not null)
            throw new InvalidOperationException("Bukti foto sudah tersedia. Buka ulang untuk menggantinya.");
        await db.ExecAsync("""
            INSERT INTO gramedika_bukti_foto_kfr (no_rawat,foto) VALUES (@p0,@p1)
            ON DUPLICATE KEY UPDATE foto=VALUES(foto)
            """, noRawat, foto);
        await db.CommitAsync();
    }

    public async Task<byte[]?> BacaFotoAsync(string noRawat)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        try
        {
            return await db.ScalarAsync("SELECT foto FROM gramedika_bukti_foto_kfr WHERE no_rawat=@p0", noRawat) as byte[];
        }
        catch (MySqlConnector.MySqlException ex) when (ex.Number == 1146)
        {
            throw new InvalidOperationException("Penyimpanan foto KFR memerlukan migrasi 20261205_bukti_foto_kfr.sql.", ex);
        }
    }

    public async Task KirimAsync(string noRawat)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("""
            LOCK TABLES layanan_kedokteran_fisik_rehabilitasi READ, antrilayanankedokteranfisikrehabilitasi WRITE
            """);
        try
        {
            if (await db.FirstAsync("SELECT no_rawat FROM layanan_kedokteran_fisik_rehabilitasi WHERE no_rawat=@p0", noRawat) is null)
                throw new InvalidOperationException("Catatan layanan KFR sudah tidak ada. Muat ulang daftar.");

            if (await db.FirstAsync("SELECT no_rawat FROM antrilayanankedokteranfisikrehabilitasi WHERE no_rawat=@p0 LIMIT 1", noRawat) is null)
                await db.ExecAsync("INSERT INTO antrilayanankedokteranfisikrehabilitasi (no_rawat) VALUES (@p0)", noRawat);
            await db.ExecAsync("DELETE FROM antrilayanankedokteranfisikrehabilitasi WHERE no_rawat<>@p0", noRawat);
        }
        finally { await db.ExecAsync("UNLOCK TABLES"); }
    }

    public async Task<string> KunjunganAntreanAsync()
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return await db.StrAsync("""
            SELECT a.no_rawat FROM antrilayanankedokteranfisikrehabilitasi a
            JOIN layanan_kedokteran_fisik_rehabilitasi l ON l.no_rawat=a.no_rawat
            ORDER BY l.tanggal DESC,a.no_rawat LIMIT 1
            """);
    }

    public async Task<bool> AdaBuktiAsync(string noRawat)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return await db.FirstAsync("""
            SELECT photo FROM bukti_layanan_kedokteran_fisik_rehabilitasi
            WHERE no_rawat=@p0 AND TRIM(photo)<>''
            """, noRawat) is not null;
    }

    private void PastikanIzin()
    {
        if (!user.HasPermission(FormLainLain.LayananKfr.Izin))
            throw new UnauthorizedAccessException("Akun ini tidak memiliki izin Layanan KFR.");
    }
}
