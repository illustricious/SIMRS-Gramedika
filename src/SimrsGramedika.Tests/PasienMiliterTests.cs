using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class PasienMiliterTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PASIEN_MILITER_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_pasien_militer_fixture.";
        }
    }

    [Fact]
    public async Task TanpaHakDitolakSebelumKoneksi()
    {
        var svc = new PasienMiliterService(new DatabaseSettings { Host = "127.0.0.1", Port = 1 }, new AuthenticatedUser());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.BacaAsync("RM1", KesatuanPasien.Tni));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SimpanAsync("RM1", KesatuanPasien.Polri, null));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.MasterAsync(KesatuanPasien.Tni, "pangkat"));
    }

    [FixtureFact]
    public async Task SimpanBacaHapus_MengikutiKotakCentangJava()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_pasien_militer_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PASIEN_MILITER_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES('RM1','Pasien Uji')");
        foreach (var t in new[] { "tni", "polri" })
        {
            await db.ExecAsync($"INSERT INTO golongan_{t}(id,nama_golongan) VALUES(101,'Gol A'),(102,'Gol B')");
            await db.ExecAsync($"INSERT INTO pangkat_{t}(id,nama_pangkat) VALUES(201,'Pangkat A')");
            await db.ExecAsync($"INSERT INTO satuan_{t}(id,nama_satuan) VALUES(301,'Satuan A')");
            await db.ExecAsync($"INSERT INTO jabatan_{t}(id,nama_jabatan) VALUES(401,'Jabatan A')");
        }
        var user = new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string> { "pasien" } };
        var svc = new PasienMiliterService(settings, user);

        Assert.Contains(await svc.MasterAsync(KesatuanPasien.Tni, "golongan"), x => x is { Id: 102, Nama: "Gol B" });
        await Assert.ThrowsAsync<ArgumentException>(() => svc.MasterAsync(KesatuanPasien.Tni, "x; DROP TABLE pasien"));
        Assert.Null(await svc.BacaAsync("RM1", KesatuanPasien.Tni));

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync("TIDAKADA", KesatuanPasien.Tni, new(101, 201, 301, 401)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync("RM1", KesatuanPasien.Tni, new(999, 201, 301, 401)));
        Assert.Null(await svc.BacaAsync("RM1", KesatuanPasien.Tni));

        await svc.SimpanAsync("RM1", KesatuanPasien.Tni, new(101, 201, 301, 401));
        await svc.SimpanAsync("RM1", KesatuanPasien.Tni, new(102, 201, 301, 401)); // ganti, bukan dobel
        Assert.Equal(new DataMiliter(102, 201, 301, 401), await svc.BacaAsync("RM1", KesatuanPasien.Tni));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM pasien_tni WHERE no_rkm_medis='RM1'"));
        Assert.Null(await svc.BacaAsync("RM1", KesatuanPasien.Polri));

        await svc.SimpanAsync("RM1", KesatuanPasien.Polri, new(101, 201, 301, 401));
        await svc.SimpanAsync("RM1", KesatuanPasien.Tni, null); // kotak centang dimatikan
        Assert.Null(await svc.BacaAsync("RM1", KesatuanPasien.Tni));
        Assert.NotNull(await svc.BacaAsync("RM1", KesatuanPasien.Polri));

        // Hapus master: ditolak bila dipakai pasien, boleh bila tidak.
        var repo = new MasterRepository(settings);
        var polri = MenuMSpecs.Masters["btnGolonganPolri"];
        Assert.True(polri.CanDelete);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(polri, new() { ["id"] = 101 }));
        await repo.DeleteAsync(MenuMSpecs.Masters["btnGolonganTNI"], new() { ["id"] = 101 });
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM golongan_tni WHERE id=101"));
        foreach (var tombol in new[] { "btnSatuanTNI", "btnJabatanTNI", "btnPangkatTNI", "btnSatuanPolri", "btnJabatanPolri", "btnPangkatPolri" })
            Assert.True(MenuMSpecs.Masters[tombol].CanDelete, tombol);
    }
}
