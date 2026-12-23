using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Identitas dari BPJS atau Dukcapil untuk mengisi form Pasien. Isian kosong berarti tidak diberikan server.</summary>
public sealed record IdentitasLuar
{
    public string Nama { get; init; } = "";
    public string Nik { get; init; } = "";
    public string NoKartu { get; init; } = "";
    public string Pekerjaan { get; init; } = "";
    public DateOnly? TanggalLahir { get; init; }

    /// <summary>"L", "P", atau kosong.</summary>
    public string JenisKelamin { get; init; } = "";

    public string StatusPeserta { get; init; } = "";
    public string TempatLahir { get; init; } = "";
    public string Alamat { get; init; } = "";
    public string Kelurahan { get; init; } = "";
    public string Kecamatan { get; init; } = "";
    public string Kabupaten { get; init; } = "";
    public string Propinsi { get; init; } = "";
    public string Agama { get; init; } = "";
    public string GolonganDarah { get; init; } = "";
    public string Pendidikan { get; init; } = "";
    public string StatusNikah { get; init; } = "";
    public string NamaIbu { get; init; } = "";
}

/// <summary>Cek NIK dan No. Kartu dari form Pasien (BPJSCekNIK, BPJSCekNoKartu, DUKCAPILCekNIK Khanza).</summary>
public sealed class CekIdentitasService(DatabaseSettings settings, HttpClient? http = null, TimeProvider? jam = null)
{
    private readonly BpjsClient _bpjs = new(settings, http, jam);

    public Task<IdentitasLuar> BpjsNikAsync(string nik, CancellationToken ct = default) =>
        PesertaAsync("nik", PeriksaNik(nik), ct);

    public Task<IdentitasLuar> BpjsKartuAsync(string noKartu, CancellationToken ct = default) =>
        string.IsNullOrWhiteSpace(noKartu) ? throw new InvalidOperationException("Silakan isi terlebih dahulu No. Peserta.")
            : PesertaAsync("nokartu", noKartu.Trim(), ct);

    private async Task<IdentitasLuar> PesertaAsync(string jenis, string nomor, CancellationToken ct)
    {
        var hari = (jam ?? TimeProvider.System).GetLocalNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var p = (await _bpjs.GetAsync(LayananBpjs.VClaim, $"/Peserta/{jenis}/{Uri.EscapeDataString(nomor)}/tglSEP/{hari}", ct)).Isi("peserta");
        string T(string jalur) => p.Jalur(jalur).Teks().Trim();
        if (T("nama").Length == 0) throw new InvalidOperationException("Data peserta tidak ditemukan di BPJS.");
        return new()
        {
            Nama = T("nama"), Nik = T("nik"), NoKartu = T("noKartu"), Pekerjaan = T("jenisPeserta.keterangan"),
            TanggalLahir = Tanggal(T("tglLahir")), JenisKelamin = Kelamin(T("sex")), StatusPeserta = T("statusPeserta.keterangan"),
        };
    }

    public async Task<IdentitasLuar> DukcapilNikAsync(string nik, string kodeUser, CancellationToken ct = default)
    {
        nik = PeriksaNik(nik);
        string N(string kunci) => settings.KhanzaProperties.GetValueOrDefault(kunci, "").Trim();
        var kosong = new[] { "URLDUKCAPIL", "USERDUKCAPIL", "PASSDUKCAPIL", "IPUSERDUKCAPIL" }.Where(k => N(k).Length == 0).ToArray();
        if (kosong.Length > 0)
            throw new InvalidOperationException($"Kredensial Dukcapil belum lengkap: {string.Join(", ", kosong)}. " +
                "Impor database.xml Khanza rumah sakit lewat Pengaturan Koneksi di layar login.");

        using var minta = new HttpRequestMessage(HttpMethod.Post, Integrasi.Alamat(N("URLDUKCAPIL"), "URLDUKCAPIL"))
        {
            Content = JsonContent.Create(new Dictionary<string, string>
            {
                ["nik"] = nik, ["user_id"] = N("USERDUKCAPIL"), ["password"] = N("PASSDUKCAPIL"), ["IP_USER"] = N("IPUSERDUKCAPIL"),
            }),
        };
        minta.Headers.Accept.ParseAdd("application/json");
        using var jawab = await Integrasi.KirimAsync(http ?? Integrasi.Http, minta, "Dukcapil", ct);
        var isi = jawab.RootElement.Isi("content");
        var d = isi.ValueKind == JsonValueKind.Array ? isi.EnumerateArray().FirstOrDefault() : isi;
        string T(string nama) => d.Isi(nama).Teks().Trim();
        if (T("NAMA_LGKP").Length == 0)
            throw new InvalidOperationException(T("RESPON") is { Length: > 0 } pesan ? $"Dukcapil: {pesan}" : "Data Dukcapil tidak ditemukan.");

        await using (var db = await Db.OpenAsync(settings, ct))
            await db.ExecAsync("INSERT IGNORE INTO log_dukcapil_aceh (no_ktp,tanggal,user) VALUES (@p0,NOW(),@p1)", nik, kodeUser);

        return new()
        {
            Nama = T("NAMA_LGKP"), Nik = nik, Pekerjaan = T("JENIS_PKRJN"), TanggalLahir = Tanggal(T("TGL_LHR")),
            JenisKelamin = Kelamin(T("JENIS_KLMIN")), TempatLahir = T("TMPT_LHR"),
            Alamat = $"{T("ALAMAT")} RT {T("NO_RT")} RW {T("NO_RW")}".Trim(),
            Kelurahan = T("KEL_NAME"), Kecamatan = T("KEC_NAME"), Kabupaten = T("KAB_NAME"), Propinsi = T("PROP_NAME"),
            Agama = T("AGAMA"), GolonganDarah = T("GOL_DARAH"), Pendidikan = T("PDDK_AKH"),
            StatusNikah = T("STATUS_KAWIN").ToUpperInvariant().Replace("KAWIN", "MENIKAH"), NamaIbu = T("NAMA_LGKP_IBU"),
        };
    }

    private static string PeriksaNik(string nik)
    {
        nik = nik.Trim();
        if (nik.Length == 0) throw new InvalidOperationException("Silakan isi terlebih dahulu NIK/No. KTP.");
        return nik.Length == 16 && nik.All(char.IsAsciiDigit) ? nik : throw new InvalidOperationException("NIK harus 16 angka.");
    }

    private static DateOnly? Tanggal(string v) =>
        DateOnly.TryParseExact(v, ["yyyy-MM-dd", "dd-MM-yyyy", "dd/MM/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;

    private static string Kelamin(string v) => v.ToUpperInvariant() switch
    {
        "L" or "LAKI-LAKI" or "LAKI - LAKI" => "L", "P" or "PEREMPUAN" => "P", _ => "",
    };
}
