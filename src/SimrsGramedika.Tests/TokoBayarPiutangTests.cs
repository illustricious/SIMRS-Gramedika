using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class TokoBayarPiutangTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_TOKO_BAYAR_PIUTANG_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_toko_bayar_piutang_fixture.";
        }
    }

    [FixtureFact]
    public async Task BayarPiutang_MencatatCicilanMenjurnalDanMenjagaSisa()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_toko_bayar_piutang_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_TOKO_BAYAR_PIUTANG_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO tokomember(no_member,nama) VALUES('M1','Member Satu'),('M2','Member Dua')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('1PT','Piutang Toko'),('KAS','Kas'),('BNK','Bank')");
        await db.ExecAsync("INSERT INTO akun_bayar(nama_bayar,kd_rek,ppn) VALUES('Kas Tunai','KAS',0),('Bank','BNK',0),('Tanpa Rek','',0)");
        await db.ExecAsync("INSERT INTO set_akun(Piutang_Toko) VALUES('1PT')");
        await db.ExecAsync("INSERT INTO tokopiutang(nota_piutang,tgl_piutang,nip,no_member,nm_member,catatan,jns_jual,ongkir,uangmuka,sisapiutang,tgltempo) VALUES('TP1','2026-12-01','P1','M1','Member Satu','','Retail',0,0,1000,'2027-01-01'),('TP2','2026-12-02','P1','M2','Member Dua','','Retail',0,0,500,'2027-01-01')");
        var svc = new TokoBayarPiutangService(settings);
        var tgl = new DateTime(2026, 12, 7);
        var x = new TokoBayarPiutangInput(tgl, "M1", "TP1", 400, "cicilan 1", "Kas Tunai");

        var (mem, akun) = await svc.ReferensiAsync();
        Assert.Equal(2, mem.Count);
        Assert.Contains("Bank", akun);
        var awal = await svc.PiutangMemberAsync("M1");
        Assert.Equal(1000d, awal.Single().Sisa);

        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(x with { Cicilan = 0 }, "P1"));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(x with { Keterangan = " " }, "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(x with { NamaAkunBayar = "Tanpa Rek" }, "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(x with { Nota = "TP-X" }, "P1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(x with { Nota = "TP2" }, "P1"));      // nota milik M2
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(x with { Cicilan = 1001 }, "P1"));   // melebihi sisa
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM toko_bayar_piutang"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));

        await svc.SimpanAsync(x, "P1");
        var b = await db.FirstAsync("SELECT * FROM toko_bayar_piutang WHERE nota_piutang='TP1'");
        Assert.Equal(400d, Convert.ToDouble(b!["besar_cicilan"]));
        Assert.Equal("KAS", b.S("kd_rek"));
        Assert.Equal("1PT", b.S("kd_rek_kontra"));
        Assert.Equal(400d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='KAS'")));
        Assert.Equal(400d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='1PT'")));
        Assert.Equal(600d, (await svc.PiutangMemberAsync("M1")).Single().Sisa);

        // pembayaran kedua pada hari, nota, dan akun yang sama ditolak; akun lain boleh.
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(x with { Cicilan = 100 }, "P1"));
        await svc.SimpanAsync(x with { Cicilan = 600, NamaAkunBayar = "Bank" }, "P1");
        Assert.Equal(0d, (await svc.PiutangMemberAsync("M1")).Single().Sisa);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(x with { Cicilan = 1, NamaAkunBayar = "Bank", Tanggal = tgl.AddDays(1) }, "P1")); // sudah lunas
        Assert.Equal(2, (await svc.DaftarAsync(tgl, tgl, "")).Count);
    }
}
