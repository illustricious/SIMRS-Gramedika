using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class RiwayatPersalinanTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_RIWAYAT_PERSALINAN_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_riwayat_persalinan_fixture.";
        }
    }

    private static RiwayatPersalinanItem Item(string tgl = "2024-05-01") =>
        new(tgl, "RS Uji", "38 minggu", "Spontan", "Bidan", "Tidak ada", "P", "3200/49", "Sehat");

    [Fact]
    public async Task TanpaHakFormulirDitolakSebelumKoneksi()
    {
        var svc = new RiwayatPersalinanService(new DatabaseSettings { Host = "127.0.0.1", Port = 1 }, new AuthenticatedUser());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.DaftarAsync("RM1"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.TambahAsync("RM1", Item()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.HapusAsync("RM1", "2024-05-01"));
    }

    [Fact]
    public void FormulirPemakaiSesuaiJava()
    {
        Assert.False(RiwayatPersalinanService.RmDariIsianIbu(FormKeperawatanKebidanan.PenilaianAwal));
        Assert.False(RiwayatPersalinanService.RmDariIsianIbu(FormKeperawatanKebidananRanap.PenilaianAwal));
        Assert.True(RiwayatPersalinanService.RmDariIsianIbu(FormMedisRanapNeonatus.PenilaianAwal));
        Assert.True(RiwayatPersalinanService.RmDariIsianIbu(FormBayiBaruLahir.Pengkajian));
        Assert.Null(RiwayatPersalinanService.RmDariIsianIbu(FormKlinisKatalog.Semua.First(f => f.Tabel == "penilaian_mcu")));
    }

    [FixtureFact]
    public async Task TambahDaftarHapus_MengikutiAturanJava()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_riwayat_persalinan_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_RIWAYAT_PERSALINAN_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES('RM1','Ibu Uji')");
        var user = new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string> { FormBayiBaruLahir.Pengkajian.Izin } };
        var svc = new RiwayatPersalinanService(settings, user);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.TambahAsync("TIDAKADA", Item()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.TambahAsync("RM1", Item("kemarin")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.TambahAsync("RM1", Item() with { Tempat = " " }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.TambahAsync("RM1", Item() with { Tempat = new string('x', 31) }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.TambahAsync("RM1", Item() with { Jk = "X" }));

        await svc.TambahAsync("RM1", Item("2024-05-01"));
        await svc.TambahAsync("RM1", Item("2022-01-15") with { Jk = "L" });
        var daftar = await svc.DaftarAsync("RM1");
        Assert.Equal(["2022-01-15", "2024-05-01"], daftar.Select(d => d.TglThn));
        Assert.Equal("L", daftar[0].Jk);
        Assert.Empty(await svc.DaftarAsync("RM2"));

        await svc.HapusAsync("RM1", "2022-01-15");
        Assert.Single(await svc.DaftarAsync("RM1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.HapusAsync("RM1", "2022-01-15"));
    }
}
