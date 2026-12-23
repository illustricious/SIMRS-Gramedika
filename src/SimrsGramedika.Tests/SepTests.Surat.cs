using System.Text.Json;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

/// <summary>Surat kontrol dan SPRI, memakai database dan server tiruan yang sama dengan SEP.</summary>
public partial class SepTests
{
    private const string Kontrol = "POST /RencanaKontrol/insert", KontrolPrb = "POST /RencanaKontrol/v2/Insert",
        Spri = "POST /RencanaKontrol/InsertSPRI", Daftar = "GET /RencanaKontrol/ListRencanaKontrol";

    private static SuratBpjsService LayananSurat(Bpjs server, DatabaseSettings? setelan = null) =>
        new(setelan ?? Setelan(), "PETUGAS 0001", new BpjsClient(setelan ?? Setelan(), new HttpClient(server)));

    private static string NomorSurat(SepData d, string jenis) => $"{Ppk}{jenis}{d.NoKartu[^6..]}";

    private static string Jawaban(string kunci, string nomor) => $$$"""{"metaData":{"code":"200"},"response":{"{{{kunci}}}":"{{{nomor}}}"}}""";

    /// <summary>Surat kontrol butuh SEP tersimpan.</summary>
    private static async Task<(Db Db, SepData Sep, SuratBpjs Surat)> KontrolAsync()
    {
        var (db, d) = await PasienAsync();
        await Layanan(new Bpjs { Jawab = { [InsertSep] = () => Terbit(Nomor(d)) } }).TerbitAsync(d);
        var s = await LayananSurat(new Bpjs()).MuatSepAsync(Nomor(d));
        return (db, d, s with
        {
            TanggalSurat = Senin, TanggalRencana = Senin.AddDays(30), KodeDokter = "1234", NamaDokter = "DOKTER UJI", KodePoli = "INT",
            NamaPoli = "PENYAKIT DALAM",
        });
    }

    private static JsonElement Request(string isi) => JsonDocument.Parse(isi).RootElement.GetProperty("request");

    [FixtureFact]
    public async Task SuratKontrol_SimpanGantiHapus()
    {
        var (db, d, s) = await KontrolAsync();
        await using var _ = db;
        var nomor = NomorSurat(d, "K");
        var bpjs = new Bpjs
        {
            Jawab =
            {
                [Kontrol] = () => Jawaban("noSuratKontrol", nomor), ["PUT /RencanaKontrol/v2/Update"] = () => Terima,
                ["DELETE /RencanaKontrol/Delete"] = () => Tolak("Surat sudah dipakai"),
            },
        };
        var layanan = LayananSurat(bpjs);
        Assert.Equal((nomor, ""), await layanan.SimpanAsync(s));
        var r = Request(bpjs.Permintaan[^1].Isi);
        Assert.Equal((Nomor(d), "PETUGAS00", "2027-01-20"), (r.GetProperty("noSEP").GetString(), r.GetProperty("user").GetString(),
            r.GetProperty("tglRencanaKontrol").GetString()));
        Assert.False(r.TryGetProperty("formPRB", out var _));

        var baris = Assert.Single(await layanan.DaftarAsync(false, Senin, Senin, nomor));
        var lama = SuratBpjsService.DariBaris(baris, false);
        Assert.Equal((nomor, Nomor(d), d.NoRawat, ""), (lama.NoSurat, lama.NoSep, lama.NoRawat, lama.StatusPrb));

        await layanan.UbahAsync(lama with
        {
            StatusPrb = "01. Diabetes Melitus",
            Prb = new Dictionary<string, string> { ["HBA1C"] = "6.5", ["Stroke"] = "1. Ya" },
        });
        var prb = Request(bpjs.Permintaan[^1].Isi);
        Assert.Equal((nomor, "01"), (prb.GetProperty("noSuratKontrol").GetString(), prb.GetProperty("formPRB").GetProperty("kdStatusPRB").GetString()));
        var data = prb.GetProperty("formPRB").GetProperty("data");
        Assert.Equal((6.5m, 1, JsonValueKind.Null), (data.GetProperty("HBA1C").GetDecimal(), data.GetProperty("Stroke").GetInt32(), data.GetProperty("GDP").ValueKind));
        Assert.Equal("1. Ya", await db.StrAsync("SELECT Stroke FROM bridging_surat_kontrol_bpjs WHERE no_surat=@p0", nomor));

        await Assert.ThrowsAsync<BpjsException>(() => layanan.HapusAsync(false, nomor));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM bridging_surat_kontrol_bpjs WHERE no_surat=@p0", nomor));
        bpjs.Jawab["DELETE /RencanaKontrol/Delete"] = () => Terima;
        await layanan.HapusAsync(false, nomor);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM bridging_surat_kontrol_bpjs WHERE no_surat=@p0", nomor));
    }

