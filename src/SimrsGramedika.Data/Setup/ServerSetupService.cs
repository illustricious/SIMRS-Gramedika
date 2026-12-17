using System.Security.Cryptography;
using System.Text.RegularExpressions;
using MySqlConnector;
using SimrsGramedika.Config;

namespace SimrsGramedika.Data.Setup;

/// <summary>Galat yang bisa langsung ditampilkan ke operator (bukan bug).</summary>
public sealed class ServerSetupException(string message) : Exception(message);

/// <summary>Hasil pemeriksaan server MariaDB/MySQL. Tidak pernah melempar: galat koneksi masuk ke <see cref="Galat"/>.</summary>
public sealed record ServerStatus(bool Terhubung, string Versi, bool Mariadb, string? Galat, IReadOnlyList<string> Database);

/// <summary>
/// Pilihan pemasangan server. AppHost menentukan dari mana user aplikasi boleh masuk: "localhost" (bawaan, juga 127.0.0.1),
/// "%" (dari mana saja), atau alamat/pola seperti "192.168.1.%". AppPassword/AdminPassword kosong = dibuat acak.
/// </summary>
public sealed record ServerSetupOptions(
    string Database = "sik", string AppUser = "simrs", string AppHost = "localhost",
    string? AppPassword = null, string? AdminPassword = null, string NamaProfil = "Server");

/// <summary>Profil siap simpan, serta kredensial yang hanya ditampilkan sekali kepada operator.</summary>
public sealed record ServerSetupResult(DatabaseSettings Profil, string AdminUtama, string AdminUtamaPassword, int JumlahTabel, bool PasswordAplikasiDibuat);

