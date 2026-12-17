using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using SimrsGramedika.Config;

namespace SimrsGramedika.Data.Setup;

public enum JenisOs { Windows, Debian, Rpm, MacOs, Lain }

/// <summary>Satu langkah pemasangan. Rahasia (password) hanya lewat <see cref="Stdin"/> atau <see cref="Rahasia"/> dan tidak pernah dilaporkan.</summary>
public sealed record LangkahPasang(
    string Judul, string? Berkas = null, IReadOnlyList<string>? Argumen = null, bool ButuhAdmin = false, string? Stdin = null,
    string? UnduhDari = null, string? UnduhKe = null, string? Sha256 = null)
{
    public bool Unduh => UnduhDari is not null;
    /// <summary>Argumen yang memuat rahasia ditandai [[...]] dan dibersihkan dari laporan.</summary>
    public IReadOnlyList<string>? Rahasia { get; init; }
}

public sealed record RencanaPasang(JenisOs Os, IReadOnlyList<LangkahPasang> Langkah, DatabaseSettings Admin, string Catatan);

/// <summary>Pelaksana proses; dipisah supaya rencana bisa diuji tanpa memasang apa pun.</summary>
public interface IPelakuProses
{
    Task<(int Kode, string Keluaran)> JalankanAsync(string berkas, IReadOnlyList<string> argumen, bool admin, string? stdin, CancellationToken ct);
}

public interface IPengunduh
{
    Task UnduhAsync(string url, string tujuan, IProgress<string>? lapor, CancellationToken ct);
}

/// <summary>
/// Pemasangan MariaDB per OS. Windows: MSI resmi dari archive.mariadb.org (diunduh, SHA-256 diperiksa, lalu msiexec senyap sebagai layanan "MariaDB").
/// Debian/Ubuntu dan RPM: paket distribusi (apt/dnf), layanan diaktifkan, lalu dibuat akun admin khusus aplikasi karena root memakai unix_socket.
/// macOS belum didukung. Rencana disusun sebagai data (<see cref="BuatRencana"/>), dijalankan oleh <see cref="PasangAsync"/>.
/// </summary>
public static class MariaDbInstaller
{
    public const string VersiMsi = "11.4.8";
    public const string UrlMsi = "https://archive.mariadb.org/mariadb-11.4.8/winx64-packages/mariadb-11.4.8-winx64.msi";
    public const string Sha256Msi = "3c1df52186f52f992d60ef58cf92280f6c9ae0241b377cf4f95e18bfaa91ffa2";
    public const string AdminLinux = "simrs_admin";

