using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class CatatanRanapTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_CATATAN_RANAP_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_catatan_ranap_fixture.";
        }
    }

    private static Dictionary<string, string> Hais() => new()
    {
        ["tanggal"] = "2026-12-01", ["ETT"] = "1", ["CVL"] = "0", ["IVL"] = "0", ["UC"] = "2", ["VAP"] = "0", ["IAD"] = "0", ["PLEB"] = "0",
        ["ISK"] = "1", ["ILO"] = "0", ["HAP"] = "0", ["Tinea"] = "0", ["Scabies"] = "0", ["DEKU"] = "TIDAK",
    };

    [Fact]
    public async Task TanpaIzinDitolakSebelumKoneksi()
    {
        var repo = new CatatanRanapRepository(new DatabaseSettings { Host = "127.0.0.1", Port = 1 });
        var u = new AuthenticatedUser();
        foreach (var spec in CatatanRanap.Semua)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(u, spec, "R1", new Dictionary<string, string>()));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.UbahAsync(u, spec, "R1", new Dictionary<string, string>()));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.HapusAsync(u, spec, "R1", new Dictionary<string, string>()));
        }
    }

    [Fact]
    public void Validasi_MenolakIsianTidakSah()
    {
        Assert.Null(CatatanRanapRepository.Validasi(CatatanRanap.Hais, Hais()));
        var salahAngka = Hais(); salahAngka["ETT"] = "-1";
        Assert.Contains("ETT", CatatanRanapRepository.Validasi(CatatanRanap.Hais, salahAngka));
        var kosong = Hais(); kosong["UC"] = "";
        Assert.Contains("UC", CatatanRanapRepository.Validasi(CatatanRanap.Hais, kosong));
        var panjang = Hais(); panjang["SPUTUM"] = new string('x', 201);
        Assert.Contains("200", CatatanRanapRepository.Validasi(CatatanRanap.Hais, panjang));

        var kls = new Dictionary<string, string> { ["tanggal"] = "2026-12-01", ["Minimal"] = "TIDAK", ["Partial"] = "TIDAK", ["Total"] = "TIDAK" };
        Assert.Contains("IYA", CatatanRanapRepository.Validasi(CatatanRanap.Klasifikasi, kls));
        kls["Partial"] = "IYA";
        Assert.Null(CatatanRanapRepository.Validasi(CatatanRanap.Klasifikasi, kls));
        kls["Total"] = "MUNGKIN";
        Assert.NotNull(CatatanRanapRepository.Validasi(CatatanRanap.Klasifikasi, kls));
    }

    [FixtureFact]
    public async Task SimpanUbahHapus_MengikutiKunciDanKamarGabung()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_catatan_ranap_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_CATATAN_RANAP_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES('RM1','Ibu'),('RM2','Bayi')");
        await db.ExecAsync("INSERT INTO reg_periksa(no_rawat,no_rkm_medis) VALUES('R1','RM1'),('R2','RM2')");
        await db.ExecAsync("INSERT INTO kamar_inap(no_rawat,kd_kamar,tgl_masuk,jam_masuk) VALUES('R1','K1','2026-11-30','08:00:00'),('R1','K2','2026-12-01','09:00:00')");
        await db.ExecAsync("INSERT INTO kamar(kd_kamar,kd_bangsal,statusdata) VALUES('K1','B1','1'),('K2','B1','1')");
        await db.ExecAsync("INSERT INTO reg_periksa(no_rawat,no_rkm_medis) VALUES('R3','RM1')");
        await db.ExecAsync("INSERT INTO ranap_gabung(no_rawat,no_rawat2) VALUES('R1','R2')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES('P1','Petugas Satu','1')");
        await db.ExecAsync("INSERT INTO insiden_keselamatan(kode_insiden,nama_insiden) VALUES('I01','Jatuh')");

        var user = new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string> { "data_HAIs", "klasifikasi_pasien_ranap", "insiden_keselamatan_pasien" } };
        var repo = new CatatanRanapRepository(settings);
        Assert.Equal("K2", await repo.KamarAsync("R1"));
        Assert.Equal("K2", await repo.KamarAsync("R2"));

        // Data HAIs: bayi gabung memakai kamar ibunya, ganda ditolak, ubah tidak menyentuh kamar.
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(user, CatatanRanap.Hais, "R3", Hais())); // tanpa kamar
        await repo.SimpanAsync(user, CatatanRanap.Hais, "R2", Hais());
        Assert.Equal("K2", await db.StrAsync("SELECT kd_kamar FROM data_HAIs WHERE no_rawat='R2'"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(user, CatatanRanap.Hais, "R2", Hais()));
        var ubah = Hais(); ubah["UC"] = "5"; ubah["DEKU"] = "IYA"; ubah["SPUTUM"] = "Kultur positif";
        await repo.UbahAsync(user, CatatanRanap.Hais, "R2", ubah);
        Assert.Equal("5", await db.StrAsync("SELECT UC FROM data_HAIs WHERE no_rawat='R2'"));
        Assert.Equal("IYA", await db.StrAsync("SELECT DEKU FROM data_HAIs WHERE no_rawat='R2'"));
        var tanpaBaris = Hais(); tanpaBaris["tanggal"] = "2026-12-09";
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.UbahAsync(user, CatatanRanap.Hais, "R2", tanpaBaris));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(user, CatatanRanap.Hais, "TIDAKADA", Hais()));
        await repo.HapusAsync(user, CatatanRanap.Hais, "R2", new Dictionary<string, string> { ["tanggal"] = "2026-12-01" });
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM data_HAIs"));

        // Klasifikasi.
        var kls = new Dictionary<string, string> { ["tanggal"] = "2026-12-01", ["Minimal"] = "IYA", ["Partial"] = "TIDAK", ["Total"] = "TIDAK" };
        await repo.SimpanAsync(user, CatatanRanap.Klasifikasi, "R1", kls);
        Assert.Equal("K2", await db.StrAsync("SELECT kd_kamar FROM data_klasifikasi_pasien_ranap WHERE no_rawat='R1'"));
        kls["Minimal"] = "TIDAK"; kls["Total"] = "IYA";
        await repo.UbahAsync(user, CatatanRanap.Klasifikasi, "R1", kls);
        Assert.Equal("IYA", await db.StrAsync("SELECT `Total` FROM data_klasifikasi_pasien_ranap WHERE no_rawat='R1'"));

        // Insiden: petugas dan jenis insiden harus ada, tidak bisa diubah, hapus memakai tanggal dan jam.
        var insiden = new Dictionary<string, string>
        {
            ["tgl_kejadian"] = "2026-12-01", ["jam_kejadian"] = "10:15:00", ["tgl_lapor"] = "2026-12-01", ["jam_lapor"] = "11:00:00",
            ["kode_insiden"] = "I01", ["nip"] = "P1", ["lokasi"] = "Kamar K2", ["kronologis"] = "Pasien terpeleset", ["unit_terkait"] = "Ranap",
            ["akibat"] = "Memar", ["tindakan_insiden"] = "Diperiksa dokter", ["identifikasi_masalah"] = "Lantai basah", ["rtl"] = "Pasang tanda",
        };
        var salah = new Dictionary<string, string>(insiden) { ["nip"] = "XX" };
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(user, CatatanRanap.Insiden, "R1", salah));
        await repo.SimpanAsync(user, CatatanRanap.Insiden, "R1", insiden);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.UbahAsync(user, CatatanRanap.Insiden, "R1", insiden));
        await repo.HapusAsync(user, CatatanRanap.Insiden, "R1", new Dictionary<string, string> { ["tgl_kejadian"] = "2026-12-01", ["jam_kejadian"] = "10:15:00" });
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM insiden_keselamatan_pasien"));
    }
}
