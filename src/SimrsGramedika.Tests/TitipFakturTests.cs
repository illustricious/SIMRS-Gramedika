using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class TitipFakturTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_TITIP_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_titip_fixture.";
        }
    }

    [Fact]
    public async Task TanpaIzinDitolakSebelumKoneksi()
    {
        var repo = new TitipFakturRepository(new DatabaseSettings { Host = "127.0.0.1", Port = 1 });
        var jenis = TitipFakturRepository.Semua[0];
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DaftarAsync(jenis, new AuthenticatedUser(), null, null, null, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(jenis, new AuthenticatedUser(), DateTime.Today, "P1", "Uji", ["F1"]));
    }

    [FixtureFact]
    public async Task TitipFaktur_EmpatJenis_MengelompokkanFakturDanMenjagaStatus()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_titip_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_TITIP_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES('P1','Petugas Uji','1')");
        var repo = new TitipFakturRepository(settings);
        foreach (var jenis in TitipFakturRepository.Semua)
        {
            var kode = "S" + jenis.Prefix.ToLowerInvariant();
            await db.ExecAsync($"INSERT INTO `{jenis.Supplier}`(kode_suplier,nama_suplier) VALUES(@p0,'Suplier Uji')", kode);
            string F(int n) => jenis.Prefix + "F" + n;
            async Task Pesan(int n, string status, double tagihan, string tempo) => await db.ExecAsync($"""
                INSERT INTO `{jenis.Order}`(no_faktur,no_order,kode_suplier,nip,tgl_pesan,tgl_faktur,tgl_tempo,tagihan,status)
                VALUES(@p0,@p1,@p2,'P1','2026-12-01','2026-12-02',@p3,@p4,@p5)
                """, F(n), "O" + n, kode, tempo, tagihan, status);
            await Pesan(1, "Belum Dibayar", 1000, "2026-12-20");
            await Pesan(2, "Belum Lunas", 2000, "2026-12-10");
            await Pesan(3, "Sudah Dibayar", 3000, "2026-12-05");
            await Pesan(4, "Belum Dibayar", 4000, "2026-12-30");
            await db.ExecAsync($"INSERT INTO `{jenis.Pay}`(tgl_bayar,no_faktur,nip,besar_bayar,keterangan,nama_bayar,no_bukti) VALUES('2026-12-03',@p0,'P1',500,'','Kas','B1')", F(2));

            var user = new AuthenticatedUser { UserId = "P1", Permissions = new HashSet<string> { jenis.Permission } };
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DaftarAsync(jenis, new AuthenticatedUser(), null, null, null, null));
            var daftar = await repo.DaftarAsync(jenis, user, null, null, null, null);
            Assert.Equal([F(2), F(1), F(4)], daftar.Select(r => r.S("no_faktur")));
            Assert.Equal(1500d, daftar[0].D("sisa"));
            Assert.Empty(await repo.DaftarAsync(jenis, user, "Tidak Ada", null, null, null));
            Assert.Single(await repo.DaftarAsync(jenis, user, "Uji", F(1), null, null));
            Assert.Equal(2, (await repo.DaftarAsync(jenis, user, null, null, null, (new DateTime(2026, 12, 15), new DateTime(2026, 12, 31)))).Count);

            var tanggal = new DateTime(2026, 12, 9);
            Assert.Equal($"{jenis.Prefix}20261209001", await repo.NomorBerikutnyaAsync(jenis, tanggal));
            await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(jenis, user, tanggal, "P1", " ", [F(1)]));
            await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(jenis, user, tanggal, "P1", "Uji", []));
            await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(jenis, user, tanggal, "TIDAK-ADA", "Uji", [F(1)]));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(jenis, new AuthenticatedUser(), tanggal, "P1", "Uji", [F(1)]));
            // Satu faktur sudah lunas: seluruh transaksi dibatalkan, faktur lain tidak berubah.
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(jenis, user, tanggal, "P1", "Uji", [F(4), F(3)]));
            Assert.Equal(0, await db.CountAsync($"SELECT COUNT(*) FROM `{jenis.Titip}`"));
            Assert.Equal("Belum Dibayar", await db.StrAsync($"SELECT status FROM `{jenis.Order}` WHERE no_faktur=@p0", F(4)));

            var nomor = await repo.SimpanAsync(jenis, user, tanggal, "P1", "Tagihan uji", [F(1), F(2)]);
            Assert.Equal($"{jenis.Prefix}20261209001", nomor);
            Assert.Equal("Ditagihkan", await db.StrAsync($"SELECT status FROM `{jenis.Titip}` WHERE no_tagihan=@p0", nomor));
            Assert.Equal(2, await db.CountAsync($"SELECT COUNT(*) FROM `{jenis.Detail}` WHERE no_tagihan=@p0", nomor));
            Assert.Equal(2, await db.CountAsync($"SELECT COUNT(*) FROM `{jenis.Order}` WHERE status='Titip Faktur' AND no_faktur IN (@p0,@p1)", F(1), F(2)));
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(jenis, user, tanggal, "P1", "Ulang", [F(1)]));
            Assert.Equal([F(4)], (await repo.DaftarAsync(jenis, user, null, null, null, null)).Select(r => r.S("no_faktur")));
            Assert.Equal($"{jenis.Prefix}20261209002", await repo.SimpanAsync(jenis, user, tanggal, "P1", "Tagihan kedua", [F(4)]));
            Assert.Empty(await repo.DaftarAsync(jenis, user, null, null, null, null));

            Assert.Equal(2, (await repo.TagihanAsync(jenis, user, jenis.Prefix + "20261209")).Count);
            await repo.BatalAsync(jenis, user, nomor);
            await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BatalAsync(jenis, user, nomor));
            Assert.Equal(0, await db.CountAsync($"SELECT COUNT(*) FROM `{jenis.Order}` WHERE status='Titip Faktur' AND no_faktur IN (@p0,@p1)", F(1), F(2)));
        }
    }
}
