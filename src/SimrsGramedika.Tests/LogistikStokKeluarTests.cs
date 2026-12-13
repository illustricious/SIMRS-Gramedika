using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class LogistikStokKeluarTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_STOK_KELUAR_LOGISTIK_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_stok_keluar_logistik_fixture.";
        }
    }

    [FixtureFact]
    public async Task StokKeluar_NonMedisDanDapur_MengurangiStokMencatatRiwayatDanJurnal()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_stok_keluar_logistik_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_STOK_KELUAR_LOGISTIK_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT IGNORE INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO ipsrsbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('N1','Kertas','PCS','J1',10,1000,'1'),('N2','Tinta','PCS','J1',5,2000,'1')");
        await db.ExecAsync("INSERT INTO dapurbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('D1','Beras','PCS','Kering',20,500,'1')");
        await db.ExecAsync("INSERT INTO set_akun(Stok_Keluar_Ipsrs,Kontra_Stok_Keluar_Ipsrs,Stok_Keluar_Dapur,Kontra_Stok_Keluar_Dapur) VALUES('5IP','1IP','5DP','1DP')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('5IP','Persediaan IP'),('1IP','Kas IP'),('5DP','Persediaan DP'),('1DP','Kas DP')");
        var tgl = new DateTime(2026, 12, 2);

        var ipsrs = new LogistikStokKeluarService(settings, LogistikGudang.NonMedis);
        Assert.Equal("SKNM261202001", await ipsrs.NomorBerikutnyaAsync(tgl));
        await Assert.ThrowsAsync<ArgumentException>(() => ipsrs.SimpanAsync(tgl, "P1", "", [new("N1", 1)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => ipsrs.SimpanAsync(tgl, "", "ket", [new("N1", 1)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => ipsrs.SimpanAsync(tgl, "P1", "ket", [new("N1", 0)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => ipsrs.SimpanAsync(tgl, "P1", "ket", [new("N1", 1), new("N1", 2)], "P1"));

        // second line exceeds stock: nothing may remain (header, riwayat, stock, journal).
        await Assert.ThrowsAsync<InvalidOperationException>(() => ipsrs.SimpanAsync(tgl, "P1", "ket", [new("N1", 4), new("N2", 6)], "P1"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM ipsrspengeluaran"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM ipsrs_riwayat_barang"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));

        var no = await ipsrs.SimpanAsync(tgl, "P1", "pakai ruangan", [new("N1", 4), new("N2", 1)], "P1");
        Assert.Equal("SKNM261202001", no);
        Assert.Equal("SKNM261202002", await ipsrs.NomorBerikutnyaAsync(tgl));
        Assert.Equal(6d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));
        Assert.Equal(4d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N2'")));
        var d = await db.FirstAsync("SELECT * FROM ipsrsdetailpengeluaran WHERE kode_brng='N1'");
        Assert.Equal(4000d, Convert.ToDouble(d!["total"]));
        Assert.Equal("PCS", d.S("kode_sat"));
        var rw = await db.FirstAsync("SELECT * FROM ipsrs_riwayat_barang WHERE kode_brng='N1'");
        Assert.Equal(10d, Convert.ToDouble(rw!["stok_awal"]));
        Assert.Equal(4d, Convert.ToDouble(rw["keluar"]));
        Assert.Equal(6d, Convert.ToDouble(rw["stok_akhir"]));
        Assert.Equal("Stok Keluar", rw.S("posisi"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM jurnal WHERE no_bukti=@p0", no));
        Assert.Equal(6000d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='5IP'")));
        Assert.Equal(6000d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='1IP'")));
        Assert.Equal(2, (await ipsrs.DaftarAsync(tgl, tgl, "")).Count);

        var dapur = new LogistikStokKeluarService(settings, LogistikGudang.Dapur);
        var nd = await dapur.SimpanAsync(tgl, "P1", "masak", [new("D1", 5)], "P1");
        Assert.Equal("SKD261202001", nd);
        Assert.Equal(15d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM dapurbarang WHERE kode_brng='D1'")));
        Assert.Equal(2500d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='5DP'")));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM dapur_riwayat_barang WHERE posisi='Stok Keluar'"));

        // account not set → refused whole.
        await db.ExecAsync("UPDATE set_akun SET Stok_Keluar_Dapur=''");
        await Assert.ThrowsAsync<InvalidOperationException>(() => dapur.SimpanAsync(tgl, "P1", "masak", [new("D1", 1)], "P1"));
        Assert.Equal(15d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM dapurbarang WHERE kode_brng='D1'")));
    }
    [FixtureFact]
    public async Task IsiDariPermintaan_HanyaYangDisetujuiDanStokKurangDikosongkan()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_stok_keluar_logistik_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_STOK_KELUAR_LOGISTIK_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT IGNORE INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT IGNORE INTO ipsrsbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('NQ','Map','PCS','J1',3,1000,'1'),('NR','Lem','PCS','J1',10,500,'1')");
        await db.ExecAsync("INSERT IGNORE INTO pegawai(nik,nama) VALUES('P1','Pegawai Uji')");
        await db.ExecAsync("INSERT IGNORE INTO permintaan_non_medis(no_permintaan,ruang,nip,tanggal,status) VALUES('PNQ1','IGD','P1','2026-12-09','Disetujui'),('PNQ2','ICU','P1','2026-12-09','Baru')");
        await db.ExecAsync("INSERT IGNORE INTO detail_permintaan_non_medis(no_permintaan,kode_brng,kode_sat,jumlah,keterangan) VALUES('PNQ1','NQ','PCS',5,''),('PNQ1','NR','PCS',4,''),('PNQ2','NR','PCS',1,'')");
        var svc = new LogistikStokKeluarService(settings, LogistikGudang.NonMedis);

        var buka = Assert.Single(await svc.PermintaanDisetujuiAsync());
        Assert.Equal("PNQ1", buka.No);
        var isi = await svc.BacaPermintaanAsync("PNQ1");
        Assert.Equal("PNQ1, Ruangan IGD, oleh Pegawai Uji", isi.Keterangan);
        Assert.Equal(1, isi.Kurang);
        Assert.Equal(2, isi.Baris.Count);
        Assert.Equal(0d, isi.Baris.Single(b => b.Item.Kode == "NQ").Jumlah);
        Assert.Equal(4d, isi.Baris.Single(b => b.Item.Kode == "NR").Jumlah);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.BacaPermintaanAsync("TIDAKADA"));
        // dapur reads its own tables: nothing approved there.
        Assert.Empty(await new LogistikStokKeluarService(settings, LogistikGudang.Dapur).PermintaanDisetujuiAsync());
    }
}
