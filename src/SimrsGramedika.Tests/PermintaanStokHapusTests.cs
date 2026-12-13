using SimrsGramedika.Config;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class PermintaanStokHapusTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_STOK_HAPUS_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_stok_hapus_fixture.";
        }
    }

    [FixtureFact]
    public async Task Hapus_HanyaYangBelumDivalidasi_DanRincianIkutTerhapus()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_stok_hapus_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_STOK_HAPUS_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO permintaan_stok_obat_pasien(no_permintaan,tgl_permintaan,jam,no_rawat,kd_dokter,status,tgl_validasi,jam_validasi) VALUES('PS1','2026-12-01','08:00:00','R1','D1','Belum','0000-00-00','00:00:00'),('PS2','2026-12-01','09:00:00','R2','D1','Sudah','2026-12-01','10:00:00')");
        await db.ExecAsync("INSERT INTO detail_permintaan_stok_obat_pasien(no_permintaan,kode_brng,jml,aturan_pakai) VALUES('PS1','B1',1,'x'),('PS2','B1',1,'x')");
        var repo = new FarmasiStokRepository(settings);

        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.HapusPermintaanStokPasienAsync("TIDAKADA"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.HapusPermintaanStokPasienAsync("PS2"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM permintaan_stok_obat_pasien WHERE no_permintaan='PS2'"));

        await repo.HapusPermintaanStokPasienAsync("PS1");
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM permintaan_stok_obat_pasien WHERE no_permintaan='PS1'"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM detail_permintaan_stok_obat_pasien WHERE no_permintaan='PS1'"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM detail_permintaan_stok_obat_pasien WHERE no_permintaan='PS2'"));
    }
}
