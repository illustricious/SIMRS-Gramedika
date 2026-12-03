using System.Diagnostics;
using System.Globalization;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;

namespace SimrsGramedika.Data.Pengaturan;

public sealed record BackupPeriode(DateOnly Awal, DateOnly Akhir);

public static class DatabaseBackup
{
    public static async Task SaveAsync(AuthenticatedUser? user, DatabaseSettings settings, string destination,
        CancellationToken cancellationToken = default)
        => await SaveCoreAsync(user, settings, destination, null, false, cancellationToken);

    /// <summary>Ekspor untuk sanitizer: tanpa database, trigger, routines, atau events.</summary>
    public static Task SaveSanitizerAsync(AuthenticatedUser? user, DatabaseSettings settings, string destination,
        CancellationToken cancellationToken = default) =>
        SaveCoreAsync(user, settings, destination, null, true, cancellationToken);

    /// <summary>Ekspor parsial kunjungan dalam rentang tanggal registrasi, termasuk struktur database.</summary>
    public static Task SavePeriodeAsync(AuthenticatedUser? user, DatabaseSettings settings, string destination,
        BackupPeriode periode, CancellationToken cancellationToken = default, bool formatSanitizer = false)
    {
        ArgumentNullException.ThrowIfNull(periode);
        if (periode.Awal > periode.Akhir) throw new ArgumentException("Tanggal awal tidak boleh setelah tanggal akhir.");
        return SaveCoreAsync(user, settings, destination, periode, formatSanitizer, cancellationToken);
    }

