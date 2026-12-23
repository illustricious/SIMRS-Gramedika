using System.Net;
using System.Text;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.Tests;

public class BpjsTests
{
    private const string Cons = "12345", Rahasia = "rahasia-sintetis", Waktu = "1766448000";

    // Dihasilkan oleh ApiBPJSLZString dan ApiBPJSEnc Khanza (Java) dari teks sintetis dengan kredensial di atas.
    private const string SandiPeserta = "g5v+2OKQ8sTjZWW8ws5y+AeDtdj/COiYUvjar7h6p7MPTPnykf3wD8DBbeB6gL3rD0yeNEfell811p6q6kxwdjNvkLJ3gc9UXKznvvneqlGzxoT3C07gC6SLnytrqUX5";
    private const string SandiDaftar = "81EtDzJM2XBAu7D1NbAwGIHnql3K8jJWo1s4gZ78gUXtkhyYkiWx6AlnGBNs5Jdx6IYsn/O5OG7oIhJNayfMMVYgExK4guWCSruxMg88erL4PdMsxorOkh7CQBn38OVAMwVKmqPTiTYh/iXlEBWkElGdFOE/Hj9uB4/mNaV/OySkDLR5D/WUryBKBjTrp8vLNX6BLlM1Aq4GH/knMjlA8RF0lJ8rgfF/KyGvneFLLrr+bSda3tlGICZYpwvPLRqWGOv5otrqoDG++WB7I8WcvMtXPqE3WCJjYcXvm99PYNxq7AOLlzZXJOdvQKyNL6A+TFC68yutTqQysHbXwf2iDaaX50IfvzHEv2vtWtfOssuM+zU6vrVKX0IZIuvaDKeYOZEWXG22T72/knAxlCFi5EwD8YICb5cZaY0jqd46ZpEL98GwuOa8xxNvH9lA5rReShQYQ+vYCi1J60QGiMEoE+575gLOFuwq4T+yRUHAEUolhzbP7HZO3S0jSdqSe/eRs/Rn/CY0fvywmg9To5m3aBcR7qCELPyTGClMw48nKqH4QuybuCbiQiVVmB83qc6gKpzabTZaqxpDvddAq7cpAliSk0w7gnhmmZV/Q/HL3SLhpTGcCUzT2vvrPDu8FRDTXDq8Juwp+8P+e06M1C2ktqdMr859b837ytk2FxIzXiBoglmSQyKswQR4jiOR/aFy6hAV+90XBXKt4ADBHgQ6/TDhKTwy8cybx6yKaGgVPtLbk+LV7VNg7Ru3rBR0WoUhZqA1uWTN2AQw/19qHzXdIn7EavAaVuf49WR01zSYhac7XSd8VbHvFgsrMAjOBZ53oODfN1RTI4jrcGObUSQUyJWTvssKSh+zWgvasRfxaD+gio5kEH+js2Q8dLtZW5GeBoiiPp6PULKfAHnqwG36GvmFEqLEB0bInBT9cYzW/ds/3OXixCN3ZtFeZy1ZHRRB";
    private const string SandiBerulang = "JsNUwpjeIgAGArBmNm3dYg==";

