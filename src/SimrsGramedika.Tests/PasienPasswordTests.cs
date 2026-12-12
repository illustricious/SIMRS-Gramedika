using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class PasienPasswordTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PASIEN_PASSWORD_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_pasien_password_fixture.";
        }
    }

    [Fact]
    public async Task TanpaHakDitolakSebelumKoneksi()
    {
        var svc = new PasienPasswordService(new DatabaseSettings { Host = "127.0.0.1", Port = 1 }, new AuthenticatedUser());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.BacaAsync("RM1"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SimpanAsync("RM1", "x"));
    }

    [FixtureFact]
    public async Task Simpan_MengenkripsiSepertiKhanzaDanMengganti()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_pasien_password_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PASIEN_PASSWORD_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES('RM1','Pasien Uji')");
        var svc = new PasienPasswordService(settings, new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string> { "pasien" } });

        Assert.Equal("", await svc.BacaAsync("RM1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync("TIDAKADA", "x"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync("RM1", new string('x', 51)));

        await svc.SimpanAsync("RM1", "rahasia1");
        Assert.Equal("rahasia1", await svc.BacaAsync("RM1"));
        Assert.Equal("rahasia1", await db.StrAsync("SELECT CAST(AES_DECRYPT(password,'windi') AS CHAR) FROM personal_pasien WHERE no_rkm_medis='RM1'"));

        await db.ExecAsync("UPDATE personal_pasien SET gambar='foto.jpg' WHERE no_rkm_medis='RM1'");
        await svc.SimpanAsync("RM1", "baru2");
        Assert.Equal("baru2", await svc.BacaAsync("RM1"));
        Assert.Equal("foto.jpg", await db.StrAsync("SELECT gambar FROM personal_pasien WHERE no_rkm_medis='RM1'"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM personal_pasien WHERE no_rkm_medis='RM1'"));
    }
}
