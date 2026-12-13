using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class LogistikPengadaanTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PENGADAAN_LOGISTIK_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_pengadaan_logistik_fixture.";
        }
    }

    [Fact]
    public void Hitung_MengikutiPembulatanKhanza()
    {
        // 3 x 1000 with 10% = 300; 1 x 999 with 33% = 329.67 → 330. PPN 11% of (3999-630)=3369 → 370.59 → 371.
        var t = LogistikPengadaanService.Hitung([new("A", 3, 1000, 10, false), new("B", 1, 999, 33, false), new("C", 0, 5, 0, false)], 11, 500);
        Assert.Equal(3999d, t.Subtotal);
        Assert.Equal(630d, t.Potongan);
        Assert.Equal(3369d, t.Total);
        Assert.Equal(371d, t.Ppn);
        Assert.Equal(3369d + 371 + 500, t.Tagihan);
    }

    [FixtureFact]
    public async Task Pengadaan_NonMedisDanDapur_MenambahStokRiwayatHargaDanJurnal()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_pengadaan_logistik_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PENGADAAN_LOGISTIK_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO ipsrsbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('N1','Kertas','PCS','J1',10,1000,'1'),('N2','Tinta','PCS','J1',5,2000,'1')");
        await db.ExecAsync("INSERT INTO dapurbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('D1','Beras','PCS','Kering',20,500,'1')");
        await db.ExecAsync("INSERT INTO ipsrssuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier IP')");
        await db.ExecAsync("INSERT INTO dapursuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier DP')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('5IP','Pengadaan IP'),('5DP','Pengadaan DP'),('PPN','PPN Masukan'),('KAS','Kas')");
        await db.ExecAsync("INSERT INTO akun_bayar(nama_bayar,kd_rek,ppn) VALUES('Kas Tunai','KAS',0),('Tanpa Rek','',0)");
        await db.ExecAsync("INSERT INTO set_akun(Pengadaan_Ipsrs,Pengadaan_Dapur,PPN_Masukan) VALUES('5IP','5DP','PPN')");
        var tgl = new DateTime(2026, 12, 3);
        var svc = new LogistikPengadaanService(settings, LogistikGudang.NonMedis);
        var h = new LogistikBeliHeader("S1", "P1", tgl, "Kas Tunai", 11, 500);

        Assert.Equal("PI20261203001", await svc.NomorBerikutnyaAsync(tgl));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h with { Suplier = "" }, [new("N1", 1, 1000, 0, false)], "P1", true));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [new("N1", 0, 1000, 0, false)], "P1", true));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [new("N1", 1, 1000, 101, false)], "P1", true));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h with { NamaAkunBayar = "Tanpa Rek" }, [new("N1", 1, 1000, 0, false)], "P1", true));
        // unknown barang on the second line → nothing remains.
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h, [new("N1", 2, 1000, 0, false), new("TIDAKADA", 1, 10, 0, false)], "P1", true));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM ipsrspembelian"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));

        // N1: 10 x 1100 with 10% → total 9900, price update on (needs the right) → 990 + 11% = 1098.9. N2: 2 x 2000, no price update.
        var no = await svc.SimpanAsync(h, [new("N1", 10, 1100, 10, true), new("N2", 2, 2000, 0, false)], "P1", true);
        Assert.Equal("PI20261203001", no);
        var head = await db.FirstAsync("SELECT * FROM ipsrspembelian WHERE no_faktur=@p0", no);
        Assert.Equal(15000d, Convert.ToDouble(head!["subtotal"]));
        Assert.Equal(1100d, Convert.ToDouble(head["potongan"]));
        Assert.Equal(13900d, Convert.ToDouble(head["total"]));
        Assert.Equal(1529d, Convert.ToDouble(head["ppn"]));
        Assert.Equal(13900d + 1529 + 500, Convert.ToDouble(head["tagihan"]));
        Assert.Equal("KAS", head.S("kd_rek"));
        Assert.Equal(20d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));
        Assert.Equal(7d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N2'")));
        Assert.Equal(1098.9, Convert.ToDouble(await db.ScalarAsync("SELECT harga FROM ipsrsbarang WHERE kode_brng='N1'")), 3);
        Assert.Equal(2000d, Convert.ToDouble(await db.ScalarAsync("SELECT harga FROM ipsrsbarang WHERE kode_brng='N2'")));
        var d = await db.FirstAsync("SELECT * FROM ipsrsdetailbeli WHERE kode_brng='N1'");
        Assert.Equal(11000d, Convert.ToDouble(d!["subtotal"]));
        Assert.Equal(1100d, Convert.ToDouble(d["besardis"]));
        Assert.Equal(9900d, Convert.ToDouble(d["total"]));
        var rw = await db.FirstAsync("SELECT * FROM ipsrs_riwayat_barang WHERE kode_brng='N1'");
        Assert.Equal(10d, Convert.ToDouble(rw!["stok_awal"]));
        Assert.Equal(10d, Convert.ToDouble(rw["masuk"]));
        Assert.Equal(20d, Convert.ToDouble(rw["stok_akhir"]));
        Assert.Equal("Pengadaan", rw.S("posisi"));
        // journal: debit pengadaan = total+meterai, debit PPN, credit kas = tagihan.
        Assert.Equal(14400d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='5IP'")));
        Assert.Equal(1529d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='PPN'")));
        Assert.Equal(15929d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='KAS'")));
        Assert.Equal(2, (await svc.DaftarAsync(tgl, tgl, "")).Count);
        Assert.Equal("PI20261203002", await svc.NomorBerikutnyaAsync(tgl));

        // without the barang right the price stays.
        await svc.SimpanAsync(h with { PpnPersen = 0, Meterai = 0 }, [new("N2", 1, 3000, 0, true)], "P1", false);
        Assert.Equal(2000d, Convert.ToDouble(await db.ScalarAsync("SELECT harga FROM ipsrsbarang WHERE kode_brng='N2'")));

        var dapur = new LogistikPengadaanService(settings, LogistikGudang.Dapur);
        var nd = await dapur.SimpanAsync(h with { PpnPersen = 0, Meterai = 0 }, [new("D1", 4, 500, 0, false)], "P1", true);
        Assert.Equal("PD20261203001", nd);
        Assert.Equal(24d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM dapurbarang WHERE kode_brng='D1'")));
        Assert.Equal(2000d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='5DP'")));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM dapur_riwayat_barang WHERE posisi='Pengadaan'"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM ipsrspembelian WHERE no_faktur LIKE 'PD%'"));
    }
}
