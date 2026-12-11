using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class ValidasiTagihanTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_VALIDASI_TAGIHAN_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_validasi_tagihan_fixture.";
        }
    }

    [Fact]
    public async Task TanpaIzinDitolakSebelumKoneksi()
    {
        var repo = new ValidasiTagihanRepository(new DatabaseSettings { Host = "127.0.0.1", Port = 1 });
        var jenis = ValidasiTagihanRepository.Semua[0];
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.TagihanAsync(jenis, new AuthenticatedUser(), null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.ValidasiAsync(jenis, new AuthenticatedUser(), "T1", DateTime.Today, "P1", "Kas", "B1", "", [new("F1", 1)]));
    }

    [FixtureFact]
    public async Task Validasi_EmpatJenis_MembayarFakturTerpilihDanMenutupTagihan()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_validasi_tagihan_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_VALIDASI_TAGIHAN_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES('P1','Petugas Uji','1')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('HUT','Hutang Usaha'),('KAS','Kas')");
        await db.ExecAsync("INSERT INTO akun_bayar_hutang(nama_bayar,kd_rek) VALUES('Kas Uji','KAS')");
        await db.ExecAsync("INSERT INTO set_akun(Bayar_Pemesanan_Obat,Bayar_Pemesanan_Non_Medis,Kontra_Penerimaan_AsetInventaris) VALUES('HUT','HUT','HUT')");
        await db.ExecAsync("INSERT INTO set_akun2(Bayar_Pemesanan_Dapur) VALUES('HUT')");
        var repo = new ValidasiTagihanRepository(settings);
        var tgl = new DateTime(2026, 12, 9);
        async Task<long> NetAsync(string rek) => Convert.ToInt64(await db.ScalarAsync("SELECT COALESCE(SUM(debet)-SUM(kredit),0) FROM detailjurnal WHERE kd_rek=@p0", rek) ?? 0L);
        long hutang = 0;

        foreach (var jenis in ValidasiTagihanRepository.Semua)
        {
            var t = jenis.Titip;
            var kode = "S" + t.Prefix;
            await db.ExecAsync($"INSERT INTO `{t.Supplier}`(kode_suplier,nama_suplier) VALUES(@p0,'Suplier Uji')", kode);
            async Task Pesan(string no, double tagihan) => await db.ExecAsync($"""
                INSERT INTO `{t.Order}`(no_faktur,no_order,kode_suplier,nip,tgl_pesan,tgl_faktur,tgl_tempo,tagihan,status)
                VALUES(@p0,@p1,@p2,'P1','2026-12-01','2026-12-02','2026-12-20',@p3,'Titip Faktur')
                """, no, "O" + no, kode, tagihan);
            string F(int n) => t.Prefix + "F" + n;
            await Pesan(F(1), 1000); await Pesan(F(2), 2000); await Pesan(F(3), 500);
            var tag = t.Prefix + "T1";
            await db.ExecAsync($"INSERT INTO `{t.Titip}`(no_tagihan,tanggal,nip,keterangan,status) VALUES(@p0,'2026-12-05','P1','Uji','Ditagihkan')", tag);
            foreach (var n in new[] { 1, 2, 3 }) await db.ExecAsync($"INSERT INTO `{t.Detail}`(no_tagihan,no_faktur) VALUES(@p0,@p1)", tag, F(n));
            await db.ExecAsync($"INSERT INTO `{t.Pay}`(tgl_bayar,no_faktur,nip,besar_bayar,keterangan,nama_bayar,no_bukti) VALUES('2026-12-06',@p0,'P1',500,'cicil','Kas Uji','C1')", F(2));

            var user = new AuthenticatedUser { UserId = "P1", Permissions = new HashSet<string> { jenis.Permission } };
            var tanpaIzin = new AuthenticatedUser();
            Assert.Equal([tag], (await repo.TagihanAsync(jenis, user, null)).Select(r => r.S("no_tagihan")));
            var fakturTag = await repo.FakturTagihanAsync(jenis, user, tag);
            Assert.Equal(3, fakturTag.Count);
            Assert.Equal(1500, fakturTag.Single(r => r.S("no_faktur") == F(2)).D("sisa"));

            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.ValidasiAsync(jenis, tanpaIzin, tag, tgl, "P1", "Kas Uji", "B1", "", [new(F(1), 1000)]));
            await Assert.ThrowsAsync<ArgumentException>(() => repo.ValidasiAsync(jenis, user, tag, tgl, "P1", "Kas Uji", " ", "", [new(F(1), 1000)]));
            await Assert.ThrowsAsync<ArgumentException>(() => repo.ValidasiAsync(jenis, user, tag, tgl, "P1", "Kas Uji", "B1", "", []));
            await Assert.ThrowsAsync<ArgumentException>(() => repo.ValidasiAsync(jenis, user, tag, tgl, "P1", "Kas Uji", "B1", "", [new(F(1), 1001)]));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.ValidasiAsync(jenis, user, tag, tgl, "P1", "Kas Uji", "B1", "", [new("LAIN", 10)]));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.ValidasiAsync(jenis, user, tag, tgl, "P1", "Tidak Ada", "B1", "", [new(F(1), 1000)]));
            Assert.Equal("Ditagihkan", await db.StrAsync($"SELECT status FROM `{t.Titip}` WHERE no_tagihan=@p0", tag));

            // F1 lunas, F2 dibayar sebagian (1000 dari sisa 1500), F3 tidak dipilih.
            Assert.Equal(2, await repo.ValidasiAsync(jenis, user, tag, tgl, "P1", "Kas Uji", "B1", "Validasi", [new(F(1), 1000), new(F(2), 1000)]));
            hutang += 2000;
            Assert.Equal("Sudah Dibayar", await db.StrAsync($"SELECT status FROM `{t.Order}` WHERE no_faktur=@p0", F(1)));
            Assert.Equal("Belum Lunas", await db.StrAsync($"SELECT status FROM `{t.Order}` WHERE no_faktur=@p0", F(2)));
            Assert.Equal("Belum Lunas", await db.StrAsync($"SELECT status FROM `{t.Order}` WHERE no_faktur=@p0", F(3)));
            Assert.Equal("Dibayar", await db.StrAsync($"SELECT status FROM `{t.Titip}` WHERE no_tagihan=@p0", tag));
            Assert.Empty(await repo.TagihanAsync(jenis, user, null));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.ValidasiAsync(jenis, user, tag, tgl, "P1", "Kas Uji", "B2", "", [new(F(3), 500)]));
            Assert.Equal(hutang, await NetAsync("HUT"));
            Assert.Equal(-hutang, await NetAsync("KAS"));
            Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM (SELECT no_jurnal FROM detailjurnal GROUP BY no_jurnal HAVING SUM(debet)<>SUM(kredit)) x"));
            // Jurnal tiap jenis memakai no. bukti yang sama (B1) pada tanggal yang sama; hapus agar jenis berikutnya bersih.
            await db.ExecAsync("DELETE FROM detailjurnal"); await db.ExecAsync("DELETE FROM jurnal");
            hutang = 0;
        }
    }
}
