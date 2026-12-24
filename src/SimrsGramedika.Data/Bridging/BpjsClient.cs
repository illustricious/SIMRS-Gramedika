using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using SimrsGramedika.Config;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Layanan BPJS dengan pasangan kredensial masing-masing di database.xml Khanza.</summary>
public enum LayananBpjs { VClaim, MobileJkn, Aplicare, ICare, Apotek, PCare, Fktp, SmartClaim }

/// <summary>Kredensial milik rumah sakit dari BPJS. Jangan ditulis ke log atau pesan galat.</summary>
public sealed class KredensialBpjs
{
    public required Uri Alamat { get; init; }
    public required string ConsId { get; init; }
    public required string SecretKey { get; init; }
    public required string UserKey { get; init; }

    public static KredensialBpjs Baca(DatabaseSettings settings, LayananBpjs layanan)
    {
        var akhiran = layanan switch
        {
            LayananBpjs.VClaim => "APIBPJS", LayananBpjs.MobileJkn => "APIMOBILEJKN", LayananBpjs.ICare => "APIICARE",
            LayananBpjs.Apotek => "APIAPOTEKBPJS", LayananBpjs.SmartClaim => "APISMARTCLAIM", LayananBpjs.PCare => "APIPCARE", LayananBpjs.Fktp => "MOBILEJKNFKTP",
            _ => "APIAPLICARE",
        };
        var kosong = new List<string>();
        string Nilai(string kunci)
        {
            var v = settings.KhanzaProperties.GetValueOrDefault(kunci, "").Trim();
            if (v.Length == 0) kosong.Add(kunci);
            return v;
        }
        // Kunci FKTP di database.xml tidak memakai awalan API.
        string url = Nilai("URL" + akhiran), id = Nilai("CONSID" + akhiran),
            rahasia = Nilai("SECRETKEY" + akhiran), user = Nilai("USERKEY" + akhiran);
        if (kosong.Count > 0)
            throw new InvalidOperationException($"Kredensial BPJS belum lengkap: {string.Join(", ", kosong)}. " +
                "Impor database.xml Khanza rumah sakit lewat Pengaturan Koneksi di layar login.");
        return new() { Alamat = Integrasi.Alamat(url, "URL" + akhiran), ConsId = id, SecretKey = rahasia, UserKey = user };
    }
}

/// <summary>Penolakan dari server BPJS (metaData.code selain sukses).</summary>
public sealed class BpjsException(string kode, string pesan) : Exception(pesan)
{
    public string Kode { get; } = kode;
}

/// <summary>
/// Permintaan yang mengubah data mungkin sudah diterima server walau jawabannya tidak sampai.
/// Pemanggil wajib memeriksa keadaan di server sebelum mengirim ulang.
/// </summary>
public sealed class HasilTidakPastiException(string pesan) : InvalidOperationException(pesan);

/// <summary>Tanda tangan, dekripsi, dan panggilan ke web service BPJS, mengikuti ApiBPJS dan ApiMobileJKN Khanza.</summary>
public sealed class BpjsClient(DatabaseSettings settings, HttpClient? http = null, TimeProvider? jam = null)
{
    private readonly HttpClient _http = http ?? Integrasi.Http;
    private readonly TimeProvider _jam = jam ?? TimeProvider.System;

