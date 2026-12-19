using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class AntreanTandaTanganFormTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_RM_TTD_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_rm_ttd_fixture.";
        }
    }

    [FixtureFact]
    public async Task MenggantiAntrean_HanyaBuktiCatatanTerpilihDihapus()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_rm_ttd_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_RM_TTD_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        var forms = FormKlinisKatalog.Semua.Where(AntreanTandaTanganForm.Mendukung).ToArray();
        Assert.Equal(4, forms.Length);
        var user = new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string>(forms.Select(f => f.Izin)) };
        var service = new AntreanTandaTanganForm(settings, user);
        var waktu = new DateTime(2026, 1, 2, 9, 30, 0);
        var tabel = new (string Form, string Antrean, string Bukti, string? KolomWaktu)[]
        {
            ("pelaksanaan_informasi_edukasi", "antripelaksanaanedukasi", "bukti_pelaksanaan_informasi_edukasi", "tanggal"),
            ("pengkajian_restrain", "antripengkajianrestrain", "pengkajian_restrain_yang_menyetujui", null),
            ("perencanaan_pemulangan", "antripemulangan", "bukti_perencanaan_pemulangan_saksikeluarga", null),
            ("transfer_pasien_antar_ruang", "antripersetujuantransferantarruang", "bukti_persetujuan_transfer_pasien_antar_ruang", "tanggal_masuk"),
        };
        foreach (var (nama, antrean, bukti, kolomWaktu) in tabel)
        {
            var form = forms.Single(f => f.Tabel == nama);
            foreach (var rawat in new[] { "R1", "R2" })
            {
                if (kolomWaktu is null)
                {
                    await db.ExecAsync($"INSERT INTO `{nama}`(no_rawat) VALUES(@p0)", rawat);
                    await db.ExecAsync($"INSERT INTO `{bukti}`(no_rawat) VALUES(@p0)", rawat);
                }
                else
                {
                    await db.ExecAsync($"INSERT INTO `{nama}`(no_rawat,`{kolomWaktu}`) VALUES(@p0,@p1)", rawat, waktu);
                    await db.ExecAsync($"INSERT INTO `{bukti}`(no_rawat,`{kolomWaktu}`) VALUES(@p0,@p1)", rawat, waktu);
                }
            }

            await service.KirimAsync(form, "R2", waktu);
            await service.KirimAsync(form, "R1", waktu);

            Assert.Equal("R1", await db.ScalarAsync($"SELECT no_rawat FROM `{antrean}`"));
            Assert.Equal(0, await db.CountAsync($"SELECT COUNT(*) FROM `{bukti}`"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.KirimAsync(form, "TIDAKADA", waktu));
        }
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            new AntreanTandaTanganForm(settings, new AuthenticatedUser()).KirimAsync(forms[0], "R1", waktu));
    }
}
