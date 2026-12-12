using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

/// <summary>
/// Kata sandi portal pasien di <c>personal_pasien</c> (tombol Ubah Password di <c>DlgPasien</c>).
/// Disimpan dengan <c>AES_ENCRYPT</c> berkunci bawaan Khanza agar portal web lama tetap bisa membacanya.
/// </summary>
public sealed class PasienPasswordService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "pasien";
    private const string KunciKhanza = "windi";
    public const int MaksPanjang = 50;

    private void PastikanIzin()
    {
        if (!user.HasPermission(Izin)) throw new UnauthorizedAccessException("Akun ini tidak memiliki hak untuk menu Pasien.");
    }

    /// <summary>Kata sandi saat ini, atau string kosong bila belum ada.</summary>
    public async Task<string> BacaAsync(string noRm)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        var r = await db.FirstAsync("SELECT CAST(AES_DECRYPT(password,@p1) AS CHAR) AS pw FROM personal_pasien WHERE no_rkm_medis=@p0", noRm, KunciKhanza);
        return r?.S("pw") ?? "";
    }

    public async Task SimpanAsync(string noRm, string password)
    {
        PastikanIzin();
        if (password.Length > MaksPanjang) throw new InvalidOperationException($"Kata sandi maksimal {MaksPanjang} karakter.");
        await using var db = await Db.OpenAsync(settings);
        if (await db.CountAsync("SELECT COUNT(*) FROM pasien WHERE no_rkm_medis=@p0", noRm) == 0)
            throw new InvalidOperationException("Pasien tidak ditemukan.");
        // Baris baru memakai gambar kosong seperti Java; baris lama hanya berganti kata sandi.
        await db.ExecAsync("INSERT INTO personal_pasien(no_rkm_medis,gambar,password) VALUES(@p0,'',AES_ENCRYPT(@p1,@p2)) ON DUPLICATE KEY UPDATE password=AES_ENCRYPT(@p1,@p2)",
            noRm, password, KunciKhanza);
    }
}
