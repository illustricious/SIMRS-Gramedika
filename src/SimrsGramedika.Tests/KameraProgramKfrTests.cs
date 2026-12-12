using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class KameraProgramKfrTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PROGRAM_KFR_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_program_kfr_fixture.";
        }
    }

    [Fact]
    public async Task TanpaIzinDitolakSebelumKoneksi()
    {
        var svc = new KameraProgramKfrService(new DatabaseSettings { Host = "127.0.0.1", Port = 1 }, new AuthenticatedUser());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.KirimAsync("R1"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SimpanFotoAsync("R1", [1]));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.BacaFotoAsync("R1"));
    }

    [FixtureFact]
    public async Task AntreanDanFoto_MengikutiAmbilPhotoJava()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_program_kfr_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PROGRAM_KFR_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO layanan_program_kfr(no_rawat_layanan,no_rawat,tanggal,nip,program) VALUES('R0','S1','2026-12-01 08:00:00','P1','Latihan'),('R0','S2','2026-12-02 08:00:00','P1','Latihan')");
        var user = new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string> { "layanan_program_kfr" } };
        var svc = new KameraProgramKfrService(settings, user);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.KirimAsync("TIDAKADA"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanFotoAsync("TIDAKADA", [1, 2, 3]));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanFotoAsync("S1", []));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanFotoAsync("S1", new byte[KameraProgramKfrService.UkuranMaks + 1]));

        // Antrean hanya berisi satu sesi; bukti lama (Khanza dan Gramedika) dihapus saat mengantrekan ulang.
        await db.ExecAsync("INSERT INTO antrilayananprogramkfr(no_rawat) VALUES('S2')");
        await db.ExecAsync("INSERT INTO bukti_layanan_program_kfr(no_rawat,photo) VALUES('S1','lama.jpg')");
        Assert.True(await svc.AdaBuktiKhanzaAsync("S1"));
        await svc.SimpanFotoAsync("S1", [1, 2, 3]);
        Assert.Equal([1, 2, 3], await svc.BacaFotoAsync("S1"));
        await svc.KirimAsync("S1");
        Assert.Equal("S1", await db.StrAsync("SELECT no_rawat FROM antrilayananprogramkfr"));
        Assert.Equal(1L, await db.ScalarAsync("SELECT COUNT(*) FROM antrilayananprogramkfr"));
        Assert.False(await svc.AdaBuktiKhanzaAsync("S1"));
        Assert.Null(await svc.BacaFotoAsync("S1"));

        // Mengganti foto dan menghapus sesi ikut menghapus fotonya (FK cascade pada migrasi).
        await svc.SimpanFotoAsync("S1", [9]);
        await svc.SimpanFotoAsync("S1", [7, 7]);
        Assert.Equal([7, 7], await svc.BacaFotoAsync("S1"));
    }
}