    public static string TandaTangan(string consId, string secretKey, string waktu) =>
        Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secretKey), Encoding.UTF8.GetBytes($"{consId}&{waktu}")));

    public static string Dekripsi(string data, string consId, string secretKey, string waktu)
    {
        var kunci = SHA256.HashData(Encoding.UTF8.GetBytes(consId + secretKey + waktu));
        try
        {
            using var aes = Aes.Create();
            aes.Key = kunci;
            return LzString.DecompressFromEncodedUriComponent(
                Encoding.UTF8.GetString(aes.DecryptCbc(Convert.FromBase64String(data), kunci.AsSpan(0, 16), PaddingMode.PKCS7)));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or InvalidDataException)
        {
            throw new InvalidDataException("Jawaban BPJS tidak dapat dibuka. Periksa Cons ID dan Secret Key.");
        }
    }

    /// <param name="jalur">Jalur relatif yang nilainya sudah di-escape, misalnya /referensi/propinsi.</param>
    public Task<JsonElement> GetAsync(LayananBpjs layanan, string jalur, CancellationToken ct = default) =>
        PanggilAsync(HttpMethod.Get, layanan, jalur, null, ct);

    /// <summary>POST, PUT, atau DELETE dengan isi JSON. Melempar <see cref="HasilTidakPastiException"/> bila hasilnya tidak diketahui.</summary>
    public Task<JsonElement> KirimAsync(HttpMethod cara, LayananBpjs layanan, string jalur, JsonObject isi) =>
        PanggilAsync(cara, layanan, jalur, isi, CancellationToken.None);

    private async Task<JsonElement> PanggilAsync(HttpMethod cara, LayananBpjs layanan, string jalur, JsonObject? kirim, CancellationToken ct)
    {
        var k = KredensialBpjs.Baca(settings, layanan);
        var waktu = _jam.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        using var minta = new HttpRequestMessage(cara, k.Alamat.AbsoluteUri.TrimEnd('/') + jalur);
        minta.Headers.TryAddWithoutValidation("X-Cons-ID", k.ConsId);
        minta.Headers.TryAddWithoutValidation("X-Timestamp", waktu);
        minta.Headers.TryAddWithoutValidation("X-Signature", TandaTangan(k.ConsId, k.SecretKey, waktu));
        minta.Headers.TryAddWithoutValidation("user_key", k.UserKey);
        // PCare dan antrean FKTP juga meminta akun aplikasi faskes (kode aplikasi 095).
        if (layanan is LayananBpjs.PCare or LayananBpjs.Fktp)
        {
            var akun = layanan == LayananBpjs.PCare ? "PCARE" : "MOBILEJKNFKTP";
            var user = settings.KhanzaProperties.GetValueOrDefault("USER" + akun, "");
            var pass = settings.KhanzaProperties.GetValueOrDefault("PASS" + akun, "");
            if (user.Length == 0 || pass.Length == 0) throw new InvalidOperationException($"Kredensial BPJS belum lengkap: USER{akun}, PASS{akun}.");
            minta.Headers.TryAddWithoutValidation("X-Authorization", "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{pass}:095")));
        }
        // GET tanpa isi, tetapi Khanza selalu menyertakan Content-Type dan sebagian gateway memeriksanya.
        minta.Content = new ByteArrayContent(kirim is null ? [] : Encoding.UTF8.GetBytes(kirim.ToJsonString(JsonApaAdanya)));
        // VClaim meminta tipe form walau isinya JSON, sama dengan yang dikirim Khanza.
        minta.Content.Headers.TryAddWithoutValidation("Content-Type",
            kirim is null ? "application/json" : layanan switch
            {
                LayananBpjs.VClaim or LayananBpjs.Apotek => "application/x-www-form-urlencoded",
                LayananBpjs.PCare => "text/plain", _ => "application/json",
            });

        using var akar = await Integrasi.KirimAsync(_http, minta, "BPJS", ct);
        var meta = akar.RootElement.Isi("metaData");
        var kode = meta.Isi("code").Teks();
        if (kode.Length == 0 && kirim is not null) throw new HasilTidakPastiException("Jawaban BPJS tidak memuat kode hasil.");
        // Referensi Mobile JKN dan Aplicare memakai kode 1 untuk sukses, layanan lain 200.
        // PCare menjawab 201 untuk data yang berhasil dibuat.
        if (kode != "200" && !(layanan != LayananBpjs.VClaim && kode == "1") && !(layanan == LayananBpjs.PCare && kirim is not null && kode == "201"))
            throw new BpjsException(kode, meta.Isi("message").Teks() is { Length: > 0 } pesan ? pesan : $"BPJS menolak permintaan (kode {kode}).");
        var isi = akar.RootElement.Isi("response");
        if (isi.ValueKind != JsonValueKind.String) return isi.ValueKind == JsonValueKind.Undefined ? default : isi.Clone();
        if (isi.GetString() is not { Length: > 0 } sandi) return default;
        try
        {
            using var jelas = JsonDocument.Parse(Dekripsi(sandi, k.ConsId, k.SecretKey, waktu));
            return jelas.RootElement.Clone();
        }
        // Perubahan sudah diterima (kode sukses); isi jawaban yang tidak terbaca ditangani pemanggil.
        catch (Exception ex) when (kirim is not null && ex is InvalidDataException or JsonException) { return default; }
    }

    private static readonly JsonSerializerOptions JsonApaAdanya = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}

