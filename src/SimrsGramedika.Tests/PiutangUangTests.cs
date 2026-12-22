using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class PiutangUangTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PIUTANG_UANG_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_piutang_uang_fixture.";
        }
    }

    [FixtureFact]
    public async Task PinjamBayarDanBatalMenjurnalDanMengubahSisa()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_piutang_uang_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PIUTANG_UANG_FIXTURE_PORT")!),
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var s = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
        var nip = "P" + s; var pem = "M" + s; var piutang = "R1" + s; var kas = "R2" + s; var akun = "Kas " + s;
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES(@p0,'Bendahara','1')", nip);
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES(@p0,'Piutang Lain'),(@p1,'Kas')", piutang, kas);
        await db.ExecAsync("INSERT INTO peminjampiutang(kode_peminjam,nama_peminjam,alamat,no_telp,kd_rek,status) VALUES(@p0,'Koperasi','-','-',@p1,'1')", pem, piutang);
        await db.ExecAsync("INSERT INTO akun_bayar(nama_bayar,kd_rek,ppn) VALUES(@p0,@p1,0)", akun, kas);
        var user = new AuthenticatedUser { UserId = nip, Permissions = new HashSet<string> { "piutang_lainlain", "bayar_piutang_lain" } };
        var svc = new PiutangUangService(settings, user);
        var hari = DateTime.Today;
        decimal Saldo(string rek, string n) => Convert.ToDecimal(db.ScalarAsync(
            "SELECT IFNULL(SUM(debet-kredit),0) FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal IN (SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", rek, n).Result);
        async Task<(decimal, string)> Sisa(string n) => (Convert.ToDecimal(await db.ScalarAsync("SELECT sisapiutang FROM piutang_lainlain WHERE nota_piutang=@p0", n)),
            (await db.StrAsync("SELECT status FROM piutang_lainlain WHERE nota_piutang=@p0", n))!);

        await Assert.ThrowsAsync<InvalidOperationException>(() => new PiutangUangService(settings, new AuthenticatedUser()).DaftarAsync(hari, hari, ""));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(hari, hari, nip, pem, akun, 0, ""));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(hari, hari.AddDays(-1), nip, pem, akun, 100, ""));

        var a = await svc.SimpanAsync(hari, hari.AddDays(30), nip, pem, akun, 10000, "Pinjaman A");
        var b = await svc.SimpanAsync(hari, hari.AddDays(30), nip, pem, akun, 5000, "Pinjaman B");
        Assert.StartsWith("PLL" + hari.ToString("yyyyMMdd"), a);
        Assert.NotEqual(a, b);
        Assert.Equal((10000m, -10000m), (Saldo(piutang, a), Saldo(kas, a)));

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.BayarAsync(hari, akun, "", [new(a, 10001)]));
        Assert.Equal(2, await svc.BayarAsync(hari, akun, "", [new(a, 4000), new(b, 5000)]));
        Assert.Equal((6000m, "Belum Lunas"), await Sisa(a));
        Assert.Equal((0m, "Sudah Lunas"), await Sisa(b));
        Assert.Equal((6000m, -6000m), (Saldo(piutang, a), Saldo(kas, a)));
        Assert.Contains(await svc.BelumLunasAsync(a), r => r.S("nota_piutang") == a);
        Assert.Empty(await svc.BelumLunasAsync(b));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.BayarAsync(hari, akun, "", [new(a, 100)]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.HapusAsync(a));

        await svc.BatalBayarAsync(hari, a, kas, akun);
        Assert.Equal((10000m, "Belum Lunas"), await Sisa(a));
        Assert.Equal((10000m, -10000m), (Saldo(piutang, a), Saldo(kas, a)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.BatalBayarAsync(hari, a, kas, akun));
        await svc.HapusAsync(a);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM piutang_lainlain WHERE nota_piutang=@p0", a));
        Assert.Equal((0m, 0m), (Saldo(piutang, a), Saldo(kas, a)));
    }
}
