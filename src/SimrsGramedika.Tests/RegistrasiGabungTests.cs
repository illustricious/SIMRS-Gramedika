using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class RegistrasiGabungTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_REGISTRASI_GABUNG_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_registrasi_gabung_fixture.";
        }
    }

    private static DatabaseSettings Fixture() => new() { Host = "127.0.0.1", Database = "simrs_registrasi_gabung_fixture", User = "root",
        Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_REGISTRASI_GABUNG_FIXTURE_PORT")!) };

    [Fact]
    public async Task TanpaHakDitolakSebelumKoneksi()
    {
        var svc = new RegistrasiGabungService(new DatabaseSettings { Host = "127.0.0.1", Port = 1 }, new AuthenticatedUser());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GabungAsync("A", "B"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.PeriksaAsync("A", "B"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.KandidatAsync("A"));
    }

    [Fact]
    public void DaftarTabelTidakGandaDanTanpaReg()
    {
        Assert.Equal(RegistrasiGabungService.Tabel.Length, RegistrasiGabungService.Tabel.Distinct().Count());
        Assert.DoesNotContain("reg_periksa", RegistrasiGabungService.Tabel);
    }

    [FixtureFact]
    public async Task Gabung_MemindahkanDataKeTujuanDanMenghapusSumber()
    {
        var settings = Fixture();
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT IGNORE INTO pasien(no_rkm_medis,nm_pasien) VALUES('RG1','Satu'),('RG2','Dua')");
        await db.ExecAsync("""
            INSERT INTO reg_periksa(no_reg,no_rawat,tgl_registrasi,jam_reg,kd_dokter,no_rkm_medis,kd_poli,stts,stts_daftar,status_lanjut)
            VALUES('001','2026/12/01/000001','2026-12-01','08:00:00','D1','RG1','P1','Belum','Baru','Ralan'),
                  ('002','2026/12/01/000002','2026-12-01','09:00:00','D1','RG1','P1','Belum','Lama','Ralan'),
                  ('003','2026/12/01/000003','2026-12-01','10:00:00','D1','RG2','P1','Belum','Baru','Ralan'),
                  ('004','2026/12/01/000004','2026-12-01','11:00:00','D1','RG1','P1','Belum','Lama','Ralan'),
                  ('005','2026/12/01/000005','2026-12-01','12:00:00','D1','RG1','P1','Batal','Lama','Ralan')
            """);
        await db.ExecAsync("INSERT INTO catatan_perawatan(tanggal,jam,no_rawat,kd_dokter,catatan) VALUES('2026-12-01','08:10:00','2026/12/01/000001','D1','catat'),('2026-12-01','09:10:00','2026/12/01/000002','D1','sudah ada')");
        await db.ExecAsync("INSERT INTO rujuk(no_rujuk,no_rawat,rujuk_ke) VALUES('RJ1','2026/12/01/000001','RS A')");
        await db.ExecAsync("INSERT INTO billing(noindex,no_rawat,tgl_byr,no,nm_perawatan,pemisah,biaya,jumlah,tambahan,totalbiaya,status) VALUES(1,'2026/12/01/000004','2026-12-01','1','Registrasi','','1','1','0','1','Registrasi')");
        var user = new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string> { "registrasi" } };
        var svc = new RegistrasiGabungService(settings, user);

        var kandidat = await svc.KandidatAsync("2026/12/01/000001");
        Assert.Equal(["2026/12/01/000005", "2026/12/01/000004", "2026/12/01/000002"], kandidat.Select(k => k.NoRawat).ToArray());

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.GabungAsync("2026/12/01/000001", "2026/12/01/000001"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.GabungAsync("2026/12/01/000001", "TIDAKADA"));
        var beda = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.GabungAsync("2026/12/01/000001", "2026/12/01/000003"));
        Assert.Contains("No.RM berbeda", beda.Message);
        var batal = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.GabungAsync("2026/12/01/000001", "2026/12/01/000005"));
        Assert.Contains("billing", batal.Message);
        var ditagih = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.GabungAsync("2026/12/01/000001", "2026/12/01/000004"));
        Assert.Contains("billing", ditagih.Message);
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM reg_periksa WHERE no_rawat='2026/12/01/000001'"));

        // Sumber yang sudah ber-billing perlu persetujuan.
        Assert.True((await svc.PeriksaAsync("2026/12/01/000004", "2026/12/01/000002")).SumberTerverifikasi);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.GabungAsync("2026/12/01/000004", "2026/12/01/000002"));

        var hasil = await svc.GabungAsync("2026/12/01/000001", "2026/12/01/000002");
        Assert.Equal(1, hasil.Dipindah["catatan_perawatan"]);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM reg_periksa WHERE no_rawat='2026/12/01/000001'"));
        Assert.Equal(2, await db.CountAsync("SELECT COUNT(*) FROM catatan_perawatan WHERE no_rawat='2026/12/01/000002'"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM rujuk WHERE no_rawat='2026/12/01/000002'"));

        var disetujui = await svc.GabungAsync("2026/12/01/000004", "2026/12/01/000002", sumberTerverifikasiDisetujui: true);
        Assert.Equal(1, disetujui.Dipindah["billing"]);
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM billing WHERE no_rawat='2026/12/01/000002'"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM reg_periksa WHERE no_rawat='2026/12/01/000004'"));
    }

    [FixtureFact]
    public async Task DaftarIgd_MembuatPoliklinikIgdkBilaBelumAda()
    {
        var settings = Fixture();
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT IGNORE INTO pasien(no_rkm_medis,nm_pasien,tgl_lahir,tgl_daftar) VALUES('RGI1','Igd','1990-01-01','2020-01-01')");
        await db.ExecAsync("INSERT IGNORE INTO dokter(kd_dokter,nm_dokter) VALUES('DI1','Dokter Igd')");
        await db.ExecAsync("INSERT IGNORE INTO penjab(kd_pj,png_jawab) VALUES('UMU','UMUM')");
        await db.ExecAsync("DELETE FROM poliklinik WHERE kd_poli='IGDK'");

        var noRawat = await new RegistrasiService(settings).DaftarAsync(
            new("RGI1", "DI1", "IGDK", "UMU", "PJ", "ALAMAT", "DIRI SENDIRI", new DateTime(2026, 12, 2, 9, 0, 0)), new RegistrasiAkses(true, true));

        Assert.Equal("Unit IGD", await db.StrAsync("SELECT nm_poli FROM poliklinik WHERE kd_poli='IGDK'"));
        Assert.Equal("IGDK", await db.StrAsync("SELECT kd_poli FROM reg_periksa WHERE no_rawat=@p0", noRawat));
    }
}
