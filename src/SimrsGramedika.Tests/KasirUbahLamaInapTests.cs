using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class KasirUbahLamaInapTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_UBAH_LAMA_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_ubah_lama_fixture.";
        }
    }

    [FixtureFact]
    public async Task UbahLamaInapMenghitungUlangBiayaKamarDanMenolakYangTidakSah()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_ubah_lama_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_UBAH_LAMA_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var masuk = DateTime.Today.AddDays(-3);
        const string ubah = "RI/UL0001", ditagih = "RI/UL0002";
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien,tgl_lahir) VALUES ('RM1','Pasien Satu','1990-01-01')");
        await db.ExecAsync("INSERT INTO penjab(kd_pj,png_jawab) VALUES ('PJ','Penjamin Uji')");
        await db.ExecAsync("INSERT INTO bangsal(kd_bangsal,nm_bangsal,status) VALUES ('BG','Bangsal Uji','1')");
        await db.ExecAsync("INSERT INTO kamar(kd_kamar,kd_bangsal,kelas,status,trf_kamar) VALUES ('KM','BG','Kelas 1','KOSONG',100000)");
        foreach (var rawat in new[] { ubah, ditagih })
        {
            await db.ExecAsync("""
                INSERT INTO reg_periksa(no_reg,no_rawat,tgl_registrasi,jam_reg,kd_dokter,no_rkm_medis,biaya_reg,stts,status_lanjut,kd_pj,status_bayar)
                VALUES ('001',@p0,@p1,'07:00:00','DR','RM1',0,'Sudah','Ranap','PJ','Belum Bayar')
                """, rawat, masuk);
            await db.ExecAsync("""
                INSERT INTO kamar_inap(no_rawat,kd_kamar,tgl_masuk,jam_masuk,tgl_keluar,jam_keluar,lama,ttl_biaya,stts_pulang,trf_kamar)
                VALUES (@p0,'KM',@p1,'08:00:00',@p2,'20:00:00',1,100000,'Sehat',100000)
                """, rawat, masuk, masuk);
        }
        var petugas = new AuthenticatedUser { UserId = "uji", Permissions = new HashSet<string> { "billing_ranap" } };
        var tanpaHak = new AuthenticatedUser { UserId = "lain", Permissions = new HashSet<string> { "billing_ralan" } };
        await using var ctx = SimrsGramedikaDbContextFactory.Create(settings);
        var kasir = new KasirRepository(ctx);
        UbahKamarInap Isi(DateTime? keluar, TimeSpan? jamKeluar, decimal lama) =>
            new("KM", masuk, new(8, 0, 0), masuk, new(8, 0, 0), keluar, jamKeluar, lama);

        await Assert.ThrowsAsync<InvalidOperationException>(() => kasir.UbahLamaInapAsync(ubah, [Isi(masuk.AddDays(3), new(8, 0, 0), 3)], tanpaHak));
        await Assert.ThrowsAsync<ArgumentException>(() => kasir.UbahLamaInapAsync(ubah, [Isi(masuk.AddDays(-1), new(8, 0, 0), 1)], petugas));
        await Assert.ThrowsAsync<ArgumentException>(() => kasir.UbahLamaInapAsync(ubah, [Isi(masuk.AddDays(3), new(8, 0, 0), -1)], petugas));
        await Assert.ThrowsAsync<ArgumentException>(() => kasir.UbahLamaInapAsync(ubah, [Isi(masuk.AddDays(3), null, 3)], petugas));
        Assert.Equal(100000, await db.CountAsync("SELECT ttl_biaya FROM kamar_inap WHERE no_rawat=@p0", ubah));

        await kasir.UbahLamaInapAsync(ubah, [Isi(masuk.AddDays(3), new(8, 0, 0), 3)], petugas);
        Assert.Equal(300000, await db.CountAsync("SELECT ttl_biaya FROM kamar_inap WHERE no_rawat=@p0", ubah));
        Assert.Equal(3, await db.CountAsync("SELECT lama FROM kamar_inap WHERE no_rawat=@p0", ubah));
        ctx.ChangeTracker.Clear();
        var daftar = await kasir.DaftarKamarInapUbahAsync(ubah);
        var satu = Assert.Single(daftar);
        Assert.Equal(masuk.AddDays(3), satu.TglKeluar);
        Assert.Equal(300000m, satu.Total);

        await db.ExecAsync("INSERT INTO nota_inap(no_rawat,no_nota,tanggal,jam) VALUES (@p0,'NT0001',CURDATE(),'10:00:00')", ditagih);
        await Assert.ThrowsAsync<InvalidOperationException>(() => kasir.UbahLamaInapAsync(ditagih, [Isi(masuk.AddDays(3), new(8, 0, 0), 3)], petugas));
        Assert.Equal(100000, await db.CountAsync("SELECT ttl_biaya FROM kamar_inap WHERE no_rawat=@p0", ditagih));
    }
}
