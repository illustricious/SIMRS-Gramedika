using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class BebanHutangLainTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_BEBAN_HUTANG_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_beban_hutang_fixture.";
        }
    }

    [Fact]
    public async Task TanpaIzinDitolakSebelumKoneksi()
    {
        var repo = new BebanHutangLainRepository(new DatabaseSettings { Host = "127.0.0.1", Port = 1 });
        var u = new AuthenticatedUser();
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DaftarHutangAsync(u, DateTime.Today, DateTime.Today, null, false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanHutangAsync(u, DateTime.Today, "P1", "K1", "", DateTime.Today, 1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(u, DateTime.Today, "H1", 1, "x", "Kas", "B1"));
    }

    [FixtureFact]
    public async Task HutangDanBayar_MenjagaSisaStatusDanJurnal()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_beban_hutang_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_BEBAN_HUTANG_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES('P1','Petugas Uji','1')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('BHL','Beban Hutang Lain'),('PMB','Pemberi'),('KAS','Kas'),('MDR','Mandiri')");
        await db.ExecAsync("INSERT INTO pemberi_hutang_lain(kode_pemberi_hutang,nama_pemberi_hutang,kd_rek,status) VALUES('PH1','Pemberi Uji','PMB','1'),('PH2','Tanpa Rek','','1')");
        await db.ExecAsync("INSERT INTO akun_bayar_hutang(nama_bayar,kd_rek) VALUES('Kas Uji','KAS'),('Mandiri H2H','MDR')");
        await db.ExecAsync("INSERT INTO set_akun_mandiri(kd_rek,kd_rek_biaya,kode_rs,kode_mcm,no_rekening) VALUES('MDR','KAS','RS','MCM','1')");
        await db.ExecAsync("INSERT INTO set_akun(Beban_Hutang_Lain) VALUES('BHL')");
        var repo = new BebanHutangLainRepository(settings);
        var tgl = new DateTime(2026, 12, 9);
        var user = new AuthenticatedUser { UserId = "P1", Permissions = new HashSet<string> { "beban_hutang_lain", "bayar_beban_hutang_lain" } };
        var hanyaHutang = new AuthenticatedUser { UserId = "P1", Permissions = new HashSet<string> { "beban_hutang_lain" } };
        async Task<long> NetAsync(string rek) => Convert.ToInt64(await db.ScalarAsync("SELECT COALESCE(SUM(debet)-SUM(kredit),0) FROM detailjurnal WHERE kd_rek=@p0", rek) ?? 0L);

        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanHutangAsync(user, tgl, "P1", "PH1", "x", tgl, 0));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanHutangAsync(user, tgl, "P1", "PH1", "x", tgl.AddDays(-1), 100));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanHutangAsync(user, tgl, "TIDAK", "PH1", "x", tgl, 100));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanHutangAsync(user, tgl, "P1", "PH2", "x", tgl, 100));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanHutangAsync(user, tgl, "P1", "XX", "x", tgl, 100));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM beban_hutang_lain"));

        Assert.Equal("BHL202612090001", await repo.NomorBerikutnyaAsync(tgl));
        var h1 = await repo.SimpanHutangAsync(user, tgl, "P1", "PH1", "Pinjaman A", tgl.AddDays(30), 1000);
        var h2 = await repo.SimpanHutangAsync(user, tgl, "P1", "PH1", "Pinjaman B", tgl.AddDays(30), 500);
        Assert.Equal(["BHL202612090001", "BHL202612090002"], [h1, h2]);
        Assert.Equal(1500, await NetAsync("BHL"));
        Assert.Equal(-1500, await NetAsync("PMB"));
        Assert.Equal(2, (await repo.DaftarHutangAsync(user, tgl, tgl, null, true)).Count);

        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(hanyaHutang, tgl, h1, 100, "x", "Kas Uji", "B1"));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.BayarAsync(user, tgl, h1, 0, "x", "Kas Uji", "B1"));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.BayarAsync(user, tgl, h1, 100, " ", "Kas Uji", "B1"));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.BayarAsync(user, tgl, h1, 1001, "x", "Kas Uji", "B1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(user, tgl, h1, 100, "x", "Mandiri H2H", "B1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(user, tgl, h1, 100, "x", "Tidak Ada", "B1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(user, tgl, "TIDAK", 100, "x", "Kas Uji", "B1"));

        await repo.BayarAsync(user, tgl, h1, 400, "Cicil 1", "Kas Uji", "B1");
        Assert.Equal(600, (await db.FirstAsync("SELECT sisahutang FROM beban_hutang_lain WHERE no_hutang=@p0", h1))!.D("sisahutang"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(user, tgl, h1, 100, "dobel", "Kas Uji", "B9"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.HapusHutangAsync(user, h1));
        await repo.BayarAsync(user, tgl.AddDays(1), h1, 600, "Lunas", "Kas Uji", "B2");
        Assert.Equal("Sudah Lunas", await db.StrAsync("SELECT status FROM beban_hutang_lain WHERE no_hutang=@p0", h1));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.BayarAsync(user, tgl.AddDays(2), h1, 1, "lebih", "Kas Uji", "B3"));
        Assert.Equal(1500, await NetAsync("BHL"));
        Assert.Equal(-500, await NetAsync("PMB"));
        Assert.Equal(-1000, await NetAsync("KAS"));

        var riwayat = await repo.DaftarBayarAsync(user, tgl, tgl.AddDays(1), "Pinjaman");
        Assert.Empty(riwayat);
        riwayat = await repo.DaftarBayarAsync(user, tgl, tgl.AddDays(1), h1);
        Assert.Equal(2, riwayat.Count);
        BayarBebanBaris Baris(Row r) => new(r.Dt("tgl_bayar")!.Value, r.S("kode_pemberi_hutang"), r.S("no_hutang"), r.S("kd_rek"), r.S("nama_bayar"), r.S("no_bukti"), r.D("besar_cicilan"));
        var b2 = Baris(riwayat.Single(r => r.S("no_bukti") == "B2"));
        var b1 = Baris(riwayat.Single(r => r.S("no_bukti") == "B1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BatalBayarAsync(hanyaHutang, b2));
        await repo.BatalBayarAsync(user, b2);
        Assert.Equal("Belum Lunas", await db.StrAsync("SELECT status FROM beban_hutang_lain WHERE no_hutang=@p0", h1));
        Assert.Equal(600, (await db.FirstAsync("SELECT sisahutang FROM beban_hutang_lain WHERE no_hutang=@p0", h1))!.D("sisahutang"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BatalBayarAsync(user, b2));
        await repo.BatalBayarAsync(user, b1);
        Assert.Equal(1000, (await db.FirstAsync("SELECT sisahutang FROM beban_hutang_lain WHERE no_hutang=@p0", h1))!.D("sisahutang"));

        await repo.HapusHutangAsync(user, h1);
        await repo.HapusHutangAsync(user, h2);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM beban_hutang_lain"));
        Assert.Equal(0, await NetAsync("BHL"));
        Assert.Equal(0, await NetAsync("PMB"));
        Assert.Equal(0, await NetAsync("KAS"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM (SELECT no_jurnal FROM detailjurnal GROUP BY no_jurnal HAVING SUM(debet)<>SUM(kredit)) x"));
    }
}
