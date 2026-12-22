using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class BayarPemesananTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_BAYAR_PESAN_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_bayar_pesan_fixture.";
        }
    }

    [Fact]
    public async Task TanpaIzinDitolakSebelumKoneksi()
    {
        var repo = new BayarPemesananRepository(new DatabaseSettings { Host = "127.0.0.1", Port = 1 });
        var jenis = BayarPemesananRepository.Semua[0];
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.FakturTerbukaAsync(jenis, new AuthenticatedUser(), null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(jenis, new AuthenticatedUser(), DateTime.Today, "F1", "P1", 1, "", "Kas", "B1"));
    }

    [FixtureFact]
    public async Task BayarDanBatal_EmpatJenis_MenjagaStatusDanJurnal()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_bayar_pesan_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_BAYAR_PESAN_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES('P1','Petugas Uji','1')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('HUT','Hutang Usaha'),('KAS','Kas'),('MDR','Mandiri H2H')");
        await db.ExecAsync("INSERT INTO akun_bayar_hutang(nama_bayar,kd_rek) VALUES('Kas Uji','KAS'),('Mandiri H2H','MDR'),('Tanpa Rek','')");
        await db.ExecAsync("INSERT INTO set_akun_mandiri(kd_rek,kd_rek_biaya,kode_rs,kode_mcm,no_rekening) VALUES('MDR','KAS','RS','MCM','1')");
        await db.ExecAsync("INSERT INTO set_akun(Bayar_Pemesanan_Obat,Bayar_Pemesanan_Non_Medis,Kontra_Penerimaan_AsetInventaris,Bayar_Pemesanan_Toko) VALUES('HUT','HUT','HUT','HUT')");
        await db.ExecAsync("INSERT INTO set_akun2(Bayar_Pemesanan_Dapur) VALUES('HUT')");
        var repo = new BayarPemesananRepository(settings);
        var tgl = new DateTime(2026, 12, 9);
        async Task<long> NetAsync(string rek) => Convert.ToInt64(await db.ScalarAsync("SELECT COALESCE(SUM(debet)-SUM(kredit),0) FROM detailjurnal WHERE kd_rek=@p0", rek) ?? 0L);

        foreach (var jenis in BayarPemesananRepository.Semua)
        {
            var kode = "S" + jenis.Tile[^3..];
            await db.ExecAsync($"INSERT INTO `{jenis.Supplier}`(kode_suplier,nama_suplier) VALUES(@p0,'Suplier Uji')", kode);
            string F(int n) => jenis.Tile[^4..] + "F" + n;
            async Task Pesan(int n, string status, double tagihan) => await db.ExecAsync($"""
                INSERT INTO `{jenis.Order}`(no_faktur,no_order,kode_suplier,nip,tgl_pesan,tgl_faktur,tgl_tempo,tagihan,status)
                VALUES(@p0,@p1,@p2,'P1','2026-12-01','2026-12-02','2026-12-20',@p3,@p4)
                """, F(n), "O" + n, kode, tagihan, status);
            await Pesan(1, "Belum Dibayar", 1000);
            // tokopemesanan tidak punya status Titip Faktur.
            await Pesan(2, jenis.Order == "tokopemesanan" ? "Belum Lunas" : "Titip Faktur", 2000);
            await Pesan(3, "Sudah Dibayar", 3000);
            var user = new AuthenticatedUser { UserId = "P1", Permissions = new HashSet<string> { jenis.Permission } };
            var tanpaIzin = new AuthenticatedUser();

            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.FakturTerbukaAsync(jenis, tanpaIzin, null));
            Assert.Equal([F(1), F(2)], (await repo.FakturTerbukaAsync(jenis, user, null)).Select(r => r.S("no_faktur")));

            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(jenis, tanpaIzin, tgl, F(1), "P1", 100, "", "Kas Uji", "B1"));
            await Assert.ThrowsAsync<ArgumentException>(() => repo.BayarAsync(jenis, user, tgl, F(1), "P1", 0, "", "Kas Uji", "B1"));
            await Assert.ThrowsAsync<ArgumentException>(() => repo.BayarAsync(jenis, user, tgl, F(1), "P1", 100, "", "Kas Uji", " "));
            await Assert.ThrowsAsync<ArgumentException>(() => repo.BayarAsync(jenis, user, tgl, F(1), "TIDAK-ADA", 100, "", "Kas Uji", "B1"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(jenis, user, tgl, F(3), "P1", 100, "", "Kas Uji", "B1"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(jenis, user, tgl, F(1), "P1", 100, "", "Mandiri H2H", "B1"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(jenis, user, tgl, F(1), "P1", 100, "", "Tanpa Rek", "B1"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(jenis, user, tgl, F(1), "P1", 100, "", "Tidak Ada", "B1"));
            Assert.Equal(0, await db.CountAsync($"SELECT COUNT(*) FROM `{jenis.Pay}` WHERE no_faktur=@p0", F(1)));

            Assert.Equal("Belum Lunas", await repo.BayarAsync(jenis, user, tgl, F(1), "P1", 400, "Cicilan", "Kas Uji", "B1"));
            await Assert.ThrowsAsync<ArgumentException>(() => repo.BayarAsync(jenis, user, tgl, F(1), "P1", 700, "", "Kas Uji", "B2"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(jenis, user, tgl, F(1), "P1", 100, "", "Kas Uji", "B1"));
            Assert.Equal("Sudah Dibayar", await repo.BayarAsync(jenis, user, tgl, F(1), "P1", 600, "", "Kas Uji", "B2"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BayarAsync(jenis, user, tgl, F(1), "P1", 1, "", "Kas Uji", "B3"));
            Assert.Equal(1000, await NetAsync("HUT"));
            Assert.Equal(-1000, await NetAsync("KAS"));
            Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM (SELECT no_jurnal FROM detailjurnal GROUP BY no_jurnal HAVING SUM(debet)<>SUM(kredit)) x"));
            Assert.Equal(jenis.Order == "tokopemesanan" ? "Belum Lunas" : "Titip Faktur", await db.StrAsync($"SELECT status FROM `{jenis.Order}` WHERE no_faktur=@p0", F(2)));
            Assert.Equal("Sudah Dibayar", await repo.BayarAsync(jenis, user, tgl, F(2), "P1", 2000, "Lunas titipan", "Kas Uji", "B4"));

            var riwayat = await repo.DaftarBayarAsync(jenis, user, tgl.AddDays(-1), tgl.AddDays(1), F(1));
            Assert.Equal(2, riwayat.Count);
            BayarPemesananBaris Baris(Row r) => new(r.Dt("tgl_bayar")!.Value, r.S("no_faktur"), r.S("nip"), r.D("besar_bayar"), r.S("keterangan"), r.S("nama_bayar"), r.S("no_bukti"));
            var b1 = Baris(riwayat.Single(r => r.S("no_bukti") == "B1"));
            var b2 = Baris(riwayat.Single(r => r.S("no_bukti") == "B2"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BatalAsync(jenis, tanpaIzin, b2));
            await repo.BatalAsync(jenis, user, b2);
            Assert.Equal("Belum Lunas", await db.StrAsync($"SELECT status FROM `{jenis.Order}` WHERE no_faktur=@p0", F(1)));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BatalAsync(jenis, user, b2));
            await repo.BatalAsync(jenis, user, b1);
            Assert.Equal("Belum Dibayar", await db.StrAsync($"SELECT status FROM `{jenis.Order}` WHERE no_faktur=@p0", F(1)));
            await repo.BatalAsync(jenis, user, Baris((await repo.DaftarBayarAsync(jenis, user, tgl, tgl, F(2))).Single()));
            Assert.Equal("Belum Dibayar", await db.StrAsync($"SELECT status FROM `{jenis.Order}` WHERE no_faktur=@p0", F(2)));
            Assert.Equal(0, await NetAsync("HUT"));
            Assert.Equal(0, await NetAsync("KAS"));
            Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM (SELECT no_jurnal FROM detailjurnal GROUP BY no_jurnal HAVING SUM(debet)<>SUM(kredit)) x"));
            await db.ExecAsync($"DELETE FROM `{jenis.Pay}`");
            await db.ExecAsync("DELETE FROM detailjurnal"); await db.ExecAsync("DELETE FROM jurnal");
        }
    }
}
