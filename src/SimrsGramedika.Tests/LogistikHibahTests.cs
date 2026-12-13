using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class LogistikHibahTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_HIBAH_LOGISTIK_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_hibah_logistik_fixture.";
        }
    }

    [FixtureFact]
    public async Task Hibah_NonMedisDanDapur_TambahStokRiwayatDanJurnal()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_hibah_logistik_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_HIBAH_LOGISTIK_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO ipsrsbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('N1','Kertas','PCS','J1',10,1000,'1'),('N2','Tinta','PCS','J1',5,2000,'1')");
        await db.ExecAsync("INSERT INTO dapurbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('D1','Beras','PCS','Kering',20,500,'1')");
        await db.ExecAsync("INSERT INTO pemberihibah(kode_pemberi,nama_pemberi) VALUES('H1','Donatur Uji')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('HIP','Persediaan IP'),('KHI','Pendapatan Hibah IP'),('HDP','Persediaan DP'),('KHD','Pendapatan Hibah DP')");
        await db.ExecAsync("INSERT INTO set_akun(Hibah_Non_Medis,Kontra_Hibah_Non_Medis) VALUES('HIP','KHI')");
        await db.ExecAsync("INSERT INTO set_akun2(Hibah_Dapur,Kontra_Hibah_Dapur) VALUES('HDP','KHD')");
        var tgl = new DateTime(2026, 12, 5);
        var svc = new LogistikHibahService(settings, LogistikGudang.NonMedis);

        Assert.Equal("HN20261205001", await svc.NomorBerikutnyaAsync(tgl));
        Assert.Single(await svc.PemberiAsync());
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(tgl, "H1", "P1", " ", [new("N1", 1, 900)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(tgl, "H1", "P1", "sumbangan", [new("N1", 0, 900)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(tgl, "H1", "P1", "sumbangan", [new("N1", 1, 0)], "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(tgl, "H1", "P1", "sumbangan", [new("N1", 2, 900), new("TIDAKADA", 1, 10)], "P1"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM ipsrs_hibah"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));

        var no = await svc.SimpanAsync(tgl, "H1", "P1", "sumbangan alat tulis", [new("N1", 4, 900), new("N2", 1, 1800)], "P1");
        Assert.Equal("HN20261205001", no);
        var head = await db.FirstAsync("SELECT * FROM ipsrs_hibah WHERE no_hibah=@p0", no);
        Assert.Equal(5400d, Convert.ToDouble(head!["totalhibah"]));
        Assert.Equal(14d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));
        Assert.Equal(6d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N2'")));
        var d = await db.FirstAsync("SELECT * FROM ipsrs_detail_hibah WHERE kode_brng='N1'");
        Assert.Equal(3600d, Convert.ToDouble(d!["subtotalhibah"]));
        var rw = await db.FirstAsync("SELECT * FROM ipsrs_riwayat_barang WHERE kode_brng='N1'");
        Assert.Equal("Hibah", rw!.S("posisi"));
        Assert.Equal(4d, Convert.ToDouble(rw["masuk"]));
        Assert.Equal(14d, Convert.ToDouble(rw["stok_akhir"]));
        Assert.Equal(5400d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='HIP'")));
        Assert.Equal(5400d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='KHI'")));
        Assert.Equal(2, (await svc.DaftarAsync(tgl, tgl, "")).Count);
        Assert.Equal("HN20261205002", await svc.NomorBerikutnyaAsync(tgl));

        var dapur = new LogistikHibahService(settings, LogistikGudang.Dapur);
        Assert.Equal("HD20261205001", await dapur.SimpanAsync(tgl, "H1", "P1", "beras sumbangan", [new("D1", 10, 400)], "P1"));
        Assert.Equal(30d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM dapurbarang WHERE kode_brng='D1'")));
        Assert.Equal(4000d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='HDP'")));
        Assert.Equal(4000d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='KHD'")));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM dapur_riwayat_barang WHERE posisi='Hibah'"));
    }
}
