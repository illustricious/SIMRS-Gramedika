using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class LogistikReturBeliTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_RETUR_LOGISTIK_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_retur_logistik_fixture.";
        }
    }

    [FixtureFact]
    public async Task Retur_NonMedisDanDapur_KurangiStokRiwayatDanJurnal()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_retur_logistik_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_RETUR_LOGISTIK_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO ipsrsbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('N1','Kertas','PCS','J1',10,1000,'1'),('N2','Tinta','PCS','J1',5,2000,'1')");
        await db.ExecAsync("INSERT INTO dapurbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('D1','Beras','PCS','Kering',20,500,'1')");
        await db.ExecAsync("INSERT INTO ipsrssuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier IP')");
        await db.ExecAsync("INSERT INTO dapursuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier DP')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('RIP','Retur IP'),('KIP','Kontra IP'),('RDP','Retur DP'),('KDP','Kontra DP')");
        await db.ExecAsync("INSERT INTO set_akun(Retur_Beli_Non_Medis,Kontra_Retur_Beli_Non_Medis) VALUES('RIP','KIP')");
        await db.ExecAsync("INSERT INTO set_akun2(Retur_Beli_Dapur,Kontra_Retur_Beli_Dapur) VALUES('RDP','KDP')");
        var tgl = new DateTime(2026, 12, 4);
        var svc = new LogistikReturBeliService(settings, LogistikGudang.NonMedis);

        Assert.Equal("TRB20261204001", await svc.NomorBerikutnyaAsync(tgl));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(tgl, "S1", "P1", " ", [new("N1", 1, 900, "F1")], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(tgl, "S1", "P1", "rusak", [new("N1", 0, 900, "F1")], "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(tgl, "S1", "P1", "rusak", [new("N1", 11, 900, "F1")], "P1"));
        // second line unknown → the first line's stock change is rolled back.
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(tgl, "S1", "P1", "rusak", [new("N1", 2, 900, "F1"), new("TIDAKADA", 1, 10, "F1")], "P1"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM ipsrsreturbeli"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));

        var no = await svc.SimpanAsync(tgl, "S1", "P1", "barang rusak", [new("N1", 3, 900, "F1"), new("N2", 1, 1800, "F2")], "P1");
        Assert.Equal("TRB20261204001", no);
        var head = await db.FirstAsync("SELECT * FROM ipsrsreturbeli WHERE no_retur_beli=@p0", no);
        Assert.Equal(4500d, Convert.ToDouble(head!["total"]));
        Assert.Equal("barang rusak", head.S("catatan"));
        Assert.Equal(7d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));
        Assert.Equal(4d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N2'")));
        var d = await db.FirstAsync("SELECT * FROM ipsrs_detail_returbeli WHERE kode_brng='N1'");
        Assert.Equal("F1", d!.S("no_faktur"));
        Assert.Equal(1000d, Convert.ToDouble(d["h_beli"]));
        Assert.Equal(900d, Convert.ToDouble(d["h_retur"]));
        Assert.Equal(2700d, Convert.ToDouble(d["total"]));
        var rw = await db.FirstAsync("SELECT * FROM ipsrs_riwayat_barang WHERE kode_brng='N1'");
        Assert.Equal("Retur Beli", rw!.S("posisi"));
        Assert.Equal(3d, Convert.ToDouble(rw["keluar"]));
        Assert.Equal(7d, Convert.ToDouble(rw["stok_akhir"]));
        Assert.Equal(4500d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='RIP'")));
        Assert.Equal(4500d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='KIP'")));
        Assert.Equal(2, (await svc.DaftarAsync(tgl, tgl, "")).Count);
        Assert.Equal("TRB20261204002", await svc.NomorBerikutnyaAsync(tgl));

        var dapur = new LogistikReturBeliService(settings, LogistikGudang.Dapur);
        Assert.Equal("TRB20261204001", await dapur.SimpanAsync(tgl, "S1", "P1", "kadaluarsa", [new("D1", 5, 400, "F9")], "P1"));
        Assert.Equal(15d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM dapurbarang WHERE kode_brng='D1'")));
        Assert.Equal(2000d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='RDP'")));
        Assert.Equal(2000d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='KDP'")));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM dapur_riwayat_barang WHERE posisi='Retur Beli'"));
    }
}
