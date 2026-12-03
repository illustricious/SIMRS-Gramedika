using SimrsGramedika.Config;
using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class MasterSekolahTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_SEKOLAH_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_sekolah_fixture.";
        }
    }

    [FixtureFact]
    public async Task CariTambahUbahHapusDanSaranKode()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", User = "root", Database = "simrs_sekolah_fixture",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_SEKOLAH_FIXTURE_PORT")!) };
        var repo = new MasterRepository(settings);
        var spec = MasterSekolah.Spec;
        Dictionary<string, object?> Data(string kode, string nama) => new() { ["kd_sekolah"] = kode, ["nm_sekolah"] = nama };
        Dictionary<string, object?> Kunci(string kode) => new() { ["kd_sekolah"] = kode };

        Assert.Equal("001", await repo.NextKeyAsync(spec));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SaveAsync(spec, Data("001", " "), null));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SaveAsync(spec, Data("123456", "Sekolah Uji"), null));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SaveAsync(spec, Data("001", new string('A', 41)), null));
        await repo.SaveAsync(spec, Data("001", "Sekolah Sintetis"), null);
        Assert.Equal("002", await repo.NextKeyAsync(spec));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SaveAsync(spec, Data("001", "Duplikat"), null));
        Assert.Single(await repo.ListAsync(spec, "Sintetis"));
        await repo.SaveAsync(spec, Data("010", "Sekolah Uji"), Kunci("001"));
        Assert.Empty(await repo.ListAsync(spec, "Sintetis"));
        Assert.Single(await repo.ListAsync(spec, "Sekolah Uji"));
        Assert.Equal("011", await repo.NextKeyAsync(spec));
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION FOREIGN_KEY_CHECKS=0, sql_mode=''");
        await db.ExecAsync("INSERT INTO skrining_perilaku_merokok_sekolah_remaja(no_rawat,tanggal,kd_sekolah,nip) VALUES('UJI',NOW(),'010','UJI')");
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(spec, Kunci("010")));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM skrining_perilaku_merokok_sekolah_remaja WHERE no_rawat='UJI'"));
        await repo.SaveAsync(spec, Data("011", "Sekolah Uji"), Kunci("010"));
        Assert.Equal("011", await db.StrAsync("SELECT kd_sekolah FROM skrining_perilaku_merokok_sekolah_remaja WHERE no_rawat='UJI'"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(spec, Kunci("011")));
        await db.ExecAsync("DELETE FROM skrining_perilaku_merokok_sekolah_remaja WHERE no_rawat='UJI'");
        await repo.DeleteAsync(spec, Kunci("011"));
        Assert.Empty(await repo.ListAsync(spec, "Sekolah Uji"));
    }
}
