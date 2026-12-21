using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class KasHarianTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_KAS_HARIAN_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_kas_harian_fixture.";
        }
    }

    [FixtureFact]
    public async Task PengeluaranDanPemasukanLainMenjurnalDanBatalMembalik()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_kas_harian_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_KAS_HARIAN_FIXTURE_PORT")!),
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var s = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var nip = "K" + s; var kat = "C" + s[..3]; var biaya = "B1" + s[..4]; var kas = "B2" + s[..4];
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES(@p0,'Kasir Kas','1')", nip);
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES(@p0,'Beban'),(@p1,'Kas')", biaya, kas);
        await db.ExecAsync("INSERT INTO kategori_pengeluaran_harian(kode_kategori,nama_kategori,kd_rek,kd_rek2) VALUES(@p0,'Listrik',@p1,@p2)", kat, biaya, kas);
        await db.ExecAsync("INSERT INTO kategori_pemasukan_lain(kode_kategori,nama_kategori,kd_rek,kd_rek2) VALUES(@p0,'Sewa',@p1,@p2)", kat, biaya, kas);
        var user = new AuthenticatedUser { UserId = nip, Permissions = new HashSet<string> { "pengeluaran", "pemasukan_lain" } };
        var keluar = new KasHarianService(settings, user, JenisKasHarian.Pengeluaran);
        var masuk = new KasHarianService(settings, user, JenisKasHarian.Pemasukan);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new KasHarianService(settings, new AuthenticatedUser(), JenisKasHarian.Pengeluaran).DaftarAsync(DateTime.Today, DateTime.Today, ""));
        await Assert.ThrowsAsync<ArgumentException>(() => keluar.SimpanAsync(DateTime.Now, nip, kat, 0, "x"));
        await Assert.ThrowsAsync<ArgumentException>(() => masuk.SimpanAsync(DateTime.Now, nip, kat, 5, "x"));

        var no = await keluar.SimpanAsync(DateTime.Now, nip, kat, 2500, "Bayar listrik");
        Assert.StartsWith("PH" + DateTime.Today.ToString("yyyyMMdd"), no);
        decimal Sum(string rek, string col, string n) => Convert.ToDecimal(db.ScalarAsync($"SELECT IFNULL(SUM({col}),0) FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal IN (SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", rek, n).Result);
        Assert.Equal((2500m, 2500m), (Sum(biaya, "debet", no), Sum(kas, "kredit", no)));
        Assert.Single(await keluar.DaftarAsync(DateTime.Today, DateTime.Today, "listrik"));
        await keluar.HapusAsync(no);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM pengeluaran_harian WHERE no_keluar=@p0", no));
        Assert.Equal(0m, Sum(biaya, "debet-kredit", no));

        var no2 = await masuk.SimpanAsync(DateTime.Now, nip, kat, 4000, "Sewa ruang", "Sewa kantin");
        Assert.StartsWith("PL", no2);
        Assert.Equal((4000m, 4000m), (Sum(kas, "debet", no2), Sum(biaya, "kredit", no2)));
        await masuk.HapusAsync(no2);
        Assert.Equal((0, 0m), (await db.CountAsync("SELECT COUNT(*) FROM pemasukan_lain WHERE no_masuk=@p0", no2), Sum(kas, "debet-kredit", no2)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => masuk.HapusAsync(no2));
    }
}