    [FixtureFact]
    public async Task SuratKontrol_PrbSalahTidakDikirim_DitolakTidakTersimpan()
    {
        var (db, _, s) = await KontrolAsync();
        await using var tutup = db;
        var bpjs = new Bpjs { Jawab = { [Kontrol] = () => Tolak("Poli tidak sesuai") } };
        await Assert.ThrowsAsync<InvalidOperationException>(() => LayananSurat(bpjs).SimpanAsync(
            s with { StatusPrb = "02. Hipertensi", Prb = new Dictionary<string, string> { ["LDL"] = "tinggi" } }));
        Assert.Empty(bpjs.Permintaan);
        await Assert.ThrowsAsync<BpjsException>(() => LayananSurat(bpjs).SimpanAsync(s));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM bridging_surat_kontrol_bpjs WHERE no_sep=@p0", s.NoSep));
    }

    [FixtureFact]
    public async Task Spri_KoneksiPutus_NomorDariBpjsBisaDicatat()
    {
        var (db, d) = await PasienAsync();
        await using var _ = db;
        var nomor = NomorSurat(d, "S");
        var bpjs = new Bpjs
        {
            Jawab =
            {
                [Spri] = () => null,
                [Daftar] = () => $$$$"""{"metaData":{"code":"200"},"response":{"list":[{"noSuratKontrol":"{{{{nomor}}}}","jnsKontrol":"1","tglRencanaKontrol":"2026-12-22"}]}}""",
            },
        };
        var layanan = LayananSurat(bpjs);
        var s = (await layanan.MuatKunjunganAsync(d.NoRawat)) with
        {
            TanggalSurat = Senin, TanggalRencana = Senin.AddDays(1), KodeDokter = "1234", NamaDokter = "DOKTER UJI", KodePoli = "INT",
            NamaPoli = "PENYAKIT DALAM", Diagnosa = "ISPA",
        };
        var galat = await Assert.ThrowsAsync<SuratBelumTercatatException>(() => layanan.SimpanAsync(s));
        Assert.Equal([nomor], galat.Nomor);
        Assert.Equal(d.NoKartu, Request(bpjs.Permintaan[0].Isi).GetProperty("noKartu").GetString());
        await layanan.CatatAsync(s, nomor);
        var baris = Assert.Single(await layanan.DaftarAsync(true, Senin, Senin, nomor));
        Assert.Equal((d.NoRawat, "ISPA"), (baris.S("no_rawat"), baris.S("diagnosa")));
    }

    [FixtureFact]
    public async Task SuratKontrol_JadiBooking()
    {
        var (db, d, s) = await KontrolAsync();
        await using var _ = db;
        // Booking berelasi ke dokter, poliklinik, dan cara bayar pasien.
        await db.ExecAsync("INSERT IGNORE INTO dokter(kd_dokter) VALUES('D1')");
        await db.ExecAsync("INSERT IGNORE INTO poliklinik(kd_poli) VALUES('U1')");
        await db.ExecAsync("INSERT IGNORE INTO penjab(kd_pj) VALUES('BPJ')");
        await db.ExecAsync("UPDATE pasien SET kd_pj='BPJ' WHERE no_rkm_medis=@p0", d.NoRm);
        await db.ExecAsync("INSERT IGNORE INTO maping_dokter_dpjpvclaim(kd_dokter,kd_dokter_bpjs,nm_dokter_bpjs) VALUES('D1','1234','DOKTER UJI')");
        await db.ExecAsync("INSERT IGNORE INTO maping_poli_bpjs(kd_poli_rs,kd_poli_bpjs,nm_poli_bpjs) VALUES('U1','INT','PENYAKIT DALAM')");
        var setelan = Setelan();
        setelan.KhanzaProperties["JADIKANBOOKINGSURATKONTROLAPIBPJS"] = "yes";
        var hasil = await LayananSurat(new Bpjs { Jawab = { [Kontrol] = () => Jawaban("noSuratKontrol", NomorSurat(d, "K")) } }, setelan).SimpanAsync(s);
        Assert.StartsWith("Booking registrasi nomor", hasil.Catatan);
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM booking_registrasi WHERE no_rkm_medis=@p0 AND tanggal_periksa='2027-01-20' AND kd_dokter='D1'", d.NoRm));
    }
}
