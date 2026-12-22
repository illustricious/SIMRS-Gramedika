using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class PiutangJasaPerusahaanTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PIUTANG_JASA_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_piutang_jasa_fixture.";
        }
    }

    [Fact]
    public void Hitung_MengikutiRumusKhanza()
    {
        var h = PiutangJasaPerusahaanRepository.Hitung([new("K1", 3, 1000, 10), new("K2", 1, 500, 0)], 5, 100, 12, 2);
        Assert.Equal(3200, h.Grand);          // 3000-300 + 500
        Assert.Equal(160, h.Manajemen);
        Assert.Equal(384, h.Ppn);
        Assert.Equal(64, h.Pph);
        Assert.Equal(3200 + 160 + 100 + 384 + 64, h.TotalTagihan);
    }

    [Fact]
    public async Task TanpaIzinDitolakSebelumKoneksi()
    {
        var repo = new PiutangJasaPerusahaanRepository(new DatabaseSettings { Host = "127.0.0.1", Port = 1 });
        var u = new AuthenticatedUser();
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DaftarAsync(u, DateTime.Today, DateTime.Today, null, false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(u, DateTime.Today, DateTime.Today, "P1", "C1", "x", [new("K1", 1, 1, 0)], 0, 0, 0, 0));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(u, DateTime.Today, "P1", 1, "x", "Kas"));
    }

    [FixtureFact]
    public async Task PiutangDanBayar_MenjagaRincianSisaDanJurnal()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_piutang_jasa_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PIUTANG_JASA_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES('P1','Petugas Uji','1')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('PIU','Piutang'),('PEN','Pendapatan'),('KAS','Kas'),('BNK','Bank')");
        await db.ExecAsync("INSERT INTO perusahaan_pasien(kode_perusahaan,nama_perusahaan) VALUES('C1','PT Uji')");
        await db.ExecAsync("INSERT INTO kategori_piutang_jasa_perusahaan(kode_kategori,nama_kategori) VALUES('K1','Konsultasi'),('K2','Sewa')");
        await db.ExecAsync("INSERT INTO akun_bayar(nama_bayar,kd_rek) VALUES('Kas Uji','KAS'),('Tanpa Rek','')");
        await db.ExecAsync("INSERT INTO set_akun2(Piutang_Jasa_Perusahaan,Pendapatan_Piutang_Jasa_Perusahaan) VALUES('PIU','PEN')");
        var repo = new PiutangJasaPerusahaanRepository(settings);
        var tgl = new DateTime(2026, 12, 9);
        var user = new AuthenticatedUser { UserId = "P1", Permissions = new HashSet<string> { "piutang_jasa_perusahaan", "bayar_piutang_jasa_perusahaan" } };
        var hanyaPiutang = new AuthenticatedUser { UserId = "P1", Permissions = new HashSet<string> { "piutang_jasa_perusahaan" } };
        async Task<long> NetAsync(string rek) => Convert.ToInt64(await db.ScalarAsync("SELECT COALESCE(SUM(debet)-SUM(kredit),0) FROM detailjurnal WHERE kd_rek=@p0", rek) ?? 0L);
        PiutangJasaBaris[] rincian = [new("K1", 3, 1000, 10), new("K2", 1, 500, 0)];

        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(user, tgl, tgl, "P1", "C1", "x", [], 0, 0, 12, 2));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(user, tgl, tgl, "P1", "C1", " ", rincian, 0, 0, 12, 2));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(user, tgl, tgl.AddDays(-1), "P1", "C1", "x", rincian, 0, 0, 12, 2));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(user, tgl, tgl, "P1", "C1", "x", [new("K1", 1, 10, 0), new("K1", 1, 10, 0)], 0, 0, 12, 2));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(user, tgl, tgl, "P1", "C1", "x", [new("K1", 1, 10, 150)], 0, 0, 12, 2));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(user, tgl, tgl, "P1", "C1", "x", [new("XX", 1, 10, 0)], 0, 0, 12, 2));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(user, tgl, tgl, "P1", "ZZ", "x", rincian, 0, 0, 12, 2));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(user, tgl, tgl, "TIDAK", "C1", "x", rincian, 0, 0, 12, 2));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM piutang_jasa_perusahaan"));

        Assert.Equal("PJP20261209001", await repo.NomorBerikutnyaAsync(tgl));
        var no = await repo.SimpanAsync(user, tgl, tgl.AddDays(30), "P1", "C1", "Jasa Desember", rincian, 5, 100, 12, 2);
        Assert.Equal("PJP20261209001", no);
        var head = (await db.FirstAsync("SELECT * FROM piutang_jasa_perusahaan WHERE no_piutang=@p0", no))!;
        Assert.Equal(3200, head.D("grand_total"));
        Assert.Equal(3908, head.D("totalpiutang"));
        Assert.Equal(3908, head.D("sisapiutang"));
        Assert.Equal("Belum Lunas", head.S("status"));
        Assert.Equal(2, await db.CountAsync("SELECT COUNT(*) FROM detail_piutang_jasa_perusahaan WHERE no_piutang=@p0", no));
        Assert.Equal(300, (await db.FirstAsync("SELECT besar_diskon FROM detail_piutang_jasa_perusahaan WHERE no_piutang=@p0 AND kode_kategori='K1'", no))!.D("besar_diskon"));
        Assert.Equal(3908, await NetAsync("PIU"));
        Assert.Equal(-3908, await NetAsync("PEN"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(hanyaPiutang, tgl, no, 100, "x", "Kas Uji"));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.BayarAsync(user, tgl, no, 0, "x", "Kas Uji"));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.BayarAsync(user, tgl, no, 100, " ", "Kas Uji"));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.BayarAsync(user, tgl, no, 4000, "x", "Kas Uji"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(user, tgl, no, 100, "x", "Tanpa Rek"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(user, tgl, no, 100, "x", "Tidak Ada"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(user, tgl, "TIDAK", 100, "x", "Kas Uji"));

        await repo.BayarAsync(user, tgl, no, 1000, "Cicil 1", "Kas Uji");
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(user, tgl, no, 100, "dobel", "Kas Uji"));
        Assert.Equal(2908, (await db.FirstAsync("SELECT sisapiutang FROM piutang_jasa_perusahaan WHERE no_piutang=@p0", no))!.D("sisapiutang"));
        await repo.BayarAsync(user, tgl.AddDays(1), no, 2908, "Lunas", "Kas Uji");
        Assert.Equal("Sudah Lunas", await db.StrAsync("SELECT status FROM piutang_jasa_perusahaan WHERE no_piutang=@p0", no));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.BayarAsync(user, tgl.AddDays(2), no, 1, "lebih", "Kas Uji"));
        Assert.Equal(0, await NetAsync("PIU"));
        Assert.Equal(3908, await NetAsync("KAS"));

        var riwayat = await repo.DaftarBayarAsync(user, tgl, tgl.AddDays(1), no);
        Assert.Equal(2, riwayat.Count);
        BayarPiutangJasaBaris Baris(Row r) => new(r.Dt("tgl_bayar")!.Value, r.S("kode_perusahaan"), r.S("no_piutang"), r.S("kd_rek"), r.S("nama_bayar"), r.D("besar_cicilan"));
        var b1 = Baris(riwayat.Single(r => r.D("besar_cicilan") == 1000));
        var b2 = Baris(riwayat.Single(r => r.D("besar_cicilan") == 2908));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BatalBayarAsync(hanyaPiutang, b2));
        await repo.BatalBayarAsync(user, b2);
        Assert.Equal("Belum Lunas", await db.StrAsync("SELECT status FROM piutang_jasa_perusahaan WHERE no_piutang=@p0", no));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BatalBayarAsync(user, b2));
        await repo.BatalBayarAsync(user, b1);
        Assert.Equal(3908, (await db.FirstAsync("SELECT sisapiutang FROM piutang_jasa_perusahaan WHERE no_piutang=@p0", no))!.D("sisapiutang"));
        Assert.Equal(3908, await NetAsync("PIU"));
        Assert.Equal(0, await NetAsync("KAS"));

        await repo.HapusAsync(user, no);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.HapusAsync(user, no));
        Assert.Equal(0, await NetAsync("PIU"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM (SELECT no_jurnal FROM detailjurnal GROUP BY no_jurnal HAVING SUM(debet)<>SUM(kredit)) x"));
    }
}