/// <summary>
/// Inti pemasangan server: memeriksa server, lalu membuat database kosong berstruktur Khanza, user aplikasi yang hanya berhak atas
/// database itu, dan satu akun Admin Utama. Tidak pernah menyentuh database yang sudah berisi tabel atau user yang sudah ada.
/// Bila ada langkah yang gagal, semua yang dibuat oleh pemanggilan ini dibatalkan. Tidak memasang MariaDB itu sendiri.
/// </summary>
public sealed partial class ServerSetupService(DatabaseSettings admin, IReadOnlyList<(string Nama, string Ddl)>? skema = null)
{
    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_]{0,63}$")]
    private static partial Regex PolaNama();

    [GeneratedRegex(@"^(%|[A-Za-z0-9_.%-]{1,60})$")]
    private static partial Regex PolaHost();

    private IReadOnlyList<(string Nama, string Ddl)> Skema => skema ?? SkemaKhanza.Bawaan();

    public async Task<ServerStatus> PeriksaAsync(CancellationToken ct = default)
    {
        try
        {
            await using var conn = new MySqlConnection(admin.ToServerConnectionString());
            await conn.OpenAsync(ct);
            var versi = Convert.ToString(await Skalar(conn, "SELECT VERSION()", ct)) ?? "";
            var dbs = new List<string>();
            await using var cmd = new MySqlCommand("SHOW DATABASES", conn);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct)) dbs.Add(r.GetString(0));
            return new ServerStatus(true, versi, versi.Contains("MariaDB", StringComparison.OrdinalIgnoreCase), null, dbs);
        }
        catch (Exception e)
        {
            return new ServerStatus(false, "", false, e.Message, []);
        }
    }

    public async Task<ServerSetupResult> PasangAsync(ServerSetupOptions o, IProgress<string>? lapor = null, CancellationToken ct = default)
    {
        Validasi(o);
        var appPass = string.IsNullOrEmpty(o.AppPassword) ? Acak(24) : o.AppPassword;
        var adminPass = string.IsNullOrEmpty(o.AdminPassword) ? Acak(16) : o.AdminPassword;
        var tabel = Skema;
        if (tabel.Count == 0) throw new ServerSetupException("Skema Khanza kosong.");

        await using var conn = new MySqlConnection(admin.ToServerConnectionString());
        try { await conn.OpenAsync(ct); }
        catch (Exception e) { throw new ServerSetupException("Tidak bisa terhubung ke server: " + e.Message); }

        var hosts = o.AppHost.Equals("localhost", StringComparison.OrdinalIgnoreCase) ? new[] { "localhost", "127.0.0.1" } : new[] { "localhost", "127.0.0.1", o.AppHost }.Distinct().ToArray(); // komputer server sendiri selalu boleh
        var dbAda = Convert.ToInt64(await Skalar(conn, $"SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME={Lit(o.Database)}", ct)) > 0;
        if (dbAda)
        {
            var n = Convert.ToInt64(await Skalar(conn, $"SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA={Lit(o.Database)}", ct));
            if (n > 0) throw new ServerSetupException($"Database {o.Database} sudah berisi {n} tabel. Pemasangan tidak akan menimpanya; pilih nama database lain.");
        }
        foreach (var h in hosts)
            if (Convert.ToInt64(await Skalar(conn, $"SELECT COUNT(*) FROM mysql.user WHERE User={Lit(o.AppUser)} AND Host={Lit(h)}", ct)) > 0)
                throw new ServerSetupException($"User {o.AppUser}@{h} sudah ada. Pemasangan tidak mengubah user yang sudah ada; pilih nama user lain.");

        var dibuat = new List<string>();      // tabel yang dibuat oleh pemanggilan ini
        var userDibuat = new List<string>();  // host user aplikasi yang dibuat
        var dbDibuat = false;
        try
        {
            lapor?.Report($"Membuat database {o.Database}");
            if (!dbAda)
            {
                await Jalankan(conn, $"CREATE DATABASE `{o.Database}` CHARACTER SET latin1 COLLATE latin1_swedish_ci", ct);
                dbDibuat = true;
            }
            await Jalankan(conn, $"USE `{o.Database}`", ct);
            await Jalankan(conn, "SET FOREIGN_KEY_CHECKS=0", ct);
            var i = 0;
            foreach (var (nama, ddl) in tabel)
            {
                ct.ThrowIfCancellationRequested();
                await Jalankan(conn, ddl, ct);
                dibuat.Add(nama);
                if (++i % 100 == 0) lapor?.Report($"Membuat tabel {i}/{tabel.Count}");
            }
            await Jalankan(conn, "SET FOREIGN_KEY_CHECKS=1", ct);
            lapor?.Report($"{tabel.Count} tabel dibuat");

            lapor?.Report("Membuat akun Admin Utama");
            await Jalankan(conn, "DELETE FROM `admin`", ct);
            await Jalankan(conn, $"INSERT INTO `admin`(usere,passworde) VALUES(AES_ENCRYPT('admin','nur'),AES_ENCRYPT({Lit(adminPass)},'windi'))", ct);

            lapor?.Report($"Membuat user aplikasi {o.AppUser}");
            foreach (var h in hosts)
            {
                await Jalankan(conn, $"CREATE USER {Lit(o.AppUser)}@{Lit(h)} IDENTIFIED BY {Lit(appPass)}", ct);
                userDibuat.Add(h);
                await Jalankan(conn, $"GRANT ALL PRIVILEGES ON `{o.Database}`.* TO {Lit(o.AppUser)}@{Lit(h)}", ct);
            }
            await Jalankan(conn, "FLUSH PRIVILEGES", ct);

            var profil = new DatabaseSettings { Name = o.NamaProfil, Host = admin.Host, Port = admin.Port, Database = o.Database, User = o.AppUser, Password = appPass };
            lapor?.Report("Memeriksa koneksi user aplikasi");
            await Periksa(profil, tabel.Count, ct);
            return new ServerSetupResult(profil, "admin", adminPass, tabel.Count, string.IsNullOrEmpty(o.AppPassword));
        }
        catch
        {
            await Batalkan(conn, o, dbDibuat, dibuat, userDibuat);
            throw;
        }
    }

    /// <summary>Memastikan profil bisa masuk dan strukturnya lengkap: jumlah tabel sesuai dan Admin Utama ada.</summary>
    private static async Task Periksa(DatabaseSettings profil, int jumlahTabel, CancellationToken ct)
    {
        await using var c = new MySqlConnection(profil.ToConnectionString());
        try { await c.OpenAsync(ct); }
        catch (Exception e) { throw new ServerSetupException("User aplikasi tidak bisa masuk setelah dibuat: " + e.Message); }
        var n = Convert.ToInt64(await Skalar(c, "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()", ct));
        if (n != jumlahTabel) throw new ServerSetupException($"Jumlah tabel tidak sesuai (ada {n}, seharusnya {jumlahTabel}).");
        if (Convert.ToInt64(await Skalar(c, "SELECT COUNT(*) FROM `admin`", ct)) != 1) throw new ServerSetupException("Akun Admin Utama tidak terbentuk.");
    }

    private static async Task Batalkan(MySqlConnection conn, ServerSetupOptions o, bool dbDibuat, List<string> tabel, List<string> userDibuat)
    {
        // Pembatalan sebisa mungkin; galat di sini tidak boleh menutupi galat aslinya.
        try { await Jalankan(conn, "SET FOREIGN_KEY_CHECKS=0", default); } catch { }
        foreach (var h in userDibuat)
            try { await Jalankan(conn, $"DROP USER IF EXISTS {Lit(o.AppUser)}@{Lit(h)}", default); } catch { }
        try
        {
            if (dbDibuat) await Jalankan(conn, $"DROP DATABASE IF EXISTS `{o.Database}`", default);
            else foreach (var t in tabel) await Jalankan(conn, $"DROP TABLE IF EXISTS `{o.Database}`.`{t}`", default);
        }
        catch { }
    }

    public static void Validasi(ServerSetupOptions o)
    {
        if (!PolaNama().IsMatch(o.Database ?? "")) throw new ServerSetupException("Nama database hanya boleh huruf, angka, dan garis bawah, diawali huruf (maks. 64).");
        if (!PolaNama().IsMatch(o.AppUser ?? "")) throw new ServerSetupException("Nama user hanya boleh huruf, angka, dan garis bawah, diawali huruf (maks. 64).");
        if (!PolaHost().IsMatch(o.AppHost ?? "")) throw new ServerSetupException("Host user tidak valid. Pakai localhost, %, alamat IP, atau pola seperti 192.168.1.%.");
        if (o.AppPassword is { Length: > 0 and < 8 }) throw new ServerSetupException("Password user aplikasi minimal 8 karakter.");
        if (o.AdminPassword is { Length: > 0 and < 8 }) throw new ServerSetupException("Password Admin Utama minimal 8 karakter.");
        if (o.AppPassword?.Contains('\0') == true || o.AdminPassword?.Contains('\0') == true) throw new ServerSetupException("Password tidak boleh memuat karakter NUL.");
    }

    private static string Lit(string s) => "'" + MySqlHelper.EscapeString(s) + "'";

    private static string Acak(int panjang)
    {
        const string huruf = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
        var sb = new char[panjang];
        for (var i = 0; i < panjang; i++) sb[i] = huruf[RandomNumberGenerator.GetInt32(huruf.Length)];
        return new string(sb);
    }

    private static async Task Jalankan(MySqlConnection c, string sql, CancellationToken ct)
    {
        await using var cmd = new MySqlCommand(sql, c) { CommandTimeout = 120 };
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<object?> Skalar(MySqlConnection c, string sql, CancellationToken ct)
    {
        await using var cmd = new MySqlCommand(sql, c);
        return await cmd.ExecuteScalarAsync(ct);
    }
}