    internal sealed class Jam : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(long.Parse(Waktu));
    }

    internal sealed class Server(Func<HttpRequestMessage, string> jawab, HttpStatusCode kode = HttpStatusCode.OK) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Permintaan { get; } = [];
        public string Isi { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage minta, CancellationToken ct)
        {
            Permintaan.Add(minta);
            if (minta.Content is not null) Isi = await minta.Content.ReadAsStringAsync(ct);
            return new(kode) { Content = new StringContent(jawab(minta), Encoding.UTF8, "application/json") };
        }
    }

    internal static DatabaseSettings Setelan() => new()
    {
        KhanzaProperties = new(StringComparer.Ordinal)
        {
            ["URLAPIBPJS"] = "https://bpjs.example.test/vclaim-rest/", ["CONSIDAPIBPJS"] = Cons, ["SECRETKEYAPIBPJS"] = Rahasia, ["USERKEYAPIBPJS"] = "user-key-sintetis",
            ["URLAPIMOBILEJKN"] = "https://bpjs.example.test/antreanrs", ["CONSIDAPIMOBILEJKN"] = Cons, ["SECRETKEYAPIMOBILEJKN"] = Rahasia, ["USERKEYAPIMOBILEJKN"] = "user-key-jkn",
        },
    };

    private static BpjsRepository Repo(HttpMessageHandler server) => new(Setelan(), new BpjsClient(Setelan(), new HttpClient(server), new Jam()));

    [Fact]
    public void TandaTanganDanDekripsi_SamaDenganJava()
    {
        Assert.Equal("v/zxkbnpL3hEmcs8pk3e7s4QC/mXwmeUywgtvD2xgSk=", BpjsClient.TandaTangan(Cons, Rahasia, Waktu));
        Assert.Equal("""{"peserta":{"nama":"PASIEN CONTOH","nik":"3300000000000001"}}""", BpjsClient.Dekripsi(SandiPeserta, Cons, Rahasia, Waktu));
        var daftar = "{\"list\":[" + string.Join(',', Enumerable.Range(0, 40).Select(i => $"{{\"kode\":\"K{i}\",\"nama\":\"Dokter Contoh {i * 37} \u00e9\u4e2d\"}}")) + "]}";
        Assert.Equal(daftar, BpjsClient.Dekripsi(SandiDaftar, Cons, Rahasia, Waktu));
        Assert.Equal("aaaaaaaaaaaa", BpjsClient.Dekripsi(SandiBerulang, Cons, Rahasia, Waktu));
        var galat = Assert.Throws<InvalidDataException>(() => BpjsClient.Dekripsi(SandiPeserta, Cons, "kunci-salah", Waktu));
        Assert.DoesNotContain("kunci-salah", galat.Message);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("N4Ig")]
    [InlineData("****")]
    public void LzString_TerpotongDitolak(string rusak) =>
        Assert.Throws<InvalidDataException>(() => LzString.DecompressFromEncodedUriComponent(rusak));

    [Fact]
    public async Task CekNik_MengirimHeaderKhanzaDanMengisiIdentitas()
    {
        var server = new Server(_ => $$"""{"metaData":{"code":"200","message":"OK"},"response":"{{SandiPeserta}}"}""");
        var hasil = await new CekIdentitasService(Setelan(), new HttpClient(server), new Jam()).BpjsNikAsync(" 3300000000000001 ");
        Assert.Equal(("PASIEN CONTOH", "3300000000000001"), (hasil.Nama, hasil.Nik));
        var minta = Assert.Single(server.Permintaan);
        Assert.Matches("^https://bpjs\\.example\\.test/vclaim-rest/Peserta/nik/3300000000000001/tglSEP/2025-12-2[23]$", minta.RequestUri!.AbsoluteUri);
        string H(string n) => Assert.Single(minta.Headers.GetValues(n));
        Assert.Equal((Cons, Waktu, BpjsClient.TandaTangan(Cons, Rahasia, Waktu), "user-key-sintetis"),
            (H("X-Cons-ID"), H("X-Timestamp"), H("X-Signature"), H("user_key")));
    }

    [Fact]
    public async Task CekIdentitas_MenolakIsianSalahSebelumMenghubungiServer()
    {
        var server = new Server(_ => "{}");
        var cek = new CekIdentitasService(Setelan(), new HttpClient(server), new Jam());
        await Assert.ThrowsAsync<InvalidOperationException>(() => cek.BpjsNikAsync(""));
        await Assert.ThrowsAsync<InvalidOperationException>(() => cek.BpjsNikAsync("123"));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await cek.BpjsKartuAsync(" "));
        Assert.Contains("URLDUKCAPIL", (await Assert.ThrowsAsync<InvalidOperationException>(() => cek.DukcapilNikAsync("3300000000000001", "uji"))).Message);
        Assert.Contains("SECRETKEYAPIBPJS", (await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new CekIdentitasService(new DatabaseSettings(), new HttpClient(server)).BpjsNikAsync("3300000000000001"))).Message);
        Assert.Empty(server.Permintaan);
    }

    [Fact]
    public async Task Penolakan_MenampilkanPesanBpjsDanTidakMembocorkanAlamat()
    {
        var isian = new Dictionary<string, string> { ["nik"] = "3300000000000001", ["tanggal"] = "2026-12-23" };
        var spec = BpjsSpecs.Tiles["btnCekBPJSNik"];
        var tolak = await Assert.ThrowsAsync<BpjsException>(() =>
            Repo(new Server(_ => """{"metaData":{"code":"201","message":"Peserta Tidak Terdaftar"},"response":null}""")).CariAsync(spec, isian));
        Assert.Equal("Peserta Tidak Terdaftar", tolak.Message);
        var html = await Assert.ThrowsAsync<InvalidDataException>(() =>
            Repo(new Server(_ => "<html>3300000000000001</html>", HttpStatusCode.BadGateway)).CariAsync(spec, isian));
        Assert.Contains("502", html.Message);
        Assert.DoesNotContain("3300000000000001", html.Message);
    }

    [Fact]
    public async Task DuaAlamat_GabungDanKosongSebagianTidakGagal()
    {
        var spec = BpjsSpecs.Tiles["btnCekReferensiDokterDPJPBPJS"];
        var isian = new Dictionary<string, string> { ["spesialis"] = "INT/1", ["tanggal"] = "2026-12-23" };
        var server = new Server(r => r.RequestUri!.AbsoluteUri.Contains("/pelayanan/1/")
            ? """{"metaData":{"code":"201","message":"Data kosong"}}"""
            : """{"metaData":{"code":200,"message":"OK"},"response":{"list":[{"kode":"7","nama":"Dokter Uji"}]}}""");
        var baris = Assert.Single(await Repo(server).CariAsync(spec, isian));
        Assert.Equal(("7", "Dokter Uji", "Rawat Jalan"), (baris.S("kode"), baris.S("nama"), baris.S("#")));
        Assert.EndsWith("/Spesialis/INT%2F1", server.Permintaan[1].RequestUri!.AbsoluteUri);
        await Assert.ThrowsAsync<BpjsException>(() =>
            Repo(new Server(_ => """{"metaData":{"code":"201","message":"Data kosong"}}""")).CariAsync(spec, isian));
        // Galat selain "data kosong" tidak boleh ditelan menjadi hasil sebagian.
        await Assert.ThrowsAsync<BpjsException>(() => Repo(new Server(r => r.RequestUri!.AbsoluteUri.Contains("/pelayanan/1/")
            ? """{"metaData":{"code":"200"},"response":{"list":[{"kode":"7","nama":"X"}]}}"""
            : """{"metaData":{"code":"401","message":"Tidak berhak"}}""")).CariAsync(spec, isian));
    }

    [Fact]
    public async Task Hfis_MemakaiKredensialMobileJknDanKodeSatu()
    {
        var server = new Server(_ => """{"metadata":{"code":1,"message":"Ok"},"response":[{"kdpoli":"INT","nmpoli":"DALAM","kdsubspesialis":"INT","nmsubspesialis":"DALAM"}]}""");
        Assert.Equal("INT", Assert.Single(await Repo(server).CariAsync(BpjsSpecs.Tiles["btnBPJSReferensiPoliHFIS"], new Dictionary<string, string>())).S("kdpoli"));
        Assert.Equal("https://bpjs.example.test/antreanrs/ref/poli", server.Permintaan[0].RequestUri!.AbsoluteUri);
        Assert.Equal("user-key-jkn", Assert.Single(server.Permintaan[0].Headers.GetValues("user_key")));
    }

    [Fact]
    public async Task RujukanTegak_MenggabungKodeDanNama()
    {
        var server = new Server(_ => """
            {"metaData":{"code":"200"},"response":{"rujukan":{"noKunjungan":"R1","diagnosa":{"kode":"A00","nama":"Kolera"},"peserta":{"sex":"P","mr":{"noMR":null}}}}}
            """);
        var baris = await Repo(server).CariAsync(BpjsSpecs.Tiles["btnCekBPJSNomorRujukanPCare"], new Dictionary<string, string> { ["norujukan"] = "R1" });
        string N(string k) => baris.Single(b => b.S("keterangan") == k).S("nilai");
        Assert.Equal(("R1", "A00 Kolera", "Perempuan", ""), (N("No.Kunjungan"), N("Diagnosa"), N("Jenis Kelamin"), N("Nomor RM")));
    }

    [Fact]
    public void SemuaSpec_AdaDiMenuPunyaIzinDanIsianLengkap()
    {
        var tile = LegacyMenuCatalog.Tiles.SelectMany(t => t).Select(t => t.Item1).ToHashSet();
        foreach (var (key, spec) in BpjsSpecs.Tiles)
        {
            Assert.Contains(key, tile);
            Assert.False(LegacyTilePermissions.CanSeeTile(new AuthenticatedUser(), key), key);
            Assert.Equal(spec.Kolom.Length, spec.Kolom.Select(k => k.Sumber).Distinct().Count());
            foreach (var (url, _) in spec.Alamat)
            {
                var jadi = BpjsRepository.SusunJalur(url, spec.Isian.ToDictionary(i => i.Kunci, _ => "a/b?c"));
                Assert.DoesNotContain("{", jadi);
                Assert.DoesNotContain("?", jadi);
                Assert.All(spec.Isian, i => Assert.Contains(spec.Alamat, a => a.Url.Contains("{" + i.Kunci + "}")));
            }
        }
    }
}