    public static JenisOs DeteksiOs()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return JenisOs.Windows;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) return JenisOs.MacOs;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            if (File.Exists("/usr/bin/apt-get")) return JenisOs.Debian;
            if (File.Exists("/usr/bin/dnf") || File.Exists("/usr/bin/yum")) return JenisOs.Rpm;
        }
        return JenisOs.Lain;
    }

    /// <summary>Menyusun langkah pemasangan. Password admin acak bila tidak diberikan; port hanya untuk Windows (paket Linux memakai 3306).</summary>
    public static RencanaPasang BuatRencana(JenisOs os, string? passwordAdmin = null, string folderUnduh = "", int port = 3306)
    {
        if (port is < 1 or > 65535) throw new ServerSetupException("Port tidak valid.");
        var pw = string.IsNullOrEmpty(passwordAdmin) ? Acak(24) : passwordAdmin;
        if (pw.Length < 8 || pw.Any(c => c is '"' or '\'' or '\\' or '\0' or '\r' or '\n' or ' ' || char.IsControl(c)))
            throw new ServerSetupException("Password admin minimal 8 karakter dan tidak boleh memuat spasi, tanda kutip, atau garis miring terbalik.");

        switch (os)
        {
            case JenisOs.Windows:
            {
                var msi = Path.Combine(string.IsNullOrEmpty(folderUnduh) ? Path.GetTempPath() : folderUnduh, $"mariadb-{VersiMsi}-winx64.msi");
                var langkah = new List<LangkahPasang>
                {
                    new($"Mengunduh MariaDB {VersiMsi} dari archive.mariadb.org", UnduhDari: UrlMsi, UnduhKe: msi, Sha256: Sha256Msi),
                    new("Memasang MariaDB sebagai layanan Windows", "msiexec",
                        ["/i", msi, "SERVICENAME=MariaDB", "UTF8=1", $"PORT={port}", "PASSWORD=[[pw]]", "/qn", "/norestart"], ButuhAdmin: true)
                        { Rahasia = [pw] },
                };
                return new(os, langkah, new DatabaseSettings { Host = "127.0.0.1", Port = port, User = "root", Password = pw, Name = "Admin MariaDB" },
                    "Butuh hak Administrator (muncul permintaan UAC). Password dipasang lewat argumen msiexec dan hanya terlihat sebentar di daftar proses.");
            }
            case JenisOs.Debian or JenisOs.Rpm:
            {
                var apt = os == JenisOs.Debian;
                var sql = $"CREATE USER IF NOT EXISTS '{AdminLinux}'@'localhost' IDENTIFIED BY '{pw}';\n" +
                          $"CREATE USER IF NOT EXISTS '{AdminLinux}'@'127.0.0.1' IDENTIFIED BY '{pw}';\n" +
                          $"GRANT ALL PRIVILEGES ON *.* TO '{AdminLinux}'@'localhost' WITH GRANT OPTION;\n" +
                          $"GRANT ALL PRIVILEGES ON *.* TO '{AdminLinux}'@'127.0.0.1' WITH GRANT OPTION;\nFLUSH PRIVILEGES;\n";
                var langkah = new List<LangkahPasang>
                {
                    apt ? new("Memasang mariadb-server (apt)", "apt-get", ["install", "-y", "mariadb-server"], ButuhAdmin: true)
                        : new("Memasang mariadb-server (dnf)", "dnf", ["install", "-y", "mariadb-server"], ButuhAdmin: true),
                    new("Mengaktifkan dan menjalankan layanan MariaDB", "systemctl", ["enable", "--now", "mariadb"], ButuhAdmin: true),
                    new($"Membuat akun admin {AdminLinux} untuk aplikasi", "mariadb", ["--user=root"], ButuhAdmin: true, Stdin: sql) { Rahasia = [pw] },
                };
                return new(os, langkah, new DatabaseSettings { Host = "127.0.0.1", Port = 3306, User = AdminLinux, Password = pw, Name = "Admin MariaDB" },
                    "Butuh sudo/pkexec. Root MariaDB di Linux memakai unix_socket, jadi dibuat akun admin khusus aplikasi lewat stdin (password tidak muncul di daftar proses).");
            }
            case JenisOs.MacOs:
                throw new ServerSetupException("Pemasangan otomatis di macOS belum didukung. Pasang MariaDB lewat Homebrew (brew install mariadb), lalu pilih 'pakai server yang sudah ada'.");
            default:
                throw new ServerSetupException("Sistem operasi ini belum didukung untuk pemasangan otomatis. Pasang MariaDB secara manual, lalu pilih 'pakai server yang sudah ada'.");
        }
    }

    /// <summary>Menjalankan rencana. Berhenti di langkah pertama yang gagal. Password tidak pernah dikirim ke <paramref name="lapor"/>.</summary>
    public static async Task PasangAsync(RencanaPasang rencana, IPelakuProses pelaku, IPengunduh pengunduh, IProgress<string>? lapor = null, CancellationToken ct = default)
    {
        var rahasia = rencana.Langkah.SelectMany(l => l.Rahasia ?? []).ToArray();
        string Bersih(string s) { foreach (var r in rahasia) s = s.Replace(r, "******"); return s; }
        var no = 0;
        foreach (var l in rencana.Langkah)
        {
            ct.ThrowIfCancellationRequested();
            lapor?.Report($"[{++no}/{rencana.Langkah.Count}] {l.Judul}");
            if (l.Unduh)
            {
                if (!l.UnduhDari!.StartsWith("https://", StringComparison.Ordinal)) throw new ServerSetupException("Unduhan hanya lewat HTTPS.");
                await pengunduh.UnduhAsync(l.UnduhDari, l.UnduhKe!, lapor, ct);
                var hash = Convert.ToHexString(await HashAsync(l.UnduhKe!, ct)).ToLowerInvariant();
                if (l.Sha256 is not null && !string.Equals(hash, l.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Delete(l.UnduhKe!); } catch { }
                    throw new ServerSetupException("Checksum SHA-256 berkas unduhan tidak cocok, berkas dibuang. Pemasangan dibatalkan.");
                }
                continue;
            }
            var args = (l.Argumen ?? []).Select(a => RahasiaKeNilai(a, l)).ToList();
            var (kode, keluaran) = await pelaku.JalankanAsync(l.Berkas!, args, l.ButuhAdmin, l.Stdin, ct);
            if (kode != 0 && !(kode == 3010 && l.Berkas == "msiexec")) throw new ServerSetupException($"Langkah \"{l.Judul}\" gagal (kode {kode}). {Bersih(keluaran).Trim()}".TrimEnd());
        }
        lapor?.Report("MariaDB terpasang");
    }

    private static string RahasiaKeNilai(string arg, LangkahPasang l) => l.Rahasia is { Count: > 0 } r ? arg.Replace("[[pw]]", r[0]) : arg;

    private static async Task<byte[]> HashAsync(string berkas, CancellationToken ct)
    {
        await using var s = File.OpenRead(berkas);
        return await SHA256.HashDataAsync(s, ct);
    }

    private static string Acak(int panjang)
    {
        const string huruf = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
        var sb = new char[panjang];
        for (var i = 0; i < panjang; i++) sb[i] = huruf[RandomNumberGenerator.GetInt32(huruf.Length)];
        return new string(sb);
    }
}

