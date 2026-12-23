using SimrsGramedika.Config;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

/// <summary>Bagian bridging yang membaca atau menulis database rumah sakit; server luar dipalsukan.</summary>
public class BpjsLokalTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("SIMRS_BPJS_FIXTURE_PORT") is null) Skip = "SIMRS_BPJS_FIXTURE_PORT belum diatur.";
        }
    }

    private static DatabaseSettings Setelan() => new()
    {
        Host = "127.0.0.1", Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_BPJS_FIXTURE_PORT")!),
        Database = "simrs_bpjs_fixture", User = "root",
        KhanzaProperties = new(BpjsTests.Setelan().KhanzaProperties)
        {
            ["URLDUKCAPIL"] = "http://dukcapil.example.test/cek", ["USERDUKCAPIL"] = "uji", ["PASSDUKCAPIL"] = "sandi-sintetis", ["IPUSERDUKCAPIL"] = "192.0.2.1",
        },
    };

    [FixtureFact]
    public async Task TanggalRujukan_MencocokkanPasienDanSepLokal()
    {
        await using var db = await Db.OpenAsync(Setelan());
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien,no_peserta) VALUES('B00001','Pasien Uji','0000000000001')");
        await db.ExecAsync("INSERT INTO bridging_sep(no_sep,no_rujukan) VALUES('SEP-UJI-1','RUJ-1')");
        var server = new BpjsTests.Server(r => r.RequestUri!.AbsoluteUri.Contains("/RS/")
            ? """{"metaData":{"code":"200"},"response":{"rujukan":[{"noKunjungan":"RUJ-2","peserta":{"noKartu":"0000000000002"}}]}}"""
            : """{"metaData":{"code":"200"},"response":{"rujukan":[{"noKunjungan":"RUJ-1","peserta":{"noKartu":"0000000000001"}}]}}""");
        var baris = await new BpjsRepository(Setelan(), new BpjsClient(Setelan(), new HttpClient(server)))
            .CariAsync(BpjsSpecs.Tiles["btnCekBPJSTanggalRujukan"], new Dictionary<string, string> { ["tanggal"] = "2026-12-23" });
        Assert.Equal([("PCare", "B00001", "Lama", "SEP-UJI-1"), ("RS", "", "Baru", "")],
            baris.Select(b => (b.S("#"), b.S("no_rkm_medis"), b.S("status_pasien"), b.S("no_sep"))));
    }

    [FixtureFact]
    public async Task Dukcapil_MengisiIdentitasDanMencatatAkses()
    {
        await using var db = await Db.OpenAsync(Setelan());
        var server = new BpjsTests.Server(_ => """
            {"content":[{"NAMA_LGKP":"WARGA UJI","TGL_LHR":"1990-01-31","JENIS_KLMIN":"Perempuan","ALAMAT":"JL CONTOH","NO_RT":1,"NO_RW":2,"STATUS_KAWIN":"BELUM KAWIN","KEL_NAME":"DESA"}]}
            """);
        var hasil = await new CekIdentitasService(Setelan(), new HttpClient(server)).DukcapilNikAsync("3300000000000009", "petugas-uji");
        Assert.Equal(("WARGA UJI", new DateOnly(1990, 1, 31), "P", "JL CONTOH RT 1 RW 2", "BELUM MENIKAH"),
            (hasil.Nama, hasil.TanggalLahir, hasil.JenisKelamin, hasil.Alamat, hasil.StatusNikah));
        Assert.Contains("\"user_id\":\"uji\"", server.Isi);
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM log_dukcapil_aceh WHERE no_ktp='3300000000000009' AND user='petugas-uji'"));

        var gagal = new BpjsTests.Server(_ => """{"content":[{"RESPON":"Kuota Akses Hari ini telah Habis"}]}""");
        Assert.Contains("Kuota", (await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new CekIdentitasService(Setelan(), new HttpClient(gagal)).DukcapilNikAsync("3300000000000008", "petugas-uji"))).Message);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM log_dukcapil_aceh WHERE no_ktp='3300000000000008'"));
    }
}