    private static async Task SaveCoreAsync(AuthenticatedUser? user, DatabaseSettings settings, string destination,
        BackupPeriode? periode, bool formatSanitizer, CancellationToken cancellationToken)
    {
        if (user is null)
            throw new UnauthorizedAccessException("Login ke SIMRS untuk menjalankan backup database.");

        var target = Path.GetFullPath(destination);
        if (File.Exists(target))
            throw new IOException("File sudah ada. Pilih nama file backup yang baru.");

        await using var connection = new MySqlConnection(settings.ToConnectionString());
        await connection.OpenAsync(cancellationToken);
        var mariaDb = connection.ServerVersion.Contains("MariaDB", StringComparison.OrdinalIgnoreCase);
        await using var sslStatus = new MySqlCommand("SHOW SESSION STATUS LIKE 'Ssl_cipher'", connection);
        await using var sslReader = await sslStatus.ExecuteReaderAsync(cancellationToken);
        if (!await sslReader.ReadAsync(cancellationToken))
            throw new IOException("Status TLS koneksi database tidak dapat diperiksa.");
        var usesTls = !sslReader.IsDBNull(1) && !string.IsNullOrEmpty(sslReader.GetString(1));
        await sslReader.DisposeAsync();
        var rencana = periode is null ? null : await BuatRencanaAsync(connection, settings.Database, periode, cancellationToken);
        await connection.CloseAsync();

        var client = mariaDb ? "mariadb-dump" : "mysqldump";
        var executable = FindClient(client);
        var optionsPath = Path.Combine(Path.GetTempPath(), $"simrs-dump-{Guid.NewGuid():N}.cnf");
        var partialPath = Path.Combine(Path.GetDirectoryName(target)!, $".simrs-dump-{Guid.NewGuid():N}.part");
        try
        {
            await using (var options = CreatePrivateFile(optionsPath))
            {
                var config = $"[client]\nuser={QuoteOption(settings.User)}\npassword={QuoteOption(settings.Password)}\n";
                await options.WriteAsync(Encoding.UTF8.GetBytes(config), cancellationToken);
            }

            ProcessStartInfo Siapkan()
            {
                var start = new ProcessStartInfo(executable)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                };
                start.Environment.Remove("MYSQL_PWD");
                foreach (var argument in new[]
                {
                    $"--defaults-file={optionsPath}", "--protocol=tcp", $"--host={settings.Host}",
                    $"--port={settings.Port.ToString(CultureInfo.InvariantCulture)}",
                    "--default-character-set=utf8mb4", "--single-transaction", "--quick",
                    "--skip-lock-tables", "--hex-blob",
                }) start.ArgumentList.Add(argument);
                if (formatSanitizer)
                {
                    start.ArgumentList.Add("--skip-comments");
                    start.ArgumentList.Add("--skip-extended-insert");
                }
                start.ArgumentList.Add(mariaDb
                    ? (usesTls ? "--ssl" : "--skip-ssl")
                    : (usesTls ? "--ssl-mode=REQUIRED" : "--ssl-mode=DISABLED"));
                if (mariaDb && usesTls) start.ArgumentList.Add("--ssl-verify-server-cert");
                if (!mariaDb)
                {
                    start.Environment["MYSQL_TEST_LOGIN_FILE"] = optionsPath + ".unused";
                    start.ArgumentList.Add("--no-tablespaces");
                    start.ArgumentList.Add("--set-gtid-purged=OFF");
                }
                return start;
            }

            async Task DumpAsync(FileStream output, IEnumerable<string> arguments)
            {
                var start = Siapkan();
                foreach (var arg in arguments) start.ArgumentList.Add(arg);
                using var process = Process.Start(start)
                    ?? throw new InvalidOperationException($"Utilitas {client} tidak dapat dijalankan.");
                var readErrors = ReadDiagnosticAsync(process.StandardError);
                try
                {
                    if (formatSanitizer)
                        await SalinUntukSanitizerAsync(process.StandardOutput.BaseStream, output, cancellationToken);
                    else
                        await process.StandardOutput.BaseStream.CopyToAsync(output, cancellationToken);
                    await process.WaitForExitAsync(cancellationToken);
                    var diagnostic = await readErrors;
                    if (process.ExitCode != 0)
                        throw new IOException($"Backup gagal ({client}, kode {process.ExitCode}). {diagnostic}");
                }
                finally
                {
                    if (!process.HasExited)
                    {
                        try { process.Kill(); }
                        catch (InvalidOperationException) when (process.HasExited) { }
                        await process.WaitForExitAsync();
                    }
                    await readErrors;
                }
            }

            async Task TulisAsync(FileStream output, string text) =>
                await output.WriteAsync(Encoding.UTF8.GetBytes(text), cancellationToken);

            await using (var output = CreatePrivateFile(partialPath))
            {
                if (rencana is null)
                {
                    if (formatSanitizer)
                    {
                        await TulisAsync(output, "-- EKSPOR UNTUK SANITASI: data belum disamarkan dan bukan backup penuh.\n");
                        await DumpAsync(output, ["--skip-triggers", "--", settings.Database]);
                    }
                    else
                        await DumpAsync(output, ["--routines", "--events", "--triggers", "--databases", "--", settings.Database]);
                }
                else
                {
                    await TulisAsync(output, $"-- EKSPOR PARSIAL: kunjungan tanggal {periode!.Awal:yyyy-MM-dd} s.d. {periode.Akhir:yyyy-MM-dd}.\n" +
                        "-- Bukan backup penuh: master, trigger, prosedur, data di luar kunjungan dan relasi tanpa kunci asing tidak disertakan.\n" +
                        "-- Impor ke database uji kosong; jangan gunakan untuk memulihkan database operasional.\n");
                    await DumpAsync(output, ["--no-data", "--skip-triggers", "--", settings.Database]);
                    await TulisAsync(output, "\n/*!40014 SET @SIMRS_OLD_FOREIGN_KEY_CHECKS=@@FOREIGN_KEY_CHECKS */;\n/*!40014 SET FOREIGN_KEY_CHECKS=0 */;\n");
                    foreach (var (where, tables) in rencana.GroupBy(x => x.Where).Select(g => (g.Key, g.Select(x => x.Tabel).ToArray())))
                    {
                        foreach (var batch in tables.Chunk(40))
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            try
                            {
                                await DumpAsync(output, ["--no-create-info", "--skip-triggers", "--skip-add-locks",
                                    $"--where={where}", "--", settings.Database, .. batch]);
                            }
                            catch (IOException ex)
                            {
                                throw new IOException($"Ekspor data periode gagal pada kelompok tabel {string.Join(", ", batch)}. {ex.Message}", ex);
                            }
                        }
                    }
                    await TulisAsync(output, "\n/*!40014 SET FOREIGN_KEY_CHECKS=@SIMRS_OLD_FOREIGN_KEY_CHECKS */;\n");
                }
                if (output.Length == 0) throw new IOException("Utilitas dump tidak menghasilkan data SQL.");
                await output.FlushAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(partialPath, target);
        }
        finally
        {
            try { File.Delete(optionsPath); }
            finally { File.Delete(partialPath); }
        }
    }

    /// <summary>Salin bytes tanpa mengubah data dan tolak pernyataan di luar format pembaca sanitizer.</summary>
    private static async Task SalinUntukSanitizerAsync(Stream input, Stream output, CancellationToken ct)
    {
        const int batasBaris = 16 * 1024 * 1024;
        var buffer = new byte[64 * 1024];
        using var baris = new MemoryStream();
        var dalamDdl = false;

        static bool Diterima(byte[] data, int count, ref bool dalamDdl)
        {
            var awal = 0;
            var akhir = count;
            static bool Spasi(byte x) => x is 9 or 10 or 11 or 12 or 13 or 32;
            while (awal < akhir && Spasi(data[awal])) awal++;
            while (akhir > awal && Spasi(data[akhir - 1])) akhir--;
            var line = data.AsSpan(awal, akhir - awal);
            if (line.IsEmpty) return true;
            if (dalamDdl)
            {
                if (line.StartsWith(") ENGINE="u8) || line.SequenceEqual(");"u8)) dalamDdl = false;
                return true;
            }
            if (line.StartsWith("CREATE TABLE `"u8)) { dalamDdl = true; return true; }
            if (line.StartsWith("INSERT INTO `"u8))
            {
                var rest = line[13..];
                var penutup = rest.IndexOf((byte)'`');
                if (penutup < 1 || line[^1] != (byte)';') return false;
                rest = rest[(penutup + 1)..];
                while (!rest.IsEmpty && Spasi(rest[0])) rest = rest[1..];
                return rest.StartsWith("VALUES"u8);
            }
            if (line.StartsWith("-- "u8) || line.SequenceEqual("--"u8) || line[0] == (byte)'#') return true;
            if (line.SequenceEqual("UNLOCK TABLES;"u8)) return true;
            if ((line.StartsWith("DROP TABLE IF EXISTS `"u8) || line.StartsWith("LOCK TABLES `"u8)) && line[^1] == (byte)';') return true;
            if (line.StartsWith("/*!"u8) && line.EndsWith("*/;"u8))
                return line[3..^3].IndexOf("*/"u8) < 0;
            return false;
        }

        async Task KirimBarisAsync()
        {
            var count = checked((int)baris.Length);
            var data = baris.GetBuffer();
            if (count >= 4 && data[0] == (byte)'/' && data[1] == (byte)'*' && data[2] == (byte)'M' && data[3] == (byte)'!')
            {
                var teks = Encoding.ASCII.GetString(data, 0, count).Trim();
                if (teks != @"/*M!999999\- enable the sandbox mode */" &&
                    teks != "/*M!100616 SET @OLD_NOTE_VERBOSITY=@@NOTE_VERBOSITY, NOTE_VERBOSITY=0 */;" &&
                    teks != "/*M!100616 SET NOTE_VERBOSITY=@OLD_NOTE_VERBOSITY */;")
                    throw new IOException("Metadata MariaDB belum didukung oleh format Khanza Sanitize. Gunakan backup penuh atau periksa versi utilitas dump.");
            }
            else
            {
                if (!Diterima(data, count, ref dalamDdl))
                    throw new IOException("Dump mengandung pernyataan yang belum didukung Khanza Sanitize; file tidak disimpan.");
                await output.WriteAsync(data.AsMemory(0, count), ct);
            }
            baris.SetLength(0);
        }
        int jumlah;
        while ((jumlah = await input.ReadAsync(buffer, ct)) > 0)
        {
            var mulai = 0;
            while (mulai < jumlah)
            {
                var akhir = Array.IndexOf(buffer, (byte)'\n', mulai, jumlah - mulai);
                var panjang = (akhir < 0 ? jumlah : akhir + 1) - mulai;
                if (baris.Length + panjang > batasBaris)
                    throw new IOException("Satu baris SQL melebihi batas 16 MiB Khanza Sanitize; data tidak diekspor.");
                baris.Write(buffer, mulai, panjang);
                mulai += panjang;
                if (akhir >= 0) await KirimBarisAsync();
            }
        }
        if (baris.Length > 0) await KirimBarisAsync();
        if (dalamDdl) throw new IOException("Definisi tabel belum lengkap; file tidak disimpan.");
    }

    private sealed record RencanaTabel(string Tabel, string Where);
    private sealed record ForeignKey(string Anak, string Induk, (string Anak, string Induk)[] Kolom);
    private static string NamaSql(string nama) => "`" + nama.Replace("`", "``") + "`";

    /// <summary>
    /// Akar adalah kunjungan terpilih, bukan pasien: menelusuri anak pasien akan menyertakan riwayat di luar rentang.
    /// Tabel tanpa no_rawat hanya disertakan bila metadata FK menunjukkan jalur menuju kunjungan.
    /// Data master dan tabel tanpa jalur terverifikasi sengaja tidak diekspor.
    /// </summary>
    private static async Task<List<RencanaTabel>> BuatRencanaAsync(MySqlConnection connection, string database,
        BackupPeriode periode, CancellationToken ct)
    {
        var tabel = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = new MySqlCommand("""
            SELECT c.TABLE_NAME,c.COLUMN_NAME,c.DATA_TYPE FROM information_schema.COLUMNS c
            JOIN information_schema.TABLES t ON t.TABLE_SCHEMA=c.TABLE_SCHEMA AND t.TABLE_NAME=c.TABLE_NAME
            WHERE c.TABLE_SCHEMA=@db AND t.TABLE_TYPE='BASE TABLE' ORDER BY c.TABLE_NAME,c.ORDINAL_POSITION
            """, connection))
        {
            cmd.Parameters.AddWithValue("@db", database);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var nama = reader.GetString(0);
                if (!tabel.TryGetValue(nama, out var kolom)) tabel[nama] = kolom = new(StringComparer.OrdinalIgnoreCase);
                kolom[reader.GetString(1)] = reader.GetString(2);
            }
        }
        static bool Teks(string? tipe) => tipe is "char" or "varchar" or "tinytext" or "text" or "mediumtext" or "longtext";
        if (!tabel.TryGetValue("reg_periksa", out var reg) || !Teks(reg.GetValueOrDefault("no_rawat")) ||
            !Teks(reg.GetValueOrDefault("no_rkm_medis")) || reg.GetValueOrDefault("tgl_registrasi") is not ("date" or "datetime" or "timestamp") ||
            !tabel.TryGetValue("pasien", out var pasien) || !Teks(pasien.GetValueOrDefault("no_rkm_medis")))
            throw new InvalidOperationException("Skema pasien atau registrasi tidak sesuai; ekspor periode dibatalkan.");

        var fkRows = new List<(string Anak, string Nama, string Induk, string Kolom, string KolomInduk)>();
        await using (var cmd = new MySqlCommand("""
            SELECT TABLE_NAME,CONSTRAINT_NAME,REFERENCED_TABLE_NAME,COLUMN_NAME,REFERENCED_COLUMN_NAME
            FROM information_schema.KEY_COLUMN_USAGE
            WHERE TABLE_SCHEMA=@db AND REFERENCED_TABLE_SCHEMA=@db AND REFERENCED_TABLE_NAME IS NOT NULL
            ORDER BY TABLE_NAME,CONSTRAINT_NAME,ORDINAL_POSITION
            """, connection))
        {
            cmd.Parameters.AddWithValue("@db", database);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) fkRows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4)));
        }
        var fks = fkRows.GroupBy(x => (x.Anak, x.Nama, x.Induk))
            .Select(g => new ForeignKey(g.Key.Anak, g.Key.Induk, g.Select(x => (x.Kolom, x.KolomInduk)).ToArray())).ToArray();
        var awal = periode.Awal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var akhir = periode.Akhir == DateOnly.MaxValue
            ? "`tgl_registrasi` <= '9999-12-31 23:59:59.999999'"
            : $"`tgl_registrasi` < '{periode.Akhir.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}'";
        var rentang = $"`tgl_registrasi` >= '{awal}' AND {akhir}";
        var kunjungan = $"SELECT `no_rawat` FROM `reg_periksa` WHERE {rentang}";
        var kelompok = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["reg_periksa"] = rentang,
            ["pasien"] = $"`no_rkm_medis` IN (SELECT `no_rkm_medis` FROM `reg_periksa` WHERE {rentang})",
        };
        foreach (var (nama, kolom) in tabel)
            if (!kelompok.ContainsKey(nama) && Teks(kolom.GetValueOrDefault("no_rawat"))) kelompok[nama] = $"`no_rawat` IN ({kunjungan})";

        // Gunakan jalur FK terpendek ke kunjungan; jangan pernah menurunkan lingkup dari tabel pasien.
        var kedalaman = kelompok.Keys.Where(k => !k.Equals("pasien", StringComparison.OrdinalIgnoreCase)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var level = 0; level < 8 && kedalaman.Count > 0; level++)
        {
            var berikut = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var fk in fks)
            {
                if (!kedalaman.Contains(fk.Induk) || kelompok.ContainsKey(fk.Anak) || !tabel.ContainsKey(fk.Anak) ||
                    fk.Anak.Equals("pasien", StringComparison.OrdinalIgnoreCase)) continue;
                var parent = NamaSql(fk.Induk);
                var anak = NamaSql(fk.Anak);
                var cocok = string.Join(" AND ", fk.Kolom.Select(k => $"{parent}.{NamaSql(k.Induk)}={anak}.{NamaSql(k.Anak)}"));
                kelompok[fk.Anak] = $"EXISTS (SELECT 1 FROM {parent} WHERE {cocok} AND ({kelompok[fk.Induk]}))";
                berikut.Add(fk.Anak);
            }
            kedalaman = berikut;
        }
        return kelompok.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase).Select(x => new RencanaTabel(x.Key, x.Value)).ToList();
    }

    private static async Task<string> ReadDiagnosticAsync(StreamReader errors)
    {
        const StringComparison ignoreCase = StringComparison.OrdinalIgnoreCase;
        string? diagnostic = null;
        while (await errors.ReadLineAsync() is { } line)
        {
            if (diagnostic is not null) continue;
            if (line.Contains("SSL", ignoreCase) || line.Contains("TLS", ignoreCase) || line.Contains("certificate", ignoreCase))
            {
                diagnostic = line.Contains("server does not support", ignoreCase)
                    ? "Server database tidak menawarkan TLS. Aktifkan TLS di server atau pilih profil koneksi yang mendukung TLS."
                    : "Periksa konfigurasi TLS dan sertifikat server database.";
            }
            else if (line.Contains("Access denied", ignoreCase) || line.Contains("command denied", ignoreCase)
                || line.Contains("privilege", ignoreCase))
                diagnostic = "Periksa kredensial dan izin ekspor pada akun koneksi MySQL/MariaDB di profil aktif.";
            else if (line.Contains("Unknown database", ignoreCase))
                diagnostic = "Periksa nama database pada profil koneksi aktif.";
            else if (line.Contains("Can't connect", ignoreCase) || line.Contains("Lost connection", ignoreCase))
                diagnostic = "Periksa koneksi jaringan, host, dan port database pada profil aktif.";
            else if (line.Contains("unknown option", ignoreCase) || line.Contains("unknown variable", ignoreCase))
                diagnostic = "Versi utilitas dump tidak mendukung salah satu opsi backup.";
        }
        return diagnostic ?? "Periksa kompatibilitas versi utilitas dump dan izin akun koneksi database.";
    }

    private static string FindClient(string client)
    {
        var fileName = OperatingSystem.IsWindows() ? client + ".exe" : client;
        foreach (var entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            var directory = entry.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(directory)) continue;
            var candidate = Path.Combine(directory, fileName);
            if (File.Exists(candidate)) return candidate;
        }
        throw new InvalidOperationException($"Utilitas {client} tidak ditemukan. Pasang klien database yang sesuai, tambahkan folder bin ke PATH, lalu buka ulang aplikasi.");
    }

    private static FileStream CreatePrivateFile(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            using var identity = WindowsIdentity.GetCurrent();
            var security = new FileSecurity();
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            security.AddAccessRule(new FileSystemAccessRule(identity.User!, FileSystemRights.FullControl, AccessControlType.Allow));
            return new FileInfo(path).Create(FileMode.CreateNew, FileSystemRights.FullControl,
                FileShare.None, 4096, FileOptions.Asynchronous, security);
        }

        return new FileStream(path, new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Options = FileOptions.Asynchronous,
            UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
        });
    }

    private static string QuoteOption(string value) =>
        "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
}