/// <summary>Pelaksana nyata: Windows memakai runas (UAC), Linux memakai pkexec bila bukan root.</summary>
public sealed class ProsesNyata : IPelakuProses
{
    public async Task<(int Kode, string Keluaran)> JalankanAsync(string berkas, IReadOnlyList<string> argumen, bool admin, string? stdin, CancellationToken ct)
    {
        var win = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
        var psi = new ProcessStartInfo { CreateNoWindow = true };
        var pakaiPkexec = !win && admin && !Environment.IsPrivilegedProcess;
        if (win)
        {
            psi.FileName = berkas;
            psi.UseShellExecute = true; // runas tidak bisa menangkap keluaran atau stdin
            if (admin && !Environment.IsPrivilegedProcess) psi.Verb = "runas";
            psi.Arguments = string.Join(' ', argumen.Select(Kutip));
            using var p = Process.Start(psi) ?? throw new ServerSetupException("Proses tidak bisa dijalankan.");
            await p.WaitForExitAsync(ct);
            return (p.ExitCode, "");
        }
        psi.FileName = pakaiPkexec ? "pkexec" : berkas;
        if (pakaiPkexec) psi.ArgumentList.Add(berkas);
        foreach (var a in argumen) psi.ArgumentList.Add(a);
        psi.RedirectStandardOutput = psi.RedirectStandardError = true;
        psi.RedirectStandardInput = stdin is not null;
        psi.UseShellExecute = false;
        using var proc = Process.Start(psi) ?? throw new ServerSetupException("Proses tidak bisa dijalankan.");
        if (stdin is not null) { await proc.StandardInput.WriteAsync(stdin); proc.StandardInput.Close(); }
        var o = proc.StandardOutput.ReadToEndAsync(ct);
        var e = proc.StandardError.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct);
        return (proc.ExitCode, await o + await e);
    }

    private static string Kutip(string a) => a.Contains(' ') ? "\"" + a + "\"" : a;
}

public sealed class UnduhHttp : IPengunduh
{
    public async Task UnduhAsync(string url, string tujuan, IProgress<string>? lapor, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        var total = resp.Content.Headers.ContentLength ?? 0;
        await using var src = await resp.Content.ReadAsStreamAsync(ct);
        await using var dst = File.Create(tujuan);
        var buf = new byte[81920];
        long baca = 0, terakhir = 0;
        int n;
        while ((n = await src.ReadAsync(buf, ct)) > 0)
        {
            await dst.WriteAsync(buf.AsMemory(0, n), ct);
            baca += n;
            if (lapor is not null && baca - terakhir >= 5_000_000) { terakhir = baca; lapor.Report(total > 0 ? $"Diunduh {baca / 1_000_000} / {total / 1_000_000} MB" : $"Diunduh {baca / 1_000_000} MB"); }
        }
    }
}
