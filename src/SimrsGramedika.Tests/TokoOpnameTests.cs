using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class TokoOpnameTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_TOKO_OPNAME_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_toko_opname_fixture.";
        }
    }

    [FixtureFact]
    public async Task Opname_MenggantiStokDanMencatatRiwayat()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_toko_opname_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_TOKO_OPNAME_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO tokobarang(kode_brng,nama_brng,kode_sat,jenis,stok,dasar,h_beli,distributor,grosir,retail,status) VALUES('T1','Gula','PCS','J1',10,1000,1000,1100,1200,1300,'1'),('T2','Teh','PCS','J1',5,2000,2000,2100,2200,2300,'1'),('T3','Mati','PCS','J1',5,10,10,10,10,10,'0')");
        var tgl = new DateTime(2026, 12, 9);
        var svc = new TokoOpnameService(settings);

        Assert.Equal(["T1", "T2"], (await svc.BarangAsync(tgl, "", belumOpname: true)).Select(b => b.Kode).ToArray());
        Assert.Equal(1000d, (await svc.BarangAsync(tgl, "gula", belumOpname: true)).Single().Harga);
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(tgl, "", [("T1", 8)], "P"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(tgl, "ket", [], "P"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(tgl, "ket", [("T1", -1)], "P"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(tgl, "ket", [("T1", 8), ("TIDAKADA", 1)], "P"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM tokoopname"));
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));

        // T1 kurang 2 (nilai hilang 2 x 1000), T2 lebih 3 (tidak ada nilai hilang).
        await svc.SimpanAsync(tgl, "opname akhir tahun", [("T1", 8), ("T2", 8)], "P1");
        var n1 = await db.FirstAsync("SELECT * FROM tokoopname WHERE kode_brng='T1'");
        Assert.Equal(1000d, Convert.ToDouble(n1!["dasar"]));
        Assert.Equal(10, Convert.ToInt32(n1["stok"]));
        Assert.Equal(8, Convert.ToInt32(n1["real"]));
        Assert.Equal(2, Convert.ToInt32(n1["selisih"]));
        Assert.Equal(2000d, Convert.ToDouble(n1["nomihilang"]));
        var n2 = await db.FirstAsync("SELECT * FROM tokoopname WHERE kode_brng='T2'");
        Assert.Equal(0, Convert.ToInt32(n2!["selisih"]));
        Assert.Equal(0d, Convert.ToDouble(n2["nomihilang"]));
        Assert.Equal(8d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));
        Assert.Equal(8d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T2'")));
        var rw = await db.FirstAsync("SELECT * FROM toko_riwayat_barang WHERE kode_brng='T1'");
        Assert.Equal(10d, Convert.ToDouble(rw!["stok_awal"]));
        Assert.Equal(8d, Convert.ToDouble(rw["masuk"]));
        Assert.Equal(8d, Convert.ToDouble(rw["stok_akhir"]));
        Assert.Equal("Opname", rw.S("posisi"));
        Assert.Equal("P1", rw.S("petugas"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(tgl, "ket", [("T1", 1)], "P"));
        Assert.Empty(await svc.BarangAsync(tgl, "", belumOpname: true));
        Assert.Equal(2, (await svc.BarangAsync(tgl, "", belumOpname: false)).Count);
        Assert.Equal(2, (await svc.DaftarAsync(tgl, tgl, "")).Count);
    }
}
