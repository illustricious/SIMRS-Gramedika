using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Pengaturan;
using SimrsGramedika.UI.Modules.Shared;
using SimrsGramedika.Data.Sql;
using System.Diagnostics;

namespace SimrsGramedika.Tests;

public class DatabaseBackupTests
{
    private sealed class BackupFixtureFactAttribute : FactAttribute
    {
        public BackupFixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_REGISTRASI_FIXTURE_PORT"), out _))
                Skip = "Memerlukan MariaDB fixture sintetis.";
        }
    }

    [BackupFixtureFact]
    public async Task Backup_ExportsSyntheticDatabaseWhenServerHasNoTls()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_REGISTRASI_FIXTURE_PORT")!),
            Database = "simrs_registrasi_fixture",
            User = "root"
        };
        var path = Path.Combine(Path.GetTempPath(), $"simrs-test-backup-{Guid.NewGuid():N}.sql");
        try
        {
            await DatabaseBackup.SaveAsync(new AuthenticatedUser(), settings, path);
            var sql = await File.ReadAllTextAsync(path);
            Assert.Contains("CREATE TABLE `pasien`", sql);
            await Assert.ThrowsAsync<IOException>(() => DatabaseBackup.SaveAsync(new AuthenticatedUser(), settings, path));
        }
        finally { File.Delete(path); }
    }

    [BackupFixtureFact]
    public async Task EksporPeriode_MemulihkanHanyaKunjunganDanRincianTerpilih()
    {
        var port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_REGISTRASI_FIXTURE_PORT")!);
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var namaSumber = "simrs_exp_" + suffix;
        var namaPulih = "simrs_pulih_" + suffix;
        var root = new DatabaseSettings { Host = "127.0.0.1", Port = port, Database = "simrs_registrasi_fixture", User = "root" };
        DatabaseSettings Set(string nama) => new() { Host = "127.0.0.1", Port = port, Database = nama, User = "root" };
        var path = Path.Combine(Path.GetTempPath(), $"simrs-periode-{suffix}.sql");
        var pathSanitizer = Path.Combine(Path.GetTempPath(), $"simrs-periode-san-{suffix}.sql");
        var pathSemua = Path.Combine(Path.GetTempPath(), $"simrs-semua-san-{suffix}.sql");
        var pathTerlaluBesar = Path.Combine(Path.GetTempPath(), $"simrs-besar-san-{suffix}.sql");
        var pathPenuh = Path.Combine(Path.GetTempPath(), $"simrs-penuh-{suffix}.sql");
        await using var admin = await Db.OpenAsync(root);
        try
        {
            await admin.ExecAsync($"CREATE DATABASE `{namaSumber}`");
            await admin.ExecAsync($"CREATE DATABASE `{namaPulih}`");
            await using (var db = await Db.OpenAsync(Set(namaSumber)))
            {
                await db.ExecAsync("CREATE TABLE pasien(no_rkm_medis varchar(15) PRIMARY KEY, nama varchar(60)) ENGINE=InnoDB");
                await db.ExecAsync("CREATE TABLE reg_periksa(no_rawat varchar(20) PRIMARY KEY,no_rkm_medis varchar(15),tgl_registrasi datetime, FOREIGN KEY(no_rkm_medis) REFERENCES pasien(no_rkm_medis)) ENGINE=InnoDB");
                await db.ExecAsync("CREATE TABLE order_uji(no_order varchar(20) PRIMARY KEY,no_rawat varchar(20), FOREIGN KEY(no_rawat) REFERENCES reg_periksa(no_rawat)) ENGINE=InnoDB");
                await db.ExecAsync("CREATE TABLE detail_uji(no_order varchar(20), nilai varchar(50), FOREIGN KEY(no_order) REFERENCES order_uji(no_order)) ENGINE=InnoDB");
                await db.ExecAsync("CREATE TABLE luar_cakupan(isi varchar(40)) ENGINE=InnoDB");
                await db.ExecAsync("CREATE TRIGGER trigger_uji BEFORE INSERT ON luar_cakupan FOR EACH ROW SET NEW.isi=NEW.isi");
                await db.ExecAsync("CREATE TABLE lampiran_ralan(no_rawat varchar(20), isi BLOB, FOREIGN KEY(no_rawat) REFERENCES reg_periksa(no_rawat)) ENGINE=InnoDB");
                await db.ExecAsync("INSERT INTO pasien VALUES ('P1','PASIEN_TERPIIH'),('P2','PASIEN_DI_LUAR')");
                await db.ExecAsync("INSERT INTO reg_periksa VALUES ('R1','P1','2026-01-31 23:59:59'),('R2','P1','2025-12-31'),('R3','P2','2026-02-01')");
                await db.ExecAsync("INSERT INTO order_uji VALUES ('O1','R1'),('O2','R2'),('O3','R3')");
                await db.ExecAsync("INSERT INTO detail_uji VALUES ('O1','DETAIL_TERPILIH'),('O2','DETAIL_LAMA'),('O3','DETAIL_LAIN')");
                await db.ExecAsync("INSERT INTO luar_cakupan VALUES ('TABEL_TANPA_RELASI')");
                await db.ExecAsync("INSERT INTO lampiran_ralan VALUES ('R1',0x00275CFF)");
            }
            var periode = new BackupPeriode(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
            await DatabaseBackup.SavePeriodeAsync(new AuthenticatedUser(), Set(namaSumber), path, periode);
            var sql = await File.ReadAllTextAsync(path);
            Assert.Contains("DETAIL_TERPILIH", sql);
            Assert.DoesNotContain("DETAIL_LAMA", sql);
            Assert.DoesNotContain("DETAIL_LAIN", sql);
            Assert.DoesNotContain("PASIEN_DI_LUAR", sql);
            Assert.DoesNotContain("TABEL_TANPA_RELASI", sql);
            Assert.Contains("Bukan backup penuh", sql);

            await DatabaseBackup.SaveAsync(new AuthenticatedUser(), Set(namaSumber), pathPenuh);
            var sqlPenuh = await File.ReadAllTextAsync(pathPenuh);
            Assert.Contains("CREATE DATABASE", sqlPenuh);
            Assert.Contains("trigger_uji", sqlPenuh);
            await DatabaseBackup.SaveSanitizerAsync(new AuthenticatedUser(), Set(namaSumber), pathSemua);
            await DatabaseBackup.SavePeriodeAsync(new AuthenticatedUser(), Set(namaSumber), pathSanitizer, periode, formatSanitizer: true);
            var sqlSanitizer = await File.ReadAllTextAsync(pathSanitizer);
            var sqlSemua = await File.ReadAllTextAsync(pathSemua);
            Assert.DoesNotContain("/*M!", sqlSanitizer);
            Assert.DoesNotContain("/*M!", sqlSemua);
            Assert.DoesNotContain("CREATE DATABASE", sqlSemua);
            Assert.DoesNotContain("trigger_uji", sqlSemua);
            Assert.Contains("DETAIL_TERPILIH", sqlSanitizer);
            Assert.Contains("00275CFF", sqlSanitizer, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DETAIL_LAMA", sqlSanitizer);
            Assert.Contains("DETAIL_LAMA", sqlSemua);
            if (Environment.GetEnvironmentVariable("SIMRS_SANITIZER_EXE") is { Length: > 0 } sanitizer)
            {
                await PastikanSanitizerAsync(sanitizer, pathSanitizer, expectOlder: false);
                await PastikanSanitizerAsync(sanitizer, pathSemua, expectOlder: true);
            }

            await using (var db = await Db.OpenAsync(Set(namaSumber)))
            {
                await db.ExecAsync("CREATE TABLE lampiran_uji(id INT PRIMARY KEY, isi LONGBLOB) ENGINE=InnoDB");
                await db.ExecAsync("INSERT INTO lampiran_uji VALUES (1, REPEAT('a',8388608))");
            }
            var terlaluBesar = await Assert.ThrowsAsync<IOException>(() =>
                DatabaseBackup.SaveSanitizerAsync(new AuthenticatedUser(), Set(namaSumber), pathTerlaluBesar));
            Assert.Contains("16 MiB", terlaluBesar.Message);
            Assert.False(File.Exists(pathTerlaluBesar));

            var start = new ProcessStartInfo("mariadb") { UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardError = true };
            foreach (var arg in new[] { "--no-defaults", "--host=127.0.0.1", $"--port={port}", "--user=root", "--skip-ssl", "--default-character-set=utf8mb4", namaPulih })
                start.ArgumentList.Add(arg);
            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEndAsync();
            await using (var input = File.OpenRead(path)) await input.CopyToAsync(process.StandardInput.BaseStream);
            process.StandardInput.Close();
            await process.WaitForExitAsync();
            Assert.True(process.ExitCode == 0, await errors);
            await using var pulih = await Db.OpenAsync(Set(namaPulih));
            Assert.Equal(1, await pulih.CountAsync("SELECT COUNT(*) FROM pasien"));
            Assert.Equal(1, await pulih.CountAsync("SELECT COUNT(*) FROM reg_periksa"));
            Assert.Equal(1, await pulih.CountAsync("SELECT COUNT(*) FROM order_uji"));
            Assert.Equal(1, await pulih.CountAsync("SELECT COUNT(*) FROM detail_uji"));
            Assert.Equal(1, await pulih.CountAsync("SELECT COUNT(*) FROM lampiran_ralan"));
            Assert.Equal(0, await pulih.CountAsync("SELECT COUNT(*) FROM luar_cakupan"));
        }
        finally
        {
            File.Delete(path);
            File.Delete(pathSanitizer);
            File.Delete(pathSemua);
            File.Delete(pathTerlaluBesar);
            File.Delete(pathPenuh);
            await admin.ExecAsync($"DROP DATABASE IF EXISTS `{namaSumber}`");
            await admin.ExecAsync($"DROP DATABASE IF EXISTS `{namaPulih}`");
        }
    }

    private static async Task PastikanSanitizerAsync(string executable, string input, bool expectOlder, bool checkData = true)
    {
        var rules = input + ".tsv";
        var result = input + ".sanitized.sql";
        async Task Run(params string[] args)
        {
            var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var arg in args) start.ArgumentList.Add(arg);
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            Assert.True(process.ExitCode == 0, $"{await output} {await errors}");
        }
        try
        {
            await Run("plan", input, rules);
            // Seluruh isi uji sintetis; ini bukan anjuran mempertahankan data pasien nyata.
            var review = await File.ReadAllTextAsync(rules);
            await File.WriteAllTextAsync(rules, review.Replace("\treview", "\tkeep"), new System.Text.UTF8Encoding(false));
            await Run("sanitize", input, rules, result);
            var output = await File.ReadAllTextAsync(result);
            if (checkData)
            {
                Assert.Contains("DETAIL_TERPILIH", output);
                if (expectOlder) Assert.Contains("DETAIL_LAMA", output);
                else Assert.DoesNotContain("DETAIL_LAMA", output);
            }
        }
        finally { File.Delete(rules); File.Delete(result); }
    }

    private sealed class SanitizerSchemaFixtureFactAttribute : FactAttribute
    {
        public SanitizerSchemaFixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_SANITIZER_FULL_FIXTURE_PORT"), out _) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SIMRS_SANITIZER_EXE")))
                Skip = "Memerlukan skema Khanza sintetis kosong dan executable sanitizer.";
        }
    }

    [SanitizerSchemaFixtureFact]
    public async Task FormatSanitizer_DapatDiprosesPadaSkemaKhanzaSintetis()
    {
        var port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_SANITIZER_FULL_FIXTURE_PORT")!);
        var sanitizer = Environment.GetEnvironmentVariable("SIMRS_SANITIZER_EXE")!;
        var settings = new DatabaseSettings { Host = "127.0.0.1", Port = port, User = "root", Database = "simrs_sanitize_schema_fixture" };
        var semua = Path.Combine(Path.GetTempPath(), $"simrs-schema-san-{Guid.NewGuid():N}.sql");
        var periode = Path.Combine(Path.GetTempPath(), $"simrs-schema-periode-{Guid.NewGuid():N}.sql");
        try
        {
            await using var db = await Db.OpenAsync(settings);
            Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM pasien"));
            Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM reg_periksa"));
            await DatabaseBackup.SaveSanitizerAsync(new AuthenticatedUser(), settings, semua);
            await PastikanSanitizerAsync(sanitizer, semua, expectOlder: false, checkData: false);
            await DatabaseBackup.SavePeriodeAsync(new AuthenticatedUser(), settings, periode,
                new BackupPeriode(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)), formatSanitizer: true);
            await PastikanSanitizerAsync(sanitizer, periode, expectOlder: false, checkData: false);
        }
        finally { File.Delete(semua); File.Delete(periode); }
    }

    [Fact]
    public async Task EksporPeriode_MenolakRentangTerbalik()
    {
        var periode = new BackupPeriode(new DateOnly(2026, 2, 1), new DateOnly(2026, 1, 1));
        await Assert.ThrowsAsync<ArgumentException>(() => DatabaseBackup.SavePeriodeAsync(new AuthenticatedUser(), new DatabaseSettings(), "hasil.sql", periode));
    }

    [Fact]
    public void BackupTile_IsVisibleInMenuUForEmployeesAndAdmins()
    {
        var key = LegacyTilePermissions.DatabaseBackupTile;
        var menuIndex = Array.FindIndex(LegacyMenuCatalog.Categories, label => label.StartsWith("[U]"));
        Assert.Contains(LegacyMenuCatalog.Tiles[menuIndex], tile => tile.Key == key);
        Assert.True(LegacyTilePermissions.CanSeeTile(new AuthenticatedUser { IsAdminUtama = true }, key));
        Assert.True(LegacyTilePermissions.CanSeeTile(new AuthenticatedUser(), key));
    }

    [Fact]
    public async Task Backup_RejectsMissingSessionBeforePreparingOutput()
    {
        var settings = new DatabaseSettings();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            DatabaseBackup.SaveAsync(null, settings, ""));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            DatabaseBackup.SaveAsync(new AuthenticatedUser(), settings, ""));
    }
}
