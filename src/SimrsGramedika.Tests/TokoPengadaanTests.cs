using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class TokoPengadaanTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_TOKO_PENGADAAN_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_toko_pengadaan_fixture.";
        }
    }

    [Fact]
    public void Hitung_MengikutiPembulatanKhanza()
    {
        var t = TokoPengadaanService.Hitung([new("A", 3, 1000, 10, false, 0, 0, 0, 0), new("B", 1, 999, 33, false, 0, 0, 0, 0), new("C", 0, 5, 0, false, 0, 0, 0, 0)], 11, 500);
        Assert.Equal(3999d, t.Subtotal);
        Assert.Equal(630d, t.Potongan);
        Assert.Equal(3369d, t.Total);
        Assert.Equal(371d, t.Ppn);
        Assert.Equal(3369d + 371 + 500, t.Tagihan);
    }

    [FixtureFact]
    public async Task Pengadaan_MenambahStokRiwayatHargaDanJurnal()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_toko_pengadaan_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_TOKO_PENGADAAN_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO tokobarang(kode_brng,nama_brng,kode_sat,jenis,stok,dasar,h_beli,distributor,grosir,retail,status) VALUES('T1','Gula','PCS','J1',10,600,600,700,800,1000,'1'),('T2','Teh','PCS','J1',5,500,500,600,650,900,'1')");
        await db.ExecAsync("INSERT INTO tokosuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier Toko')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('5PT','Pengadaan Toko'),('PPN','PPN Masukan'),('KAS','Kas')");
        await db.ExecAsync("INSERT INTO akun_bayar(nama_bayar,kd_rek,ppn) VALUES('Kas Tunai','KAS',0),('Tanpa Rek','',0)");
        await db.ExecAsync("INSERT INTO set_akun(Pengadaan_Toko,PPN_Masukan) VALUES('5PT','PPN')");
        var tgl = new DateTime(2026, 12, 8);
        var svc = new TokoPengadaanService(settings);
        var h = new TokoBeliHeader("S1", "P1", tgl, "Kas Tunai", 11, 500);
        TokoBeliBaris B(string k, double j, double hg, double d, bool u = false) => new(k, j, hg, d, u, 650, 750, 850, 1050);

        Assert.Equal("PT20261208001", await svc.NomorBerikutnyaAsync(tgl));
        Assert.Equal(2, (await svc.BarangAsync("")).Count);
        Assert.Equal(800d, (await svc.BarangAsync("gula")).Single().Grosir);
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h with { Suplier = "" }, [B("T1", 1, 1000, 0)], "P1", true));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [B("T1", 0, 1000, 0)], "P1", true));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [B("T1", 1, 1000, 101)], "P1", true));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h with { NamaAkunBayar = "Tanpa Rek" }, [B("T1", 1, 1000, 0)], "P1", true));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h with { Suplier = "ZZ" }, [B("T1", 1, 1000, 0)], "P1", true));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h, [B("T1", 2, 1000, 0), B("TIDAKADA", 1, 10, 0)], "P1", true));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM tokopembelian"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));

        // T1: 10 x 1100 dis 10% → total 9900, ubah harga. T2: 2 x 2000, tanpa ubah harga. total 13900, ppn 1529, meterai 500.
        var no = await svc.SimpanAsync(h, [B("T1", 10, 1100, 10, true), B("T2", 2, 2000, 0)], "P1", true);
        Assert.Equal("PT20261208001", no);
        var head = await db.FirstAsync("SELECT * FROM tokopembelian WHERE no_faktur=@p0", no);
        Assert.Equal(15000d, Convert.ToDouble(head!["subtotal"]));
        Assert.Equal(1100d, Convert.ToDouble(head["potongan"]));
        Assert.Equal(13900d, Convert.ToDouble(head["total"]));
        Assert.Equal(1529d, Convert.ToDouble(head["ppn"]));
        Assert.Equal(13900d + 1529 + 500, Convert.ToDouble(head["tagihan"]));
        Assert.Equal("KAS", head.S("kd_rek"));
        Assert.Equal(20d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));
        Assert.Equal(7d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T2'")));
        var t1 = await db.FirstAsync("SELECT * FROM tokobarang WHERE kode_brng='T1'");
        Assert.Equal(650d, Convert.ToDouble(t1!["dasar"]));
        Assert.Equal(1100d + 0.11 * 1100, Convert.ToDouble(t1["h_beli"]), 3);
        Assert.Equal(750d, Convert.ToDouble(t1["distributor"]));
        Assert.Equal(850d, Convert.ToDouble(t1["grosir"]));
        Assert.Equal(1050d, Convert.ToDouble(t1["retail"]));
        var t2 = await db.FirstAsync("SELECT * FROM tokobarang WHERE kode_brng='T2'");
        Assert.Equal(500d, Convert.ToDouble(t2!["dasar"]));
        Assert.Equal(900d, Convert.ToDouble(t2["retail"]));
        var d = await db.FirstAsync("SELECT * FROM toko_detail_beli WHERE kode_brng='T1'");
        Assert.Equal(11000d, Convert.ToDouble(d!["subtotal"]));
        Assert.Equal(1100d, Convert.ToDouble(d["besardis"]));
        Assert.Equal(9900d, Convert.ToDouble(d["total"]));
        var rw = await db.FirstAsync("SELECT * FROM toko_riwayat_barang WHERE kode_brng='T1'");
        Assert.Equal(10d, Convert.ToDouble(rw!["stok_awal"]));
        Assert.Equal(10d, Convert.ToDouble(rw["masuk"]));
        Assert.Equal(20d, Convert.ToDouble(rw["stok_akhir"]));
        Assert.Equal("Pengadaan", rw.S("posisi"));
        Assert.Equal(14400d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='5PT'")));
        Assert.Equal(1529d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='PPN'")));
        Assert.Equal(15929d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='KAS'")));
        Assert.Equal(2, (await svc.DaftarAsync(tgl, tgl, "")).Count);
        Assert.Equal("PT20261208002", await svc.NomorBerikutnyaAsync(tgl));

        // tanpa hak toko_barang harga tetap.
        await svc.SimpanAsync(h with { PpnPersen = 0, Meterai = 0 }, [B("T2", 1, 3000, 0, true)], "P1", false);
        Assert.Equal(500d, Convert.ToDouble(await db.ScalarAsync("SELECT dasar FROM tokobarang WHERE kode_brng='T2'")));
    }
}
