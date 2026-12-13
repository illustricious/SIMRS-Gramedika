using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class LogistikOpnameTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_OPNAME_LOGISTIK_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_opname_logistik_fixture.";
        }
    }

    [FixtureFact]
    public async Task Opname_NonMedisDanDapur_MenggantiStokDanMencatatRiwayat()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_opname_logistik_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_OPNAME_LOGISTIK_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO ipsrsbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('N1','Kertas','PCS','J1',10,1000,'1'),('N2','Tinta','PCS','J1',5,2000,'1'),('N3','Mati','PCS','J1',5,2000,'0')");
        await db.ExecAsync("INSERT INTO dapurbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('D1','Beras','PCS','Kering',20,500,'1')");

        var tgl = new DateTime(2026, 12, 1);
        var ipsrs = new LogistikOpnameService(settings, LogistikGudang.NonMedis);
        Assert.Equal(["N1", "N2"], (await ipsrs.BarangAsync(tgl, "", belumOpname: true)).Select(b => b.Kode).ToArray());

        await Assert.ThrowsAsync<ArgumentException>(() => ipsrs.SimpanAsync(tgl, "", [("N1", 8)], "P"));
        await Assert.ThrowsAsync<ArgumentException>(() => ipsrs.SimpanAsync(tgl, "ket", [], "P"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ipsrs.SimpanAsync(tgl, "ket", [("N1", -1)], "P"));

        // N1 kurang 2, N2 lebih 3; the second line is unknown, so nothing may be saved.
        await Assert.ThrowsAsync<InvalidOperationException>(() => ipsrs.SimpanAsync(tgl, "ket", [("N1", 8), ("TIDAKADA", 1)], "P"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM ipsrsopname"));
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));

        await ipsrs.SimpanAsync(tgl, "opname akhir tahun", [("N1", 8), ("N2", 8)], "P1");
        var n1 = await db.FirstAsync("SELECT * FROM ipsrsopname WHERE kode_brng='N1'");
        Assert.Equal(10, Convert.ToInt32(n1!["stok"]));
        Assert.Equal(8, Convert.ToInt32(n1["real"]));
        Assert.Equal(2, Convert.ToInt32(n1["selisih"]));
        Assert.Equal(2000d, Convert.ToDouble(n1["nomihilang"]));
        Assert.Equal(0, Convert.ToInt32(n1["lebih"]));
        var n2 = await db.FirstAsync("SELECT * FROM ipsrsopname WHERE kode_brng='N2'");
        Assert.Equal(3, Convert.ToInt32(n2!["lebih"]));
        Assert.Equal(6000d, Convert.ToDouble(n2["nomilebih"]));
        Assert.Equal(8d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));
        var rw = await db.FirstAsync("SELECT * FROM ipsrs_riwayat_barang WHERE kode_brng='N1'");
        Assert.Equal(10d, Convert.ToDouble(rw!["stok_awal"]));
        Assert.Equal(8d, Convert.ToDouble(rw["masuk"]));
        Assert.Equal(8d, Convert.ToDouble(rw["stok_akhir"]));
        Assert.Equal("Opname", rw.S("posisi"));
        Assert.Equal("P1", rw.S("petugas"));

        // same date again is refused; the list flips to "sudah".
        await Assert.ThrowsAsync<InvalidOperationException>(() => ipsrs.SimpanAsync(tgl, "ket", [("N1", 1)], "P"));
        Assert.Empty(await ipsrs.BarangAsync(tgl, "", belumOpname: true));
        Assert.Equal(2, (await ipsrs.BarangAsync(tgl, "", belumOpname: false)).Count);
        Assert.Equal(2, (await ipsrs.DaftarAsync(tgl, tgl, "")).Count);

        var dapur = new LogistikOpnameService(settings, LogistikGudang.Dapur);
        await dapur.SimpanAsync(tgl, "dapur", [("D1", 20)], "P1");
        Assert.Equal(0, Convert.ToInt32(await db.ScalarAsync("SELECT selisih FROM dapuropname WHERE kode_brng='D1'")));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM dapur_riwayat_barang WHERE kode_brng='D1' AND posisi='Opname'"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM ipsrsopname WHERE kode_brng='D1'"));
    }
}