/// <summary>Bagian bersama panggilan ke layanan luar.</summary>
internal static class Integrasi
{
    // Sertifikat TLS diperiksa. Khanza menerima sertifikat apa pun, sehingga kredensial bisa disadap.
    public static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    }) { Timeout = TimeSpan.FromSeconds(30) };

    public static Uri Alamat(string nilai, string kunci) =>
        Uri.TryCreate(nilai, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? uri : throw new InvalidOperationException($"{kunci} di pengaturan koneksi bukan alamat web yang valid.");

    /// <summary>Pesan galat tidak memuat alamat atau isi permintaan karena berisi NIK dan kredensial.</summary>
    public static async Task<JsonDocument> KirimAsync(HttpClient http, HttpRequestMessage minta, string nama, CancellationToken ct)
    {
        var mengubah = minta.Method != HttpMethod.Get;
        // Layanan yang perubahannya tidak boleh diulang tanpa diperiksa dulu.
        var tulis = nama is "BPJS" or "Sisrute" or "SIRANAP";
        try
        {
            using var jawab = await http.SendAsync(minta, ct);
            var teks = await jawab.Content.ReadAsStringAsync(ct);
            try { return JsonDocument.Parse(teks); }
            catch (JsonException) when (mengubah && tulis)
            {
                throw new HasilTidakPastiException($"Server {nama} memberi jawaban yang tidak dikenal (HTTP {(int)jawab.StatusCode}).");
            }
            catch (JsonException) { throw new InvalidDataException($"Server {nama} memberi jawaban yang tidak dikenal (HTTP {(int)jawab.StatusCode})."); }
        }
        catch (HttpRequestException ex) when (ex.HttpRequestError == HttpRequestError.SecureConnectionError)
        {
            throw new InvalidOperationException($"Sertifikat keamanan server {nama} tidak dapat dipercaya. Periksa alamat dan tanggal komputer.");
        }
        // Gagal sebelum tersambung berarti permintaan pasti belum sampai.
        catch (HttpRequestException ex) when (mengubah && tulis && ex.HttpRequestError is not
            (HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError or HttpRequestError.ProxyTunnelError))
        {
            throw new HasilTidakPastiException($"Koneksi ke server {nama} terputus saat menunggu jawaban.");
        }
        catch (HttpRequestException) { throw new InvalidOperationException($"Koneksi ke server {nama} terputus."); }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            var pesan = $"Server {nama} tidak menjawab dalam {http.Timeout.TotalSeconds:0} detik.";
            throw mengubah && tulis ? new HasilTidakPastiException(pesan) : new InvalidOperationException(pesan);
        }
    }

    /// <summary>Properti JSON tanpa membedakan huruf besar-kecil (BPJS memakai metaData dan metadata).</summary>
    public static JsonElement Isi(this JsonElement e, string nama)
    {
        if (e.ValueKind != JsonValueKind.Object) return default;
        if (e.TryGetProperty(nama, out var tepat)) return tepat;
        foreach (var p in e.EnumerateObject())
            if (p.Name.Equals(nama, StringComparison.OrdinalIgnoreCase)) return p.Value;
        return default;
    }

    public static JsonElement Jalur(this JsonElement e, string jalur) =>
        jalur.Length == 0 ? e : jalur.Split('.').Aggregate(e, (kini, nama) => kini.Isi(nama));

    public static string Teks(this JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => e.GetString() ?? "",
        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => e.GetRawText(),
        _ => "",
    };
}
