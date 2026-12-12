using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class PasienGabungTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PASIEN_GABUNG_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_pasien_gabung_fixture.";
        }
    }

    private static DatabaseSettings Fixture() => new() { Host = "127.0.0.1", Database = "simrs_pasien_gabung_fixture", User = "root",
        Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PASIEN_GABUNG_FIXTURE_PORT")!) };

    [Fact]
    public async Task TanpaHakDitolakSebelumKoneksi()
    {
        var svc = new PasienGabungService(new DatabaseSettings { Host = "127.0.0.1", Port = 1 }, new AuthenticatedUser());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GabungAsync("A", "B"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.HapusAsync("A"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.NamaAsync("A"));
    }

    [Fact]
    public void DaftarTabelTidakGanda()
        => Assert.Equal(PasienGabungService.Tabel.Length, PasienGabungService.Tabel.Select(t => t.Tabel).Distinct().Count());

    [FixtureFact]
    public async Task Gabung_MemindahkanDataDanMenghapusSumber_BentrokTujuanMenang()
    {
        var settings = Fixture();
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES('S1','Sumber'),('T1','Tujuan'),('X1','Lain')");
        await db.ExecAsync("INSERT INTO catatan_pasien(no_rkm_medis,catatan) VALUES('S1','c1')");
        await db.ExecAsync("INSERT INTO pasien_wearable(no_rkm_medis,tanggal,item) VALUES('S1','2026-01-01 08:00:00','heartRate')");
        await db.ExecAsync("INSERT INTO personal_pasien(no_rkm_medis,gambar,password) VALUES('S1','a','x'),('T1','b','y')");
        var user = new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string> { "pasien" } };
        var svc = new PasienGabungService(settings, user);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.GabungAsync("S1", "S1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.GabungAsync("S1", "TIDAKADA"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.GabungAsync("TIDAKADA", "T1"));
        Assert.Equal("Tujuan", await svc.NamaAsync("T1"));
        Assert.Null(await svc.NamaAsync("TIDAKADA"));

        var hasil = await svc.GabungAsync("S1", "T1");
        Assert.Equal(1, hasil.Dipindah["catatan_pasien"]);
        Assert.Equal(1, hasil.Dipindah["pasien_wearable"]);
        Assert.Contains("personal_pasien", hasil.Dibuang);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM pasien WHERE no_rkm_medis='S1'"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM catatan_pasien WHERE no_rkm_medis='T1'"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM pasien_wearable WHERE no_rkm_medis='T1'"));
        Assert.Equal("b", await db.StrAsync("SELECT gambar FROM personal_pasien WHERE no_rkm_medis='T1'"));
    }

    [FixtureFact]
    public async Task Hapus_TolakBilaAdaKunjunganAtauDataTerkait_HapusBilaBersih()
    {
        var settings = Fixture();
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES('H1','Bersih'),('H2','Berkunjung'),('H3','Berpiutang')");
        await db.ExecAsync("INSERT INTO reg_periksa(no_reg,no_rawat,tgl_registrasi,jam_reg,no_rkm_medis) VALUES('001','2026/01/01/000001','2026-01-01','08:00:00','H2')");
        await db.ExecAsync("INSERT INTO peminjaman_berkas(peminjam,id_ruang,no_rkm_medis,tgl_pinjam,tgl_kembali,nip,status_pinjam) VALUES('x','R1','H3','2026-01-01','2026-01-02','n','Masih Dipinjam')");
        var user = new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string> { "pasien" } };
        var svc = new PasienGabungService(settings, user);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.HapusAsync("TIDAKADA"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.HapusAsync("H2"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.HapusAsync("H3"));
        Assert.Equal(2, await db.CountAsync("SELECT COUNT(*) FROM pasien WHERE no_rkm_medis IN('H2','H3')"));

        await svc.HapusAsync("H1");
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM pasien WHERE no_rkm_medis='H1'"));
    }
}
