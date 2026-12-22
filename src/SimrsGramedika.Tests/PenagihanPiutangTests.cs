using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class PenagihanPiutangTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PENAGIHAN_PIUTANG_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_penagihan_piutang_fixture.";
        }
    }

    [FixtureFact]
    public async Task SusunTagihanUbahStatusDanHapus()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_penagihan_piutang_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PENAGIHAN_PIUTANG_FIXTURE_PORT")!),
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var s = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var nik = "T" + s; var pj = "Q" + s[..2]; var rek = "B" + s; var rawat = "R/" + s; var rm = "M" + s;
        await db.ExecAsync("INSERT INTO pegawai(nik,nama,stts_aktif) VALUES(@p0,'Penagih','AKTIF')", nik);
        await db.ExecAsync("INSERT INTO penjab(kd_pj,png_jawab,status) VALUES(@p0,'Asuransi','1')", pj);
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES(@p0,'Bank')", rek);
        await db.ExecAsync("INSERT INTO akun_penagihan_piutang(kd_rek,nama_bank,atas_nama,no_rek) VALUES(@p0,'Bank Uji','RS','123')", rek);
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES(@p0,'Pasien Uji')", rm);
        await db.ExecAsync("INSERT INTO reg_periksa(no_rawat,no_rkm_medis,status_lanjut) VALUES(@p0,@p1,'Ralan')", rawat, rm);
        await db.ExecAsync("INSERT INTO piutang_pasien(no_rawat,tgl_piutang,no_rkm_medis,status) VALUES(@p0,CURDATE(),@p1,'Belum Lunas')", rawat, rm);
        await db.ExecAsync("INSERT INTO detail_piutang_pasien(no_rawat,nama_bayar,kd_pj,totalpiutang,sisapiutang) VALUES(@p0,'A',@p1,7000,7000),(@p0,'B',@p1,3000,3000)", rawat, pj);
        var user = new AuthenticatedUser { UserId = nik, Permissions = new HashSet<string> { "penagihan_piutang_pasien" } };
        var svc = new PenagihanPiutangService(settings, user);
        var hari = DateTime.Today;

        await Assert.ThrowsAsync<InvalidOperationException>(() => new PenagihanPiutangService(settings, new AuthenticatedUser()).ReferensiAsync());
        var piutang = Assert.Single(await svc.PiutangAsync(pj, "", true, ""));
        Assert.Equal(10000, piutang.D("sisa"));
        Assert.Empty(await svc.PiutangAsync(pj, "Ranap", true, ""));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(hari, hari, nik, nik, pj, rek, "Tagihan", []));

        var no = await svc.SimpanAsync(hari, hari.AddDays(14), nik, nik, pj, rek, "Tagihan", [rawat]);
        Assert.StartsWith("PP" + hari.ToString("yyyyMMdd"), no);
        Assert.Empty(await svc.PiutangAsync(pj, "", true, ""));
        Assert.Single(await svc.PiutangAsync(pj, "", false, ""));
        var daftar = Assert.Single(await svc.DaftarAsync(hari, hari, "Proses Penagihan", no));
        Assert.Equal((14d, 10000d), (daftar.D("tempo"), daftar.D("total")));
        Assert.Single(await svc.RincianAsync(no));

        await svc.UbahStatusAsync(no, "Sudah Dibayar");
        Assert.Equal("Sudah Dibayar", await db.StrAsync("SELECT status FROM penagihan_piutang WHERE no_tagihan=@p0", no));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.HapusAsync(no));
        await new PenagihanPiutangService(settings, new AuthenticatedUser { IsAdminUtama = true }).HapusAsync(no);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM detail_penagihan_piutang WHERE no_tagihan=@p0", no));
    }
}
