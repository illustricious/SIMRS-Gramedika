using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class TokoReturPiutangTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_TOKO_RETUR_PIUTANG_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_toko_retur_piutang_fixture.";
        }
    }

    [Fact]
    public void Hitung_JumlahkanBarisBerjumlah() =>
        Assert.Equal(2500d, TokoReturPiutangService.Hitung([new("A", "N1", 2, 1000), new("B", "N1", 0, 999), new("C", "N1", 1, 500)]));

    [FixtureFact]
    public async Task ReturPiutang_MenambahStokMencatatRiwayatDanMenjurnal()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_toko_retur_piutang_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_TOKO_RETUR_PIUTANG_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO tokobarang(kode_brng,nama_brng,kode_sat,jenis,stok,dasar,h_beli,distributor,grosir,retail,status) VALUES('T1','Gula','PCS','J1',10,600,600,700,800,1000,'1'),('T2','Teh','PCS','J1',0,500,500,600,650,900,'1')");
        await db.ExecAsync("INSERT INTO tokomember(no_member,nama) VALUES('M1','Member Satu'),('M2','Member Dua')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('4RP','Retur Piutang'),('4KP','Kontra Retur Piutang')");
        await db.ExecAsync("INSERT INTO set_akun(Retur_Piutang_Toko,Kontra_Retur_Piutang_Toko) VALUES('4RP','4KP')");
        await db.ExecAsync("INSERT INTO tokopiutang(nota_piutang,tgl_piutang,nip,no_member,nm_member,catatan,jns_jual,ongkir,uangmuka,sisapiutang,tgltempo) VALUES('TP1','2026-12-01','P1','M1','Member Satu','','Retail',0,0,5000,'2027-01-01')");
        await db.ExecAsync("INSERT INTO toko_detail_piutang(nota_piutang,kode_brng,kode_sat,h_jual,h_beli,jumlah,subtotal,dis,bsr_dis,total) VALUES('TP1','T1','PCS',1000,600,5,5000,0,0,5000)");
        var tgl = new DateTime(2026, 12, 5);
        var svc = new TokoReturPiutangService(settings);
        var h = new TokoReturPiutangHeader(tgl, "P1", "M1", "rusak");

        Assert.Equal("TRP20261205001", await svc.NomorBerikutnyaAsync(tgl));
        Assert.Equal(2, (await svc.BarangAsync("")).Count);
        Assert.Equal(600d, (await svc.BarangAsync("gula")).Single().Harga);
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h with { Catatan = " " }, [new("T1", "TP1", 1, 600)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [new("T1", "", 1, 600)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [new("T1", "TP1", 0, 600)], "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h, [new("T1", "TP-ADA-TIDAK", 1, 600)], "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h, [new("T2", "TP1", 1, 500)], "P1"));      // barang tidak ada di nota
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h with { NoMember = "M2" }, [new("T1", "TP1", 1, 600)], "P1")); // nota milik M1
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM tokoreturpiutang"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));

        var no = await svc.SimpanAsync(h, [new("T1", "TP1", 2, 600)], "P1");
        Assert.Equal("TRP20261205001", no);
        var head = await db.FirstAsync("SELECT * FROM tokoreturpiutang WHERE no_retur_piutang=@p0", no);
        Assert.Equal("M1", head!.S("no_member"));
        Assert.Equal(1200d, Convert.ToDouble(head["total"]));
        Assert.Equal(12d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));
        var d = await db.FirstAsync("SELECT * FROM toko_detail_returpiutang WHERE no_retur_piutang=@p0", no);
        Assert.Equal("TP1", d!.S("nota_piutang"));
        Assert.Equal(600d, Convert.ToDouble(d["h_piutang"]));
        Assert.Equal(2d, Convert.ToDouble(d["jml_retur"]));
        Assert.Equal(1200d, Convert.ToDouble(d["total"]));
        var rw = await db.FirstAsync("SELECT * FROM toko_riwayat_barang WHERE kode_brng='T1'");
        Assert.Equal(10d, Convert.ToDouble(rw!["stok_awal"]));
        Assert.Equal(2d, Convert.ToDouble(rw["masuk"]));
        Assert.Equal(12d, Convert.ToDouble(rw["stok_akhir"]));
        Assert.Equal("Retur Piutang", rw.S("posisi"));
        Assert.Equal(1200d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='4RP'")));
        Assert.Equal(1200d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='4KP'")));
        Assert.Single(await svc.DaftarAsync(tgl, tgl, ""));
        Assert.Equal("TRP20261205002", await svc.NomorBerikutnyaAsync(tgl));
    }
}
