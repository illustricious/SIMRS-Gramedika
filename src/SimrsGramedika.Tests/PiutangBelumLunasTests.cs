using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class PiutangBelumLunasTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PIUTANG_MASSAL_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_piutang_massal_fixture.";
        }
    }

    [FixtureFact]
    public async Task PelunasanMassalAtomikMenjurnalDanMenolakSisaBerubah()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_piutang_massal_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PIUTANG_MASSAL_FIXTURE_PORT")!),
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var s = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        string r1 = $"2026/12/21/{s[..4]}A", r2 = $"2026/12/21/{s[..4]}B", rm = "PM" + s, nama = "Asuransi " + s;
        string rekPiutang = "P1" + s, rekKas = "P2" + s, rekDiskon = "P3" + s, rekHapus = "P4" + s;
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES(@p0,'Pasien Massal')", rm);
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES(@p0,'Piutang'),(@p1,'Kas'),(@p2,'Diskon'),(@p3,'Hapus')", rekPiutang, rekKas, rekDiskon, rekHapus);
        await db.ExecAsync("INSERT INTO akun_bayar VALUES('Kas Massal',@p0,0)", rekKas);
        await db.ExecAsync("INSERT INTO akun_piutang VALUES(@p0,@p1,'PJ')", nama, rekPiutang);
        await db.ExecAsync("DELETE FROM set_akun");
        await db.ExecAsync("INSERT INTO set_akun(Diskon_Piutang,Piutang_Tidak_Terbayar) VALUES(@p0,@p1)", rekDiskon, rekHapus);
        foreach (var r in new[] { r1, r2 })
        {
            await db.ExecAsync("INSERT INTO reg_periksa(no_rawat,no_rkm_medis,status_bayar) VALUES(@p0,@p1,'Sudah Bayar')", r, rm);
            await db.ExecAsync("INSERT INTO piutang_pasien(no_rawat,tgl_piutang,no_rkm_medis,status,totalpiutang,uangmuka,sisapiutang,tgltempo) VALUES(@p0,CURRENT_DATE(),@p1,'Belum Lunas',1000,0,1000,CURRENT_DATE())", r, rm);
            await db.ExecAsync("INSERT INTO detail_piutang_pasien(no_rawat,nama_bayar,kd_pj,totalpiutang,sisapiutang,tgltempo) VALUES(@p0,@p1,'',1000,1000,CURRENT_DATE())", r, nama);
        }
        string t1 = "T1" + s, t2 = "T2" + s;
        foreach (var (t, r) in new[] { (t1, r1), (t2, r2) })
        {
            await db.ExecAsync("INSERT INTO penagihan_piutang(no_tagihan,tanggal,tanggaltempo,tempo,nip,nip_menyetujui,kd_pj,catatan,kd_rek,status) VALUES(@p0,CURRENT_DATE(),CURRENT_DATE(),0,'x','x','','uji','x','Proses Penagihan')", t);
            await db.ExecAsync("INSERT INTO detail_penagihan_piutang(no_tagihan,no_rawat,sisapiutang) VALUES(@p0,@p1,1000)", t, r);
        }
        var svc = new PiutangPasienService(settings, new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string> { "piutang_pasien2" } });
        await Assert.ThrowsAsync<InvalidOperationException>(() => new PiutangPasienService(settings, new AuthenticatedUser()).BelumLunasPerAkunAsync(nama, ""));
        var daftar = await svc.BelumLunasPerAkunAsync(nama, "");
        Assert.Equal(2, daftar.Count);

        // Satu baris melebihi sisa: seluruh pelunasan batal.
        await Assert.ThrowsAsync<ArgumentException>(() => svc.BayarBanyakAsync(nama, "Kas Massal", DateTime.Today, "uji",
            [new(r1, 1000, 1000, 0, 0), new(r2, 1000, 1001, 0, 0)]));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM bayar_piutang WHERE no_rkm_medis=@p0", rm));
        // Sisa yang dilihat sudah usang: ditolak.
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.BayarBanyakAsync(nama, "Kas Massal", DateTime.Today, "uji", [new(r1, 900, 100, 0, 0)]));

        // r1 lunas penuh (800 tunai + 100 diskon + 100 tidak terbayar), r2 dicicil 400.
        Assert.Equal(2, await svc.BayarBanyakAsync(nama, "Kas Massal", DateTime.Today, "uji massal",
            [new(r1, 1000, 800, 100, 100), new(r2, 1000, 400, 0, 0)]));
        Assert.Equal(("Lunas", 0d, "Belum Lunas", 600d), (
            await db.StrAsync("SELECT status FROM piutang_pasien WHERE no_rawat=@p0", r1),
            Convert.ToDouble(await db.ScalarAsync("SELECT sisapiutang FROM detail_piutang_pasien WHERE no_rawat=@p0", r1)),
            await db.StrAsync("SELECT status FROM piutang_pasien WHERE no_rawat=@p0", r2),
            Convert.ToDouble(await db.ScalarAsync("SELECT sisapiutang FROM detail_piutang_pasien WHERE no_rawat=@p0", r2))));
        Assert.Equal((1000d, 800d, 100d, 100d), (
            Convert.ToDouble(await db.ScalarAsync("SELECT IFNULL(SUM(kredit),0) FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal IN (SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", rekPiutang, r1)),
            Convert.ToDouble(await db.ScalarAsync("SELECT IFNULL(SUM(debet),0) FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal IN (SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", rekKas, r1)),
            Convert.ToDouble(await db.ScalarAsync("SELECT IFNULL(SUM(debet),0) FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal IN (SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", rekDiskon, r1)),
            Convert.ToDouble(await db.ScalarAsync("SELECT IFNULL(SUM(debet),0) FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal IN (SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", rekHapus, r1))));
        Assert.Equal(("Sudah Dibayar", "Belum Lunas"), (await db.StrAsync("SELECT status FROM penagihan_piutang WHERE no_tagihan=@p0", t1),
            await db.StrAsync("SELECT status FROM penagihan_piutang WHERE no_tagihan=@p0", t2)));
        var sisa = Assert.Single(await svc.BelumLunasPerAkunAsync(nama, ""));
        Assert.Equal((r2, 600m), (sisa.NoRawat, sisa.Sisa));
    }
}
