using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class LogistikPenerimaanTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PENERIMAAN_LOGISTIK_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_penerimaan_logistik_fixture.";
        }
    }

    [FixtureFact]
    public async Task Penerimaan_NonMedisDanDapur_StokRiwayatHutangDanSurat()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_penerimaan_logistik_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PENERIMAAN_LOGISTIK_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO ipsrsbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('N1','Kertas','PCS','J1',10,1000,'1'),('N2','Tinta','PCS','J1',5,2000,'1')");
        await db.ExecAsync("INSERT INTO dapurbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('D1','Beras','PCS','Kering',20,500,'1')");
        await db.ExecAsync("INSERT INTO ipsrssuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier IP')");
        await db.ExecAsync("INSERT INTO dapursuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier DP')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('1IP','Persediaan IP'),('1DP','Persediaan DP'),('PPN','PPN Masukan'),('HUT','Hutang IP'),('HUD','Hutang DP')");
        await db.ExecAsync("INSERT INTO set_akun(Penerimaan_NonMedis,Kontra_Penerimaan_NonMedis,PPN_Masukan) VALUES('1IP','HUT','PPN')");
        await db.ExecAsync("INSERT INTO set_akun2(Penerimaan_Dapur,Kontra_Penerimaan_Dapur) VALUES('1DP','HUD')");
        await db.ExecAsync("INSERT INTO surat_pemesanan_non_medis(no_pemesanan,kode_suplier,nip,tanggal,subtotal,potongan,total,ppn,meterai,tagihan,status) VALUES('SP1','S1','P1','2026-12-02',4000,0,4000,440,0,4440,'Proses Pesan'),('SP2','S1','P1','2026-12-02',100,0,100,0,0,100,'Sudah Datang')");
        await db.ExecAsync("INSERT INTO detail_surat_pemesanan_non_medis(no_pemesanan,kode_brng,kode_sat,jumlah,h_pesan,subtotal,dis,besardis,total) VALUES('SP1','N2','PCS',2,2000,4000,0,0,4000)");
        var tgl = new DateTime(2026, 12, 3);
        var svc = new LogistikPenerimaanService(settings, LogistikGudang.NonMedis);
        var h = new LogistikTerimaHeader("SP1", "S1", "P1", tgl, tgl, tgl.AddDays(30), 11, 500);

        Assert.Equal("PNM20261203001", await svc.NomorBerikutnyaAsync(tgl));
        var terbuka = await svc.SuratTerbukaAsync();
        Assert.Single(terbuka);
        Assert.Equal("SP1", terbuka[0].No);
        var surat = await svc.BacaSuratAsync("SP1");
        Assert.Equal("S1", surat.Suplier);
        Assert.Equal(11d, surat.PpnPersen);
        var sb = Assert.Single(surat.Baris);
        Assert.Equal((2d, 2000d, 0d), (sb.Jumlah, sb.Harga, sb.DiskonPersen));

        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h with { NoOrder = " " }, [new("N1", 1, 1000, 0, false)], "P1", true));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [new("N1", 0, 1000, 0, false)], "P1", true));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [new("N1", 1, 10, 0, false), new("N1", 1, 10, 0, false)], "P1", true));
        // unknown barang on the second line → nothing remains.
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h, [new("N1", 2, 1000, 0, false), new("TIDAKADA", 1, 10, 0, false)], "P1", true));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM ipsrspemesanan"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));

        // N1: 10 x 1100 with 10% → 9900 (price update → 990 + 11% = 1098.9). N2: 2 x 2000.
        var no = await svc.SimpanAsync(h, [new("N1", 10, 1100, 10, true), new("N2", 2, 2000, 0, false)], "P1", true);
        Assert.Equal("PNM20261203001", no);
        var head = await db.FirstAsync("SELECT * FROM ipsrspemesanan WHERE no_faktur=@p0", no);
        Assert.Equal("SP1", head!.S("no_order"));
        Assert.Equal(15000d, Convert.ToDouble(head["total1"]));
        Assert.Equal(1100d, Convert.ToDouble(head["potongan"]));
        Assert.Equal(13900d, Convert.ToDouble(head["total2"]));
        Assert.Equal(1529d, Convert.ToDouble(head["ppn"]));
        Assert.Equal(13900d + 1529 + 500, Convert.ToDouble(head["tagihan"]));
        Assert.Equal("Belum Dibayar", head.S("status"));
        Assert.Equal(20d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));
        Assert.Equal(7d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N2'")));
        Assert.Equal(1098.9, Convert.ToDouble(await db.ScalarAsync("SELECT harga FROM ipsrsbarang WHERE kode_brng='N1'")), 3);
        Assert.Equal(2000d, Convert.ToDouble(await db.ScalarAsync("SELECT harga FROM ipsrsbarang WHERE kode_brng='N2'")));
        var rw = await db.FirstAsync("SELECT * FROM ipsrs_riwayat_barang WHERE kode_brng='N1'");
        Assert.Equal("Penerimaan", rw!.S("posisi"));
        Assert.Equal(20d, Convert.ToDouble(rw["stok_akhir"]));
        // journal: debit persediaan = total+meterai, debit PPN, credit hutang = tagihan.
        Assert.Equal(14400d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='1IP'")));
        Assert.Equal(1529d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='PPN'")));
        Assert.Equal(15929d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='HUT'")));
        Assert.Equal(2, (await svc.DaftarAsync(tgl, tgl, "")).Count);
        Assert.Equal("PNM20261203002", await svc.NomorBerikutnyaAsync(tgl));

        // without the barang right the price stays.
        await svc.SimpanAsync(h with { PpnPersen = 0, Meterai = 0 }, [new("N2", 1, 3000, 0, true)], "P1", false);
        Assert.Equal(2000d, Convert.ToDouble(await db.ScalarAsync("SELECT harga FROM ipsrsbarang WHERE kode_brng='N2'")));

        var dapur = new LogistikPenerimaanService(settings, LogistikGudang.Dapur);
        var nd = await dapur.SimpanAsync(h with { NoOrder = "X1", PpnPersen = 0, Meterai = 0 }, [new("D1", 4, 500, 0, false)], "P1", true);
        Assert.Equal("PD20261203001", nd);
        Assert.Equal(24d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM dapurbarang WHERE kode_brng='D1'")));
        Assert.Equal(2000d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='1DP'")));
        Assert.Equal(2000d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='HUD'")));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM dapur_riwayat_barang WHERE posisi='Penerimaan'"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM ipsrspemesanan WHERE no_faktur LIKE 'PD%'"));
    }
}
