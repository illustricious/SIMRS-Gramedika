using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Pengaturan;
using SimrsGramedika.UI.Modules.Shared;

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
