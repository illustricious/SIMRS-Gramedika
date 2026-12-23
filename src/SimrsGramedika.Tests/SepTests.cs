using System.Text.Json;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

/// <summary>SEP terhadap skema Khanza; server BPJS dipalsukan.</summary>
public partial class SepTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("SIMRS_SEP_FIXTURE_PORT") is null) Skip = "SIMRS_SEP_FIXTURE_PORT belum diatur.";
        }
    }

    private const string Ppk = "0101R001";
    private static readonly DateOnly Senin = new(2026, 12, 21);
    private static int _urut;

    private static DatabaseSettings Setelan(bool antrean = false) => new()
    {
        Host = "127.0.0.1", Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_SEP_FIXTURE_PORT")!),
        Database = "simrs_sep_fixture", User = "root",
        KhanzaProperties = new(BpjsTests.Setelan().KhanzaProperties) { ["ADDANTRIANAPIMOBILEJKN"] = antrean ? "yes" : "no" },
    };

    /// <summary>Menjawab per "METODE /awal-jalur" dan mencatat urutan permintaan. Jawaban null berarti koneksi putus.</summary>
    private sealed class Bpjs : HttpMessageHandler
    {
        public Dictionary<string, Func<string?>> Jawab { get; } = [];
        public List<(string Alamat, string Isi, string Tipe)> Permintaan { get; } = [];
        public int Jumlah(string awal) => Permintaan.Count(p => p.Alamat.StartsWith(awal, StringComparison.Ordinal));

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage m, CancellationToken ct)
        {
            var alamat = $"{m.Method} {m.RequestUri!.AbsolutePath.Replace("/vclaim-rest", "").Replace("/antreanrs", "")}";
            Permintaan.Add((alamat, await m.Content!.ReadAsStringAsync(ct), m.Content.Headers.ContentType?.ToString() ?? ""));
            var isi = Jawab.Where(j => alamat.StartsWith(j.Key, StringComparison.Ordinal)).Select(j => j.Value).FirstOrDefault()
                ?? throw new InvalidOperationException("Permintaan tak terduga: " + alamat);
            return new() { Content = new StringContent(isi() ?? throw new HttpRequestException(HttpRequestError.ResponseEnded)) };
        }
    }

    private const string Terima = """{"metaData":{"code":"200","message":"Sukses"},"response":null}""";
    private static string Tolak(string pesan, string kode = "201") => $$"""{"metaData":{"code":"{{kode}}","message":"{{pesan}}"},"response":null}""";
    private static string Terbit(string nomor) => $$$$"""{"metaData":{"code":"200"},"response":{"sep":{"noSep":"{{{{nomor}}}}"}}}""";
    private const string InsertSep = "POST /SEP/2.0/insert", Histori = "GET /monitoring/HistoriPelayanan";

    private static SepService Layanan(Bpjs server, bool antrean = false) =>
        new(Setelan(antrean), "PETUGAS 0001", new BpjsClient(Setelan(antrean), new HttpClient(server)));

    private static async Task<(Db Db, SepData Data)> PasienAsync()
    {
        var n = Interlocked.Increment(ref _urut);
        string rm = $"S{n:00000}", rawat = $"2026/12/21/{n:000000}", kartu = $"{n:0000000000000}";
        var db = await Db.OpenAsync(Setelan());
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien,no_peserta,no_ktp,no_tlp) VALUES(@p0,'PASIEN UJI',@p1,'3300000000000001','0800000000')", rm, kartu);
        await db.ExecAsync("INSERT INTO reg_periksa(no_reg,no_rawat,tgl_registrasi,kd_dokter,no_rkm_medis,kd_poli) VALUES('003',@p0,'2026-12-21','D1',@p1,'U1')", rawat, rm);
        await db.ExecAsync("INSERT IGNORE INTO penyakit(kd_penyakit,nm_penyakit) VALUES('J06.9','ISPA')");
        return (db, new()
        {
            NoRawat = rawat, NoRm = rm, Nama = "PASIEN UJI", NoKartu = kartu, TanggalLahir = "1990-01-31", JenisKelamin = "P", Peserta = "PBI",
            Nik = "3300000000000001", TanggalSep = Senin, TanggalRujukan = Senin.AddDays(-1), NoRujukan = "RUJ" + n, KodePpkRujukan = "0101P001",
            NamaPpkRujukan = "PUSKESMAS UJI", KodePpk = Ppk, NamaPpk = "RS UJI", Catatan = "uji \"kutip\"", KodeDiagnosa = "J06.9", NamaDiagnosa = "ISPA",
            KodePoli = "INT", NamaPoli = "PENYAKIT DALAM", NoTelp = "0800000000", KodeDpjp = "1234", NamaDpjp = "DOKTER UJI", Prb = "",
        });
    }

    private static string Nomor(SepData d) => $"{Ppk}1226V{d.NoKartu[^6..]}";

    [FixtureFact]
    public async Task Terbit_MengirimIsiKhanzaDanMenyimpan()
    {
        var (db, d) = await PasienAsync();
        await using var _ = db;
        var bpjs = new Bpjs { Jawab = { [InsertSep] = () => Terbit(Nomor(d)) } };
        var hasil = await Layanan(bpjs).TerbitAsync(d with { Prb = "DM", Eksekutif = true });
        Assert.Equal((Nomor(d), false), (hasil.NoSep, hasil.Internal));

        var minta = Assert.Single(bpjs.Permintaan);
        Assert.StartsWith("application/x-www-form-urlencoded", minta.Tipe);
        var t = JsonDocument.Parse(minta.Isi).RootElement.GetProperty("request").GetProperty("t_sep");
        Assert.Equal(("uji \"kutip\"", "PETUGAS00", "1", "2", ""), (t.GetProperty("catatan").GetString(), t.GetProperty("user").GetString(),
            t.GetProperty("poli").GetProperty("eksekutif").GetString(), t.GetProperty("jnsPelayanan").GetString(),
            t.GetProperty("jaminan").GetProperty("penjamin").GetProperty("tglKejadian").GetString()));
        Assert.Equal(["noKartu", "tglSep", "ppkPelayanan", "jnsPelayanan", "klsRawat", "noMR", "rujukan", "catatan", "diagAwal", "poli", "cob", "katarak",
            "jaminan", "tujuanKunj", "flagProcedure", "kdPenunjang", "assesmentPel", "skdp", "dpjpLayan", "noTelp", "user"],
            t.EnumerateObject().Select(p => p.Name));

        var r = (await db.FirstAsync("SELECT * FROM bridging_sep WHERE no_sep=@p0", Nomor(d)))!;
        Assert.Equal((d.NoRawat, "1.Ya", "0. Tidak", "2026-12-21", "PETUGAS00"), (r.S("no_rawat"), r.S("eksekutif"), r.S("cob"), r.S("tglpulang"), r.S("user")));
        Assert.Equal("DM", await db.StrAsync("SELECT prb FROM bpjs_prb WHERE no_sep=@p0", Nomor(d)));
        Assert.StartsWith("BR/2026/12/21/", await db.StrAsync("SELECT no_balasan FROM rujuk_masuk WHERE no_rawat=@p0", d.NoRawat));
        Assert.Equal(d with { Nik = "", Eksekutif = true, TanggalKkl = DateOnly.FromDateTime(DateTime.Today) }, SepService.DariBaris(r));

        // Poli yang sama pada hari yang sama ditolak tanpa menghubungi server.
        await Assert.ThrowsAsync<InvalidOperationException>(() => Layanan(bpjs).TerbitAsync(d));
        Assert.Single(bpjs.Permintaan);
    }

    [FixtureFact]
    public async Task Terbit_KoneksiPutusTetapiSepAda_TidakDikirimUlangDanBisaDiambil()
    {
        var (db, d) = await PasienAsync();
        await using var _ = db;
        var nomor = Nomor(d);
        var bpjs = new Bpjs
        {
            Jawab =
            {
                [InsertSep] = () => null,
                [Histori] = () => $$$$"""{"metaData":{"code":"200"},"response":{"histori":[{"noSep":"0909R0091226V000001","tglSep":"2026-12-21","jnsPelayanan":"2","poli":"PENYAKIT DALAM"},{"noSep":"{{{{nomor}}}}","tglSep":"2026-12-21","jnsPelayanan":"2","poli":"PENYAKIT DALAM"}]}}""",
                ["GET /SEP/"] = () => $$$$"""{"metaData":{"code":"200"},"response":{"noSep":"{{{{nomor}}}}","tglSep":"2026-12-21","jnsPelayanan":"Rawat Jalan","kelasRawat":"3","diagnosa":"ISPA","noRujukan":"RUJ","poli":"PENYAKIT DALAM","poliEksekutif":"0","catatan":"-","peserta":{"noKartu":"{{{{d.NoKartu}}}}"},"dpjp":{"kdDPJP":"0"}}}""",
            },
        };
        for (var i = 0; i < 2; i++)
        {
            var ex = await Assert.ThrowsAsync<HasilTidakPastiException>(() => Layanan(bpjs).TerbitAsync(d));
            Assert.Contains(nomor, ex.Message);
            Assert.DoesNotContain("0909R009", ex.Message);
        }
        Assert.Equal(1, bpjs.Jumlah(InsertSep));

        var ambil = await Layanan(bpjs).AmbilAsync(nomor, d);
        Assert.Equal(("J06.9", ""), (ambil.KodeDiagnosa, ambil.KodeDpjpLayan));
        await Layanan(bpjs).SimpanAmbilAsync(nomor, ambil);
        Assert.Equal(d.NoRawat, await db.StrAsync("SELECT no_rawat FROM bridging_sep WHERE no_sep=@p0", nomor));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Layanan(bpjs).SimpanAmbilAsync(nomor, ambil));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Layanan(bpjs).AmbilAsync(nomor, d with { NoKartu = "9999999999999" }));
    }

    [FixtureFact]
    public async Task Terbit_KoneksiPutusDanSepTidakAda_BolehDiulangSetelahHistoriDiperiksa()
    {
        var (db, d) = await PasienAsync();
        await using var _ = db;
        var putus = true;
        var bpjs = new Bpjs { Jawab = { [InsertSep] = () => putus ? null : Terbit(Nomor(d)), [Histori] = () => Tolak("Data tidak ada") } };
        await Assert.ThrowsAsync<HasilTidakPastiException>(() => Layanan(bpjs).TerbitAsync(d));
        putus = false;
        Assert.Equal(Nomor(d), (await Layanan(bpjs).TerbitAsync(d)).NoSep);
        Assert.Equal([InsertSep, "GET", "GET", InsertSep], bpjs.Permintaan.Select(p => p.Alamat.StartsWith("GET") ? "GET" : p.Alamat));
    }

    [FixtureFact]
    public async Task Terbit_DataDitolakDatabase_TidakDikirimKeBpjs()
    {
        var (db, d) = await PasienAsync();
        await using var _ = db;
        var bpjs = new Bpjs();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Layanan(bpjs).TerbitAsync(d with { NoSkdp = new string('9', 60) }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Layanan(bpjs).TerbitAsync(d with { NoRm = "LAIN" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Layanan(bpjs).TerbitAsync(d with { LakaLantas = "1" }));
        Assert.Empty(bpjs.Permintaan);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM bridging_sep WHERE no_kartu=@p0", d.NoKartu));
    }

    [FixtureFact]
    public async Task Terbit_NomorSudahAda_MenjadiSepInternal_LaluBisaDihapus()
    {
        var (db, d) = await PasienAsync();
        await using var _ = db;
        var bpjs = new Bpjs { Jawab = { [InsertSep] = () => Terbit(Nomor(d)), ["DELETE /SEP/Internal/delete"] = () => Terima } };
        await Layanan(bpjs).TerbitAsync(d);
        Assert.True((await Layanan(bpjs).TerbitAsync(d with { KodePoli = "BED", NamaPoli = "BEDAH", NoSkdp = "K1" })).Internal);
        var r = Assert.Single(await Layanan(bpjs).DaftarAsync(true, Senin, Senin, d.NoRawat));
        Assert.Equal("BEDAH", r.S("nmpolitujuan"));
        await Layanan(bpjs).HapusInternalAsync(r.S("no_sep"), r.S("noskdp"), r.S("tglrujukan"), r.S("kdpolitujuan"));
        Assert.Empty(await Layanan(bpjs).DaftarAsync(true, Senin, Senin, d.NoRawat));
        Assert.Single(await Layanan(bpjs).DaftarAsync(false, Senin, Senin, d.NoRawat, "2", rujukSama: false));
    }

    [FixtureFact]
    public async Task UbahPulangHapus_LokalHanyaBerubahBilaBpjsMenerima()
    {
        var (db, d) = await PasienAsync();
        await using var _ = db;
        string? jawab = Tolak("ditolak");
        var bpjs = new Bpjs { Jawab = { [InsertSep] = () => Terbit(Nomor(d)), ["PUT "] = () => jawab, ["DELETE /SEP/2.0/delete"] = () => jawab } };
        var s = Layanan(bpjs);
        var ranap = d with { Jenis = "1", KodePoli = "", NamaPoli = "" };
        var no = (await s.TerbitAsync(ranap)).NoSep;
        var ubah = ranap with { Catatan = "BARU", NaikKelas = "2", Pembiayaan = "1", Katarak = true };
        var pulang = new SepPulang("4", new DateTime(2026, 12, 23, 10, 5, 0), "SK-1", new DateOnly(2026, 12, 23), "");
        async Task<string> IsiAsync() => string.Join('|', (await db.QueryAsync("SELECT catatan,klsnaik,katarak,CAST(tglpulang AS CHAR) AS plg FROM bridging_sep WHERE no_sep=@p0", no))
            .Select(r => $"{r.S("catatan")}/{r.S("klsnaik")}/{r.S("katarak")}/{r.S("plg")}"));
        var awal = await IsiAsync();
        Assert.EndsWith("/0000-00-00 00:00:00", awal);

        foreach (var (isi, jenis) in new[] { (Tolak("ditolak"), typeof(BpjsException)), (null, typeof(HasilTidakPastiException)), ("<html>", typeof(HasilTidakPastiException)) })
        {
            jawab = isi;
            await Assert.ThrowsAsync(jenis, () => s.UbahAsync(no, ubah));
            await Assert.ThrowsAsync(jenis, () => s.PulangAsync(no, pulang));
            await Assert.ThrowsAsync(jenis, () => s.HapusAsync(no));
            Assert.Equal(awal, await IsiAsync());
        }
        jawab = Terima;
        await s.UbahAsync(no, ubah);
        await s.PulangAsync(no, pulang);
        Assert.Equal("BARU/2/1.Ya/2026-12-23 10:05:00", await IsiAsync());
        var t = JsonDocument.Parse(bpjs.Permintaan[^1].Isi).RootElement.GetProperty("request").GetProperty("t_sep");
        Assert.Equal(("4", "SK-1", "2026-12-23"), (t.GetProperty("statusPulang").GetString(), t.GetProperty("noSuratMeninggal").GetString(), t.GetProperty("tglMeninggal").GetString()));
        await s.HapusAsync(no);
        Assert.Equal("", await IsiAsync());
    }

    [FixtureFact]
    public async Task Antrean_DikirimSebelumSepDanGagalnyaMenahanSep()
    {
        var (db, d) = await PasienAsync();
        await using var _ = db;
        var antrean = Tolak("rujukan tidak valid");
        var bpjs = new Bpjs { Jawab = { [InsertSep] = () => Terbit(Nomor(d)), ["POST /antrean/add"] = () => antrean } };
        var s = Layanan(bpjs, antrean: true);
        await db.ExecAsync("DELETE FROM jadwal");
        Assert.Contains("Jadwal dokter", (await Assert.ThrowsAsync<InvalidOperationException>(() => s.TerbitAsync(d))).Message);
        Assert.Empty(bpjs.Permintaan);

        await db.ExecAsync("INSERT INTO jadwal(kd_dokter,hari_kerja,jam_mulai,jam_selesai,kd_poli,kuota) VALUES('D1','SENIN','08:00:00','12:00:00','U1',20)");
        // Rujukan dan surat kontrol sama-sama ditolak: SEP tidak dikirim.
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.TerbitAsync(d with { NoSkdp = "K-1" }));
        Assert.Equal((2, 0), (bpjs.Jumlah("POST /antrean/add"), bpjs.Jumlah(InsertSep)));

        antrean = """{"metadata":{"code":200,"message":"Ok"}}""";
        Assert.Equal("", (await s.TerbitAsync(d)).Catatan);
        var a = JsonDocument.Parse(bpjs.Permintaan[^2].Isi).RootElement;
        Assert.Equal((d.NoRawat, "08:00-12:00", 1, 3, 17, 1234), (a.GetProperty("kodebooking").GetString(), a.GetProperty("jampraktek").GetString(),
            a.GetProperty("jeniskunjungan").GetInt32(), a.GetProperty("angkaantrean").GetInt32(), a.GetProperty("sisakuotajkn").GetInt32(), a.GetProperty("kodedokter").GetInt32()));
        Assert.Equal(new DateTimeOffset(new DateTime(2026, 12, 21, 8, 15, 0, DateTimeKind.Local)).ToUnixTimeMilliseconds(), a.GetProperty("estimasidilayani").GetInt64());
    }

    [FixtureFact]
    public async Task MuatKunjungan_MengisiMappingDanMenolakPesertaTidakAktif()
    {
        var (db, d) = await PasienAsync();
        await using var _ = db;
        await db.ExecAsync("REPLACE INTO maping_poli_bpjs VALUES('U1','INT','PENYAKIT DALAM')");
        await db.ExecAsync("REPLACE INTO maping_dokter_dpjpvclaim VALUES('D1','1234','DOKTER UJI')");
        await db.ExecAsync("REPLACE INTO setting(nama_instansi,kontak,email,aktifkan,kode_ppk,logo) VALUES('RS UJI','','','Yes','0101R001','')");
        var status = "AKTIF";
        var bpjs = new Bpjs
        {
            Jawab = { ["GET /Peserta/nokartu/"] = () => $$$$$"""{"metaData":{"code":"200"},"response":{"peserta":{"nama":"PASIEN UJI","nik":null,"sex":"P","tglLahir":"1990-01-31","hakKelas":{"kode":"2"},"statusPeserta":{"keterangan":"{{{{{status}}}}}"},"provUmum":{"kdProvider":"0101P001","nmProvider":"PUSKESMAS"},"mr":{"noTelepon":null}}}}""" },
        };
        var ralan = await Layanan(bpjs).MuatKunjunganAsync(d.NoRawat, false);
        Assert.Equal(("INT", "1234", Ppk, "2", "3300000000000001", "0800000000"),
            (ralan.KodePoli, ralan.KodeDpjp, ralan.KodePpk, ralan.Kelas, ralan.Nik, ralan.NoTelp));
        var ranap = await Layanan(bpjs).MuatKunjunganAsync(d.NoRawat, true);
        Assert.Equal(("1", "", ""), (ranap.Jenis, ranap.KodePoli, ranap.KodeDpjp));
        status = "TIDAK AKTIF";
        await Assert.ThrowsAsync<InvalidOperationException>(() => Layanan(bpjs).MuatKunjunganAsync(d.NoRawat, false));
    }

    [Theory]
    [InlineData("0", "", "", "", "1", "", 1)]
    [InlineData("0", "", "", "", "2", "K", 3)]
    [InlineData("0", "", "", "", "2", "", 4)]
    [InlineData("0", "", "", "4", "1", "", 2)]
    [InlineData("2", "1", "10", "5", "1", "K", 3)]
    [InlineData("1", "1", "10", "", "1", "", 2)]
    public void JenisKunjungan_SamaDenganKhanza(string tujuan, string flag, string penunjang, string asesmen, string asal, string skdp, int harapan) =>
        Assert.Equal(harapan, SepService.JenisKunjungan(new() { TujuanKunjungan = tujuan, FlagProsedur = flag, Penunjang = penunjang, Asesmen = asesmen, AsalRujukan = asal, NoSkdp = skdp }));
}
