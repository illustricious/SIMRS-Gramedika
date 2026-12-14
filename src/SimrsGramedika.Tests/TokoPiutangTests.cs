using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class TokoPiutangTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_TOKO_PIUTANG_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_toko_piutang_fixture.";
        }
    }

    [Fact]
    public void Hitung_MengikutiKhanza()
    {
        // 3 x 1000 dis 10% = 2700; 1 x 999 = 999 → total 3699, ongkir 100 → tagihan 3799, uang muka 799 → sisa 3000.
        var t = TokoPiutangService.Hitung([new("A", 3, 1000, 10), new("B", 1, 999, 0), new("C", 0, 5, 0)], 100, 799);
        Assert.Equal(3999d, t.Subtotal);
        Assert.Equal(3699d, t.Total, 6);
        Assert.Equal(3799d, t.Tagihan, 6);
        Assert.Equal(3000d, t.Sisa, 6);
    }

    [FixtureFact]
    public async Task Piutang_MengurangiStokMencatatRiwayatDanMenjurnalSisa()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_toko_piutang_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_TOKO_PIUTANG_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO tokojenisbarang(kd_jenis,nm_jenis) VALUES('J1','Sembako')");
        await db.ExecAsync("INSERT INTO tokobarang(kode_brng,nama_brng,kode_sat,jenis,stok,dasar,h_beli,distributor,grosir,retail,status) VALUES('T1','Gula','PCS','J1',10,600,600,700,800,1000,'1'),('T2','Teh','PCS','J1',2,500,500,600,650,900,'1')");
        await db.ExecAsync("INSERT INTO tokomember(no_member,nama) VALUES('M1','Member Uji')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('1PT','Piutang Toko'),('1KP','Kontra Piutang Toko')");
        await db.ExecAsync("INSERT INTO set_akun(Piutang_Toko,Kontra_Piutang_Toko) VALUES('1PT','1KP')");
        var tgl = new DateTime(2026, 12, 6);
        var svc = new TokoPiutangService(settings);
        var h = new TokoPiutangHeader(tgl, "P1", "M1", "uji", "Retail", 100, 500, tgl.AddDays(30));

        Assert.Equal("TP2026120600001", await svc.NomorBerikutnyaAsync(tgl));
        Assert.Equal(700d, (await svc.BarangAsync("gula", "Distributor")).Single().Harga);
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h with { NoMember = "" }, [new("T1", 1, 1000, 0)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h with { JenisJual = "X" }, [new("T1", 1, 1000, 0)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h with { TglTempo = tgl.AddDays(-1) }, [new("T1", 1, 1000, 0)], "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h with { UangMuka = 5000 }, [new("T1", 1, 1000, 0)], "P1")); // melebihi tagihan 1100
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [new("T1", 0, 1000, 0)], "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h with { NoMember = "ZZ" }, [new("T1", 1, 1000, 0)], "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h, [new("T1", 2, 1000, 0), new("T2", 3, 900, 0)], "P1")); // stok T2 kurang
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM tokopiutang"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));

        // T1: 3 x 1000 dis 10% = 2700. T2: 2 x 900 = 1800. total 4500 + ongkir 100 = 4600; uang muka 500 → sisa 4100.
        var no = await svc.SimpanAsync(h, [new("T1", 3, 1000, 10), new("T2", 2, 900, 0)], "P1");
        Assert.Equal("TP2026120600001", no);
        var head = await db.FirstAsync("SELECT * FROM tokopiutang WHERE nota_piutang=@p0", no);
        Assert.Equal("Member Uji", head!.S("nm_member"));
        Assert.Equal(500d, Convert.ToDouble(head["uangmuka"]));
        Assert.Equal(4100d, Convert.ToDouble(head["sisapiutang"]), 6);
        Assert.Equal(new DateTime(2027, 1, 5), Convert.ToDateTime(head["tgltempo"]));
        Assert.Equal(7d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));
        Assert.Equal(0d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T2'")));
        var d = await db.FirstAsync("SELECT * FROM toko_detail_piutang WHERE kode_brng='T1'");
        Assert.Equal(3000d, Convert.ToDouble(d!["subtotal"]));
        Assert.Equal(300d, Convert.ToDouble(d["bsr_dis"]));
        Assert.Equal(2700d, Convert.ToDouble(d["total"]));
        Assert.Equal(600d, Convert.ToDouble(d["h_beli"]));
        var rw = await db.FirstAsync("SELECT * FROM toko_riwayat_barang WHERE kode_brng='T1'");
        Assert.Equal(3d, Convert.ToDouble(rw!["keluar"]));
        Assert.Equal(7d, Convert.ToDouble(rw["stok_akhir"]));
        Assert.Equal("Piutang", rw.S("posisi"));
        Assert.Equal(4100d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='1PT'")), 6);
        Assert.Equal(4100d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='1KP'")), 6);

        // lunas oleh uang muka → sisa 0, tidak ada jurnal baru.
        var jurnalSebelum = await db.CountAsync("SELECT COUNT(*) FROM jurnal");
        var no2 = await svc.SimpanAsync(h with { Ongkir = 0, UangMuka = 1000 }, [new("T1", 1, 1000, 0)], "P1");
        Assert.Equal("TP2026120600002", no2);
        Assert.Equal(0d, Convert.ToDouble(await db.ScalarAsync("SELECT sisapiutang FROM tokopiutang WHERE nota_piutang=@p0", no2)));
        Assert.Equal(jurnalSebelum, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));
        Assert.Equal(3, (await svc.DaftarAsync(tgl, tgl, "")).Count);
    }
}
