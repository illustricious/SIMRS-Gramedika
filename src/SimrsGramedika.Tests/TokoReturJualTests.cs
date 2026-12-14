using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class TokoReturJualTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_TOKO_RETUR_JUAL_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_toko_retur_jual_fixture.";
        }
    }

    [Fact]
    public void Hitung_JumlahkanBarisBerjumlah() =>
        Assert.Equal(2500d, TokoReturJualService.Hitung([new("A", "N1", 2, 1000), new("B", "N1", 0, 999), new("C", "N1", 1, 500)]));

    [FixtureFact]
    public async Task ReturJual_MenambahStokMencatatRiwayatDanMenjurnal()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_toko_retur_jual_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_TOKO_RETUR_JUAL_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO tokobarang(kode_brng,nama_brng,kode_sat,jenis,stok,dasar,h_beli,distributor,grosir,retail,status) VALUES('T1','Gula','PCS','J1',10,600,600,700,800,1000,'1'),('T2','Teh','PCS','J1',0,500,500,600,650,900,'1')");
        await db.ExecAsync("INSERT INTO tokomember(no_member,nama) VALUES('M1','Member Satu'),('M2','Member Dua')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('4RJ','Retur Jual'),('4KR','Kontra Retur Jual')");
        await db.ExecAsync("INSERT INTO set_akun(Retur_Jual_Toko,Kontra_Retur_Jual_Toko) VALUES('4RJ','4KR')");
        await db.ExecAsync("INSERT INTO tokopenjualan(nota_jual,tgl_jual,nip,no_member,nm_member,keterangan,jns_jual,ongkir,ppn,kd_rek,total,nama_bayar) VALUES('TJ1','2026-12-01','P1','M1','Member Satu','','Retail',0,0,'','5000','')");
        await db.ExecAsync("INSERT INTO toko_detail_jual(nota_jual,kode_brng,kode_sat,h_jual,h_beli,jumlah,subtotal,dis,bsr_dis,tambahan,total) VALUES('TJ1','T1','PCS',1000,600,5,5000,0,0,0,5000)");
        var tgl = new DateTime(2026, 12, 5);
        var svc = new TokoReturJualService(settings);
        var h = new TokoReturJualHeader(tgl, "P1", "M1", "rusak");

        Assert.Equal("TRJ20261205001", await svc.NomorBerikutnyaAsync(tgl));
        Assert.Equal(2, (await svc.BarangAsync("")).Count);
        Assert.Equal(600d, (await svc.BarangAsync("gula")).Single().Harga);
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h with { Catatan = " " }, [new("T1", "TJ1", 1, 600)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [new("T1", "", 1, 600)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [new("T1", "TJ1", 0, 600)], "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h, [new("T1", "TJ-ADA-TIDAK", 1, 600)], "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h, [new("T2", "TJ1", 1, 500)], "P1"));      // barang tidak ada di nota
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h with { NoMember = "M2" }, [new("T1", "TJ1", 1, 600)], "P1")); // nota milik M1
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM tokoreturjual"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));

        var no = await svc.SimpanAsync(h, [new("T1", "TJ1", 2, 600)], "P1");
        Assert.Equal("TRJ20261205001", no);
        var head = await db.FirstAsync("SELECT * FROM tokoreturjual WHERE no_retur_jual=@p0", no);
        Assert.Equal("M1", head!.S("no_member"));
        Assert.Equal(1200d, Convert.ToDouble(head["total"]));
        Assert.Equal(12d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));
        var d = await db.FirstAsync("SELECT * FROM toko_detail_returjual WHERE no_retur_jual=@p0", no);
        Assert.Equal("TJ1", d!.S("nota_jual"));
        Assert.Equal(600d, Convert.ToDouble(d["h_jual"]));
        Assert.Equal(2d, Convert.ToDouble(d["jml_retur"]));
        Assert.Equal(1200d, Convert.ToDouble(d["total"]));
        var rw = await db.FirstAsync("SELECT * FROM toko_riwayat_barang WHERE kode_brng='T1'");
        Assert.Equal(10d, Convert.ToDouble(rw!["stok_awal"]));
        Assert.Equal(2d, Convert.ToDouble(rw["masuk"]));
        Assert.Equal(12d, Convert.ToDouble(rw["stok_akhir"]));
        Assert.Equal("Retur Jual", rw.S("posisi"));
        Assert.Equal(1200d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='4RJ'")));
        Assert.Equal(1200d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='4KR'")));
        Assert.Single(await svc.DaftarAsync(tgl, tgl, ""));
        Assert.Equal("TRJ20261205002", await svc.NomorBerikutnyaAsync(tgl));
    }
}
