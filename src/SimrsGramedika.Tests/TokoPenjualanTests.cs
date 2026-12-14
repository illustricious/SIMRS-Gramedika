using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class TokoPenjualanTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_TOKO_PENJUALAN_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_toko_penjualan_fixture.";
        }
    }

    [Fact]
    public void Hitung_MengikutiKhanza()
    {
        // 3 x 1000 dis 10% + tambahan 50 = 2750; 1 x 999 = 999. total 3749, PPN 10% = 374.9, ongkir 100.
        var t = TokoPenjualanService.Hitung([new("A", 3, 1000, 10, 50), new("B", 1, 999, 0, 0), new("C", 0, 5, 0, 0)],
            new Dictionary<string, double> { ["A"] = 600, ["B"] = 500 }, 10, 100);
        Assert.Equal(3999d, t.Subtotal);
        Assert.Equal(3749d, t.Total, 6);
        Assert.Equal(374.9, t.Ppn, 6);
        Assert.Equal(3749d + 374.9 + 100, t.Tagihan, 6);
        Assert.Equal(3 * 600 + 500d, t.Hpp);
    }

    [FixtureFact]
    public async Task Penjualan_MengurangiStokMencatatRiwayatDanMenjurnal()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_toko_penjualan_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_TOKO_PENJUALAN_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO tokojenisbarang(kd_jenis,nm_jenis) VALUES('J1','Sembako')");
        await db.ExecAsync("INSERT INTO tokobarang(kode_brng,nama_brng,kode_sat,jenis,stok,dasar,h_beli,distributor,grosir,retail,status) VALUES('T1','Gula','PCS','J1',10,600,600,700,800,1000,'1'),('T2','Teh','PCS','J1',2,500,500,600,650,900,'1'),('T3','Habis','PCS','J1',0,100,100,100,100,100,'1')");
        await db.ExecAsync("INSERT INTO tokomember(no_member,nama) VALUES('M1','Member Uji')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('4JL','Penjualan Toko'),('5HP','HPP Toko'),('1PS','Persediaan Toko'),('KAS','Kas')");
        await db.ExecAsync("INSERT INTO akun_bayar(nama_bayar,kd_rek,ppn) VALUES('Kas Tunai','KAS',10),('Tanpa Rek','',0)");
        await db.ExecAsync("INSERT INTO set_akun(Penjualan_Toko,HPP_Barang_Toko,Persediaan_Barang_Toko) VALUES('4JL','5HP','1PS')");
        var tgl = new DateTime(2026, 12, 4);
        var svc = new TokoPenjualanService(settings);
        var h = new TokoJualHeader(tgl, "P1", "M1", "uji", "Retail", 100, 10, "Kas Tunai");

        // tampil: hanya barang aktif ber-stok, harga mengikuti jenis jual.
        var retail = await svc.BarangAsync("", "Retail");
        Assert.Equal(2, retail.Count);
        Assert.Equal(1000d, retail.Single(b => b.Kode == "T1").Harga);
        Assert.Equal(700d, (await svc.BarangAsync("gula", "Distributor")).Single().Harga);
        await Assert.ThrowsAsync<ArgumentException>(() => svc.BarangAsync("", "Eceran"));
        var (members, akun) = await svc.ReferensiAsync();
        Assert.Single(members);
        Assert.Equal(10d, akun.Single(a => a.Nama == "Kas Tunai").Ppn);

        Assert.Equal("TJ2026120400001", await svc.NomorBerikutnyaAsync(tgl));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h with { NoMember = "" }, [new("T1", 1, 1000, 0, 0)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h with { JenisJual = "X" }, [new("T1", 1, 1000, 0, 0)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [new("T1", 0, 1000, 0, 0)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [new("T1", 1, 1000, 101, 0)], "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h with { NamaAkunBayar = "Tanpa Rek" }, [new("T1", 1, 1000, 0, 0)], "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h with { NoMember = "ZZ" }, [new("T1", 1, 1000, 0, 0)], "P1"));
        // stok kurang pada baris kedua → tidak ada yang tersimpan.
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h, [new("T1", 2, 1000, 0, 0), new("T2", 3, 900, 0, 0)], "P1"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM tokopenjualan"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));

        // T1: 3 x 1000 dis 10% + 50 = 2750. T2: 2 x 900 = 1800. total 4550, ppn 455, ongkir 100 → tagihan 5105. HPP = 3*600 + 2*500 = 2800.
        var no = await svc.SimpanAsync(h, [new("T1", 3, 1000, 10, 50), new("T2", 2, 900, 0, 0)], "P1");
        Assert.Equal("TJ2026120400001", no);
        var head = await db.FirstAsync("SELECT * FROM tokopenjualan WHERE nota_jual=@p0", no);
        Assert.Equal("Member Uji", head!.S("nm_member"));
        Assert.Equal("KAS", head.S("kd_rek"));
        Assert.Equal(455d, Convert.ToDouble(head["ppn"]), 6);
        Assert.Equal(100d, Convert.ToDouble(head["ongkir"]));
        Assert.Equal(5105d, Convert.ToDouble(head["total"]), 6);
        Assert.Equal(7d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));
        Assert.Equal(0d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T2'")));
        var d = await db.FirstAsync("SELECT * FROM toko_detail_jual WHERE kode_brng='T1'");
        Assert.Equal(3000d, Convert.ToDouble(d!["subtotal"]));
        Assert.Equal(300d, Convert.ToDouble(d["bsr_dis"]));
        Assert.Equal(50d, Convert.ToDouble(d["tambahan"]));
        Assert.Equal(2750d, Convert.ToDouble(d["total"]));
        Assert.Equal(600d, Convert.ToDouble(d["h_beli"]));
        var rw = await db.FirstAsync("SELECT * FROM toko_riwayat_barang WHERE kode_brng='T1'");
        Assert.Equal(10d, Convert.ToDouble(rw!["stok_awal"]));
        Assert.Equal(3d, Convert.ToDouble(rw["keluar"]));
        Assert.Equal(7d, Convert.ToDouble(rw["stok_akhir"]));
        Assert.Equal("Penjualan", rw.S("posisi"));
        // jurnal: debit kas = kredit penjualan = tagihan; debit HPP = kredit persediaan = HPP.
        Assert.Equal(5105d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='KAS'")), 6);
        Assert.Equal(5105d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='4JL'")), 6);
        Assert.Equal(2800d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='5HP'")));
        Assert.Equal(2800d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='1PS'")));
        Assert.Equal(2, (await svc.DaftarAsync(tgl, tgl, "")).Count);
        Assert.Equal("TJ2026120400002", await svc.NomorBerikutnyaAsync(tgl));
    }
}
