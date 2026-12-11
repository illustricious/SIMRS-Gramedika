using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class PeminjamanBerkasTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PEMINJAMAN_BERKAS_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_peminjaman_berkas_fixture.";
        }
    }

    [Fact]
    public async Task TanpaIzinDitolakSebelumKoneksi()
    {
        var svc = new PeminjamanBerkasService(new DatabaseSettings { Host = "127.0.0.1", Port = 1 });
        var u = new AuthenticatedUser();
        var baris = new Row(new Dictionary<string, object?>());
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.PinjamAsync(u, "RM1", "A", "R1", "P1", DateTime.Today));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.KembalikanAsync(u, baris, "P1", DateTime.Today));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.HapusAsync(u, baris));
    }

    private static Row Baris(string status, string rm = "RM1") => new(new Dictionary<string, object?>
    {
        ["peminjam"] = "Poli Umum", ["id_ruang"] = "R1", ["no_rkm_medis"] = rm, ["tgl_pinjam"] = "2026-12-01", ["nip"] = "P1", ["status_pinjam"] = status,
    });

    [FixtureFact]
    public async Task PinjamKembalikanHapus_MengikutiAturanJava()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_peminjaman_berkas_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PEMINJAMAN_BERKAS_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES('RM1','Pasien Satu')");
        await db.ExecAsync("INSERT INTO inventaris_ruang(id_ruang,nama_ruang) VALUES('R1','Poli Umum')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES('P1','Petugas Satu','1'),('P2','Petugas Dua','1')");
        var user = new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string> { "peminjaman_berkas" } };
        var svc = new PeminjamanBerkasService(settings);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.PinjamAsync(user, "RM1", " ", "R1", "P1", new DateTime(2026, 12, 1)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.PinjamAsync(user, "XX", "Poli Umum", "R1", "P1", new DateTime(2026, 12, 1)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.PinjamAsync(user, "RM1", "Poli Umum", "ZZ", "P1", new DateTime(2026, 12, 1)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.PinjamAsync(user, "RM1", "Poli Umum", "R1", "ZZ", new DateTime(2026, 12, 1)));

        await svc.PinjamAsync(user, "RM1", "Poli Umum", "R1", "P1", new DateTime(2026, 12, 1));
        Assert.Equal("Masih Dipinjam", await db.StrAsync("SELECT status_pinjam FROM peminjaman_berkas WHERE no_rkm_medis='RM1'"));
        // Berkas yang masih dipinjam tidak bisa dipinjam lagi, dan belum bisa dihapus.
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.PinjamAsync(user, "RM1", "Poli Anak", "R1", "P1", new DateTime(2026, 12, 2)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.HapusAsync(user, Baris("Masih Dipinjam")));
        // Tanggal kembali tidak boleh mendahului tanggal pinjam.
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.KembalikanAsync(user, Baris("Masih Dipinjam"), "P2", new DateTime(2026, 11, 30)));

        await svc.KembalikanAsync(user, Baris("Masih Dipinjam"), "P2", new DateTime(2026, 12, 3));
        Assert.Equal("Sudah Kembali", await db.StrAsync("SELECT status_pinjam FROM peminjaman_berkas WHERE no_rkm_medis='RM1'"));
        Assert.Equal("P2", await db.StrAsync("SELECT nip FROM peminjaman_berkas WHERE no_rkm_medis='RM1'"));
        Assert.Equal("2026-12-03", (await db.StrAsync("SELECT CAST(tgl_kembali AS CHAR) FROM peminjaman_berkas WHERE no_rkm_medis='RM1'")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.KembalikanAsync(user, Baris("Sudah Kembali"), "P2", new DateTime(2026, 12, 4)));

        // Setelah kembali boleh dipinjam lagi; baris lama dihapus memakai petugas yang menerima.
        await svc.PinjamAsync(user, "RM1", "Poli Anak", "R1", "P1", new DateTime(2026, 12, 5));
        var lama = new Row(new Dictionary<string, object?>
        {
            ["peminjam"] = "Poli Umum", ["id_ruang"] = "R1", ["no_rkm_medis"] = "RM1", ["tgl_pinjam"] = "2026-12-01", ["nip"] = "P2", ["status_pinjam"] = "Sudah Kembali",
        });
        await svc.HapusAsync(user, lama);
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM peminjaman_berkas"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.HapusAsync(user, lama));
    }
}
