using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class TokoReturBeliTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_TOKO_RETUR_BELI_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_toko_retur_beli_fixture.";
        }
    }

    [FixtureFact]
    public async Task ReturBeli_MengurangiStokMencatatRiwayatDanMenjurnal()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_toko_retur_beli_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_TOKO_RETUR_BELI_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO tokobarang(kode_brng,nama_brng,kode_sat,jenis,stok,dasar,h_beli,distributor,grosir,retail,status) VALUES('T1','Gula','PCS','J1',10,1000,1000,1100,1200,1300,'1'),('T2','Teh','PCS','J1',5,2000,2000,2100,2200,2300,'1'),('T3','Mati','PCS','J1',5,10,10,10,10,10,'0')");
        await db.ExecAsync("INSERT INTO tokosuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier Toko')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('RTB','Retur Beli Toko'),('KTB','Kontra Retur Beli Toko')");
        await db.ExecAsync("INSERT INTO set_akun(Retur_Beli_Toko,Kontra_Retur_Beli_Toko) VALUES('RTB','KTB')");
        var tgl = new DateTime(2026, 12, 9);
        var svc = new TokoReturBeliService(settings);

        Assert.Equal("TRB20261209001", await svc.NomorBerikutnyaAsync(tgl));
        Assert.Single(await svc.SuplierAsync());
        var barang = await svc.BarangAsync("");
        Assert.Equal(2, barang.Count);
        Assert.Equal(1000d, barang.Single(b => b.Kode == "T1").Harga);
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(tgl, "S1", "P1", " ", [new("T1", 1, 900, "F1")], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(tgl, "S1", "P1", "rusak", [new("T1", 0, 900, "F1")], "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(tgl, "S1", "P1", "rusak", [new("T1", 11, 900, "F1")], "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(tgl, "S1", "P1", "rusak", [new("T1", 2, 900, "F1"), new("TIDAKADA", 1, 10, "F1")], "P1"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM tokoreturbeli"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));

        var no = await svc.SimpanAsync(tgl, "S1", "P1", "barang rusak", [new("T1", 3, 900, "F1"), new("T2", 1, 1800, "F2")], "P1");
        Assert.Equal("TRB20261209001", no);
        var head = await db.FirstAsync("SELECT * FROM tokoreturbeli WHERE no_retur_beli=@p0", no);
        Assert.Equal(4500d, Convert.ToDouble(head!["total"]));
        Assert.Equal(7d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));
        Assert.Equal(4d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T2'")));
        var d = await db.FirstAsync("SELECT * FROM toko_detail_returbeli WHERE kode_brng='T1'");
        Assert.Equal("F1", d!.S("no_faktur"));
        Assert.Equal(1000d, Convert.ToDouble(d["h_beli"]));
        Assert.Equal(900d, Convert.ToDouble(d["h_retur"]));
        Assert.Equal(2700d, Convert.ToDouble(d["total"]));
        var rw = await db.FirstAsync("SELECT * FROM toko_riwayat_barang WHERE kode_brng='T1'");
        Assert.Equal("Retur Beli", rw!.S("posisi"));
        Assert.Equal(3d, Convert.ToDouble(rw["keluar"]));
        Assert.Equal(7d, Convert.ToDouble(rw["stok_akhir"]));
        Assert.Equal(4500d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='RTB'")));
        Assert.Equal(4500d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='KTB'")));
        Assert.Equal(2, (await svc.DaftarAsync(tgl, tgl, "")).Count);
        Assert.Equal("TRB20261209002", await svc.NomorBerikutnyaAsync(tgl));
    }
}
