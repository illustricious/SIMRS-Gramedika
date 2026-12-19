using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class HapusMasterTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_HAPUS_MASTER_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_hapus_master_fixture.";
        }
    }

    private static MasterSpec[] Specs() =>
    [
        .. new[] { MenuPSpecs.Masters, MenuNRSpecs.Masters, MenuKExtraSpecs.Masters, MenuMSpecs.Masters, MenuSSpecs.Masters }
            .SelectMany(k => k.Values).Where(s => HapusMaster.Pemakai.ContainsKey(s.Table)),
    ];

    [Fact]
    public void SemuaMasterTerdaftarPunyaTombolHapus()
    {
        var specs = Specs();
        Assert.Equal(HapusMaster.Pemakai.Keys.Order(), specs.Select(s => s.Table).Distinct().Order());
        Assert.All(specs, s => Assert.True(s.CanDelete, s.Table));
    }

    [FixtureFact]
    public async Task DitolakSelamaDipakai_LaluBisaDihapus()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_hapus_master_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_HAPUS_MASTER_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        var repo = new MasterRepository(settings);

        foreach (var spec in Specs())
        {
            var kunci = spec.Fields.Where(f => f.Key).ToDictionary(f => f.Column, _ => (object?)"X1");
            await db.ExecAsync($"INSERT INTO `{spec.Table}`({string.Join(',', kunci.Keys)}) VALUES({string.Join(',', kunci.Keys.Select(_ => "'X1'"))})");
            foreach (var (tabel, kolom) in HapusMaster.Pemakai[spec.Table])
            {
                await db.ExecAsync($"INSERT INTO `{tabel}`(`{kolom}`) VALUES('X1')");
                await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(spec, new(kunci)));
                await db.ExecAsync($"DELETE FROM `{tabel}`");
            }
            await repo.DeleteAsync(spec, new(kunci));
            Assert.Equal(0, await db.CountAsync($"SELECT COUNT(*) FROM `{spec.Table}`"));
        }
    }
}
