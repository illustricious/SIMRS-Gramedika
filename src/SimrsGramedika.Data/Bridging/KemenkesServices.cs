using System.Globalization;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Panggilan ke Sisrute dan SIRANAP Kemenkes, mengikuti ApiKemenkesSisrute dan ApiKemenkesSirs Khanza.</summary>
public sealed class KemenkesClient(DatabaseSettings settings, HttpClient? http = null, TimeProvider? jam = null)
{
    private readonly HttpClient _http = http ?? Integrasi.Http;
    private readonly TimeProvider _jam = jam ?? TimeProvider.System;

    private string Nilai(string kunci) => settings.KhanzaProperties.GetValueOrDefault(kunci, "").Trim() is { Length: > 0 } v ? v
        : throw new InvalidOperationException($"Kredensial Kemenkes belum lengkap: {kunci}. Impor database.xml Khanza lewat Pengaturan Koneksi di layar login.");

    private static string Md5(string teks) => Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(teks)));

    private HttpRequestMessage Minta(HttpMethod cara, string kunciUrl, string jalur) =>
        new(cara, Integrasi.Alamat(Nilai(kunciUrl), kunciUrl).AbsoluteUri.TrimEnd('/') + jalur);

    /// <summary>Jawaban lengkap Sisrute (status, detail, data). Status selain 200 dilempar sebagai penolakan.</summary>
    public async Task<JsonElement> SisruteAsync(HttpMethod cara, string jalur, JsonObject? isi = null)
    {
        string id = Nilai("IDSISRUTE"), sandi = Nilai("PASSSISRUTE");
        var waktu = _jam.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        using var minta = Minta(cara, "URLAPISISRUTE", jalur);
        minta.Headers.TryAddWithoutValidation("X-cons-id", id);
        minta.Headers.TryAddWithoutValidation("X-Timestamp", waktu);
        minta.Headers.TryAddWithoutValidation("X-signature", BpjsClient.TandaTangan(id, Md5(sandi), waktu));
        minta.Content = new ByteArrayContent(isi is null ? [] : Encoding.UTF8.GetBytes(isi.ToJsonString()));
        minta.Content.Headers.TryAddWithoutValidation("Content-Type", "application/json");
        using var akar = await Integrasi.KirimAsync(_http, minta, "Sisrute", CancellationToken.None);
        var status = akar.RootElement.Isi("status").Teks();
        if (status != "200")
            throw new InvalidOperationException(akar.RootElement.Isi("detail").Teks() is { Length: > 0 } pesan
                ? "Sisrute: " + pesan : $"Sisrute menolak permintaan (status {status}).");
        return akar.RootElement.Clone();
    }

    /// <summary>Kirim ke SIRANAP. Diterima hanya bila deskripsinya memuat "berhasil", sama dengan Khanza.</summary>
    public async Task SiranapAsync(string jalur, string? xml)
    {
        string id = Nilai("IDSIRS"), sandi = Nilai("PASSSIRS");
        using var minta = Minta(HttpMethod.Post, "URLAPISIRS", jalur.Replace("{rs}", Uri.EscapeDataString(id)));
        minta.Headers.TryAddWithoutValidation("X-rs-id", id);
        minta.Headers.TryAddWithoutValidation("X-pass", Md5(sandi));
        minta.Content = new ByteArrayContent(xml is null ? [] : Encoding.UTF8.GetBytes(xml));
        minta.Content.Headers.TryAddWithoutValidation("Content-Type", "application/xml; charset=ISO-8859-1");
        using var akar = await Integrasi.KirimAsync(_http, minta, "SIRANAP", CancellationToken.None);
        var pesan = akar.RootElement.Isi("deskripsi").Teks();
        if (!pesan.Contains("berhasil", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(pesan.Length > 0 ? "SIRANAP: " + pesan : "SIRANAP tidak mengonfirmasi data diterima.");
    }
}

public sealed record KamarSiranap(string Ruang, string KelasRuang, string KdBangsal, string Kelas,
    int Kapasitas, int Tersedia, int Pria, int Wanita, int Menunggu);

/// <summary>Ketersediaan Kamar SIRANAP.</summary>
public sealed class SiranapService(DatabaseSettings settings, HttpClient? http = null)
{
    public static readonly string[] Ruang =
    [
        "0000 Umum", "0001 Anak", "0002 Anak (Luka Bakar)", "0003 Penyakit Dalam", "0004 Kebidanan", "0005 Kandungan", "0006 Bedah",
        "0007 Kanker", "0008 Mata", "0009 THT", "0010 Paru", "0011 Jantung", "0012 Orthopedi", "0013 Kulit dan Kelamin", "0014 Saraf",
        "0015 Jiwa", "0016 Infeksi", "0017 Luka Bakar", "0018 NAPZA", "0019 Isolasi Air Borne", "0020 Isolasi TB MDR",
        "0021 Kulit dan Kelamin", "0022 Isolasi Imunitas menurun", "0023 Isolasi Radioaktif", "0024 ICU/RICU", "0025 NICU", "0026 PICU",
        "0027 CVCU/ICCU", "0029 HCU", "0030 Kedokteran Nuklir",
    ];

    public static readonly string[] KelasRuang =
    [
        "0001 Super VIP", "0002 VIP", "0003 Kelas 1", "0004 Kelas 2", "0005 Kelas 3", "0006 Intermediate", "0007 Isolasi",
        "0008 Rawat Khusus", "0009 Stroke Care Unit",
    ];

    private const string Kunci = "kode_ruang_siranap=@p0 AND kelas_ruang_siranap=@p1 AND kd_bangsal=@p2 AND kelas=@p3";
    private readonly KemenkesClient _client = new(settings, http);

    public async Task<List<Row>> DaftarAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT s.kode_ruang_siranap,s.kelas_ruang_siranap,s.kd_bangsal,b.nm_bangsal,s.kelas,s.kapasitas,s.tersedia,s.tersediapria,
                   s.tersediawanita,s.menunggu
            FROM siranap_ketersediaan_kamar s JOIN bangsal b ON b.kd_bangsal=s.kd_bangsal
            WHERE CONCAT_WS(' ',s.kode_ruang_siranap,s.kelas_ruang_siranap,s.kd_bangsal,b.nm_bangsal,s.kelas) LIKE @p0
            ORDER BY b.nm_bangsal
            """, "%" + cari.Trim() + "%");
    }

    public async Task<(int Kapasitas, int Tersedia, int Menunggu)> HitungAsync(string kdBangsal, string kelas)
    {
        await using var db = await Db.OpenAsync(settings);
        const string dasar = "SELECT COUNT(*) FROM kamar WHERE statusdata='1' AND kd_bangsal=@p0 AND kelas=@p1";
        return ((int)await db.CountAsync(dasar, kdBangsal, kelas), (int)await db.CountAsync(dasar + " AND status='KOSONG'", kdBangsal, kelas),
            (int)await db.CountAsync(dasar + " AND status='DIBERSIHKAN'", kdBangsal, kelas));
    }

    public Task SimpanAsync(KamarSiranap k) => TulisAsync(k, """
        INSERT INTO siranap_ketersediaan_kamar (kode_ruang_siranap,kelas_ruang_siranap,kd_bangsal,kelas,kapasitas,tersedia,tersediapria,
            tersediawanita,menunggu) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8)
        """);

    public Task UbahAsync(KamarSiranap lama, KamarSiranap baru) => TulisAsync(baru, """
        UPDATE siranap_ketersediaan_kamar SET kode_ruang_siranap=@p0,kelas_ruang_siranap=@p1,kd_bangsal=@p2,kelas=@p3,kapasitas=@p4,
            tersedia=@p5,tersediapria=@p6,tersediawanita=@p7,menunggu=@p8
        WHERE kode_ruang_siranap=@p9 AND kelas_ruang_siranap=@p10 AND kd_bangsal=@p11 AND kelas=@p12
        """, lama);

    private async Task TulisAsync(KamarSiranap k, string sql, KamarSiranap? lama = null)
    {
        if (k.KdBangsal.Length == 0) throw new InvalidOperationException("Kode Kamar/Ruang tidak boleh kosong.");
        if (k.Kapasitas < 0 || k.Tersedia < 0 || k.Pria < 0 || k.Wanita < 0 || k.Menunggu < 0)
            throw new InvalidOperationException("Jumlah tempat tidur tidak boleh negatif.");
        if (k.Pria > k.Tersedia || k.Wanita > k.Tersedia)
            throw new InvalidOperationException("Tersedia pria dan wanita tidak boleh melebihi jumlah tersedia.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var isi = new List<object?> { k.Ruang, k.KelasRuang, k.KdBangsal, k.Kelas, k.Kapasitas, k.Tersedia, k.Pria, k.Wanita, k.Menunggu };
        if (lama is not null) isi.AddRange([lama.Ruang, lama.KelasRuang, lama.KdBangsal, lama.Kelas]);
        if (await db.ExecAsync(sql, [.. isi]) == 0) throw new InvalidOperationException("Data tidak ditemukan. Tampilkan ulang datanya.");
        // Data lama di server dihapus lebih dulu bila kamar pindah ke ruang atau kelas SIRANAP lain.
        if (lama is not null && (lama.Ruang, lama.KelasRuang) != (k.Ruang, k.KelasRuang)) await HapusDiServerAsync(lama);
        string Angka(int n) => n.ToString(CultureInfo.InvariantCulture);
        var xml = $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <xml><data><kode_ruang>{k.KelasRuang[..4]}</kode_ruang><tipe_pasien>{k.Ruang[..4]}</tipe_pasien><total_TT>{Angka(k.Kapasitas)}</total_TT><terpakai_male>{Angka(k.Tersedia - k.Pria)}</terpakai_male><terpakai_female>{Angka(k.Tersedia - k.Wanita)}</terpakai_female><kosong_male>{Angka(k.Pria)}</kosong_male><kosong_female>{Angka(k.Wanita)}</kosong_female><waiting>{Angka(k.Menunggu)}</waiting><tgl_update>{SecurityElement.Escape(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))}</tgl_update></data></xml>
            """;
        await _client.SiranapAsync("/ranap", xml);
        await db.CommitAsync();
    }

    private Task HapusDiServerAsync(KamarSiranap k) => _client.SiranapAsync($"/sisrute/hapusdata/{{rs}}/{k.KelasRuang[..4]}/{k.Ruang[..4]}", null);

    public async Task HapusAsync(KamarSiranap k)
    {
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.ExecAsync("DELETE FROM siranap_ketersediaan_kamar WHERE " + Kunci, k.Ruang, k.KelasRuang, k.KdBangsal, k.Kelas) == 0)
            throw new InvalidOperationException("Data tidak ditemukan. Tampilkan ulang datanya.");
        await HapusDiServerAsync(k);
        await db.CommitAsync();
    }
}

/// <summary>Isi rujukan keluar Sisrute. Nama properti mengikuti kolom sisrute_rujukan_keluar.</summary>
public sealed class RujukanSisrute
{
    public static readonly string[] Jenis = ["1. Rawat Jalan", "2. Rawat Darurat/Inap", "3. Parsial"];
    public static readonly string[] Kesadaran = ["1. Sadar", "2. Tidak Sadar"];
    public static readonly string[] Nyeri = ["0. Tidak Nyeri", "1. Ringan", "2. Sedang", "3. Berat"];

    /// <summary>Kolom tersimpan selain no_rawat dan no_rujuk, dengan panjang maksimum di tabel.</summary>
    internal static readonly (string Kolom, int Maks)[] Kolom =
    [
        ("no_rkm_medis", 15), ("nm_pasien", 40), ("no_ktp", 20), ("no_peserta", 25), ("jk", 1), ("tgl_lahir", 10), ("tmp_lahir", 15),
        ("alamat", 200), ("no_tlp", 40), ("jns_rujukan", 25), ("tgl_rujuk", 19), ("kd_faskes_tujuan", 12), ("nm_faskes_tujuan", 200),
        ("kd_alasan", 5), ("alasan_rujuk", 150), ("alasan_lainnya", 50), ("kd_diagnosa", 10), ("diagnosa_rujuk", 400), ("nik_dokter", 20),
        ("dokter_perujuk", 50), ("nik_petugas", 20), ("petugas_entry", 50), ("anamnesis_pemeriksaan", 700), ("kesadaran", 15),
        ("tekanan_darah", 7), ("nadi", 3), ("suhu", 5), ("respirasi", 3), ("keadaan_umum", 300), ("tingkat_nyeri", 20), ("alergi", 50),
        ("laboratorium", 1000), ("radiologi", 1000), ("terapitindakan", 1000),
    ];

    /// <summary>Nilai per nama kolom, ditambah kode yang hanya dikirim (pelayanan, kriteria, nomor BPJS).</summary>
    public Dictionary<string, string> Isi { get; } = [];
    public string NoRawat { get; set; } = "";
    public string this[string kolom] { get => Isi.GetValueOrDefault(kolom, "").Trim(); set => Isi[kolom] = value; }
}

/// <summary>Rujukan masuk, rujukan keluar, dan referensi Sisrute.</summary>
public sealed class SisruteService(DatabaseSettings settings, HttpClient? http = null)
{
    private readonly KemenkesClient _client = new(settings, http);

    private static IEnumerable<JsonElement> Daftar(JsonElement akar) =>
        akar.Isi("data") is { ValueKind: JsonValueKind.Array } a ? a.EnumerateArray() : [];

    private static Row Baris(params (string, object?)[] isi) => new(isi.ToDictionary(x => x.Item1, x => x.Item2));

    /// <summary>Daftar kode dan nama. Endpoint rsonline memakai nama kolom lain, jadi dua kolom pertama dipakai.</summary>
    public async Task<List<Row>> ReferensiAsync(string jalur, string cari = "")
    {
        var hasil = Daftar(await _client.SisruteAsync(HttpMethod.Get, jalur)).Where(e => e.ValueKind == JsonValueKind.Object).Select(e =>
        {
            var kolom = e.EnumerateObject().Select(p => p.Value.Teks()).ToList();
            var kode = e.Isi("KODE").Teks() is { Length: > 0 } k ? k : kolom.ElementAtOrDefault(0) ?? "";
            var nama = e.Isi("NAMA").Teks() is { Length: > 0 } n ? n : kolom.ElementAtOrDefault(1) ?? "";
            return Baris(("kode", kode), ("nama", nama));
        });
        cari = cari.Trim();
        return hasil.Where(r => cari.Length == 0 || $"{r.S("kode")} {r.S("nama")}".Contains(cari, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public async Task<List<Row>> MasukAsync(DateOnly tanggal, string status, string cari)
    {
        var data = Daftar(await _client.SisruteAsync(HttpMethod.Get, $"/rujukan?tanggal={tanggal:yyyy-MM-dd}")).ToList();
        await using var db = await Db.OpenAsync(settings);
        var hasil = new List<Row>();
        foreach (var d in data)
        {
            string T(string jalur) => d.Jalur(jalur).Teks();
            var nomor = T("RUJUKAN.NOMOR");
            var terdaftar = await db.CountAsync("SELECT COUNT(*) FROM rujuk_masuk WHERE no_rujuk=@p0", T("RUJUKAN.FASKES_ASAL.KODE") + nomor) > 0;
            var rm = T("PASIEN.NIK").Length > 0 ? await db.StrAsync("SELECT no_rkm_medis FROM pasien WHERE no_ktp=@p0 LIMIT 1", T("PASIEN.NIK")) : "";
            if (string.IsNullOrEmpty(rm) && T("PASIEN.NO_KARTU_JKN").Length > 0)
                rm = await db.StrAsync("SELECT no_rkm_medis FROM pasien WHERE no_peserta=@p0 LIMIT 1", T("PASIEN.NO_KARTU_JKN"));
            var baris = Baris(("nomor", nomor), ("nama", T("PASIEN.NAMA")), ("norm", rm), ("kontak", T("PASIEN.KONTAK")),
                ("alamat", T("PASIEN.ALAMAT")), ("lahir", T("PASIEN.TANGGAL_LAHIR")), ("jk", T("PASIEN.JENIS_KELAMIN.NAMA")),
                ("kartu", T("PASIEN.NO_KARTU_JKN")), ("nik", T("PASIEN.NIK")), ("asal", T("RUJUKAN.FASKES_ASAL.NAMA")),
                ("alasan", T("RUJUKAN.ALASAN.NAMA")), ("diagnosa", $"{T("RUJUKAN.DIAGNOSA.KODE")} {T("RUJUKAN.DIAGNOSA.NAMA")}".Trim()),
                ("dokter", T("RUJUKAN.DOKTER.NAMA")), ("status", terdaftar ? "Sudah Teregistrasi" : "Belum Teregistrasi"),
                ("pasien", string.IsNullOrEmpty(rm) ? "Baru" : "Lama"));
            if (status != "Semua" && baris.S("status") != status) continue;
            if (cari.Trim().Length == 0 || new[] { "nomor", "nama", "norm", "alamat", "kartu", "nik", "asal" }
                    .Any(k => baris.S(k).Contains(cari.Trim(), StringComparison.OrdinalIgnoreCase)))
                hasil.Add(baris);
        }
        return hasil;
    }

    public async Task<string> JawabAsync(string nomor, bool diterima, string keterangan, string nik, string nama)
    {
        if (nomor.Length == 0) throw new InvalidOperationException("Pilih rujukan lebih dulu.");
        if (keterangan.Trim().Length == 0 || nik.Trim().Length == 0 || nama.Trim().Length == 0)
            throw new InvalidOperationException("Keterangan dan petugas wajib diisi.");
        var jawab = await _client.SisruteAsync(HttpMethod.Put, "/rujukan/jawab/" + Uri.EscapeDataString(nomor), new JsonObject
        {
            ["DITERIMA"] = diterima ? 1 : 0, ["KETERANGAN"] = keterangan.Trim(),
            ["PETUGAS"] = new JsonObject { ["NIK"] = nik.Trim(), ["NAMA"] = nama.Trim() },
        });
        return jawab.Isi("detail").Teks();
    }

    public async Task<List<Row>> KunjunganAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT r.no_rawat,r.no_rkm_medis,p.nm_pasien,p.no_ktp,p.no_peserta,p.jk,p.tgl_lahir,p.tmp_lahir,p.alamat,p.no_tlp,
                   CONCAT(r.tgl_registrasi,' ',r.jam_reg) AS waktu
            FROM reg_periksa r JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
            WHERE CONCAT_WS(' ',r.no_rawat,r.no_rkm_medis,p.nm_pasien) LIKE @p0
            ORDER BY r.tgl_registrasi DESC,r.jam_reg DESC LIMIT 200
            """, "%" + cari.Trim() + "%");
    }

    /// <summary>Pegawai beserta NIK KTP, yang diminta Sisrute untuk dokter dan petugas.</summary>
    public async Task<List<Row>> PegawaiAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("SELECT nik,nama,no_ktp FROM pegawai WHERE CONCAT_WS(' ',nik,nama) LIKE @p0 ORDER BY nama LIMIT 200",
            "%" + cari.Trim() + "%");
    }

    public async Task<List<Row>> KeluarAsync(DateOnly dari, DateOnly sampai, string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT * FROM sisrute_rujukan_keluar WHERE tgl_rujuk>=@p0 AND tgl_rujuk<@p1
              AND CONCAT_WS(' ',no_rawat,no_rujuk,no_rkm_medis,nm_pasien,nm_faskes_tujuan,diagnosa_rujuk) LIKE @p2
            ORDER BY tgl_rujuk
            """, dari.ToDateTime(TimeOnly.MinValue), sampai.AddDays(1).ToDateTime(TimeOnly.MinValue), "%" + cari.Trim() + "%");
    }

    private static JsonObject Muatan(RujukanSisrute r)
    {
        string Kode(string k) => r[k].Length > 0 ? r[k][..1] : "";
        return new()
        {
            ["PASIEN"] = new JsonObject
            {
                ["NORM"] = r["no_rkm_medis"], ["NIK"] = r["no_ktp"], ["NO_KARTU_JKN"] = r["no_peserta"], ["NAMA"] = r["nm_pasien"],
                ["JENIS_KELAMIN"] = r["jk"] == "L" ? "1" : "2", ["TANGGAL_LAHIR"] = r["tgl_lahir"], ["TEMPAT_LAHIR"] = r["tmp_lahir"],
                ["ALAMAT"] = r["alamat"], ["KONTAK"] = r["no_tlp"],
            },
            ["RUJUKAN"] = new JsonObject
            {
                ["JENIS_RUJUKAN"] = Kode("jns_rujukan"), ["PELAYANAN"] = r["pelayanan"], ["NOMOR_RUJUKAN_BPJS"] = r["no_rujukan_bpjs"],
                ["KRITERIA"] = new JsonObject
                {
                    ["KRITERIA_RUJUKAN"] = r["k_rujukan"], ["KRITERIA_KHUSUS"] = r["k_khusus"], ["SDM"] = r["k_sdm"],
                    ["PELAYANAN"] = r["k_pelayanan"], ["KELAS_PERAWATAN"] = r["k_kelas"], ["JENIS_PERAWATAN"] = r["k_jenis"],
                    ["ALAT"] = r["k_alat"], ["SARANA"] = r["k_sarana"],
                },
                ["TANGGAL"] = r["tgl_rujuk"], ["FASKES_TUJUAN"] = r["kd_faskes_tujuan"], ["ALASAN"] = r["kd_alasan"],
                ["ALASAN_LAINNYA"] = r["alasan_lainnya"], ["DIAGNOSA"] = r["kd_diagnosa"],
                ["DOKTER"] = new JsonObject { ["NIK"] = r["nik_dokter"], ["NAMA"] = r["dokter_perujuk"] },
                ["PETUGAS"] = new JsonObject { ["NIK"] = r["nik_petugas"], ["NAMA"] = r["petugas_entry"] },
            },
            ["KONDISI_UMUM"] = new JsonObject
            {
                ["ANAMNESIS_DAN_PEMERIKSAAN_FISIK"] = r["anamnesis_pemeriksaan"], ["KESADARAN"] = Kode("kesadaran"),
                ["TEKANAN_DARAH"] = r["tekanan_darah"], ["FREKUENSI_NADI"] = r["nadi"], ["SUHU"] = r["suhu"], ["PERNAPASAN"] = r["respirasi"],
                ["KEADAAN_UMUM"] = r["keadaan_umum"], ["NYERI"] = int.TryParse(Kode("tingkat_nyeri"), out var n) ? n : 0, ["ALERGI"] = r["alergi"],
            },
            ["PENUNJANG"] = new JsonObject
            {
                ["LABORATORIUM"] = r["laboratorium"], ["RADIOLOGI"] = r["radiologi"], ["TERAPI_ATAU_TINDAKAN"] = r["terapitindakan"],
            },
        };
    }

    private static object?[] Nilai(RujukanSisrute r) =>
        [.. RujukanSisrute.Kolom.Select(k => (object?)(r[k.Kolom].Length > k.Maks ? r[k.Kolom][..k.Maks] : r[k.Kolom]))];

    private static void Periksa(RujukanSisrute r)
    {
        foreach (var (kolom, label) in new[] { ("no_rkm_medis", "Pasien"), ("tgl_rujuk", "Tanggal rujuk"), ("kd_faskes_tujuan", "Faskes tujuan"),
                     ("kd_alasan", "Alasan rujukan"), ("kd_diagnosa", "Diagnosa"), ("nik_dokter", "NIK dokter perujuk"), ("nik_petugas", "NIK petugas") })
            if (r.NoRawat.Length == 0 || r[kolom].Length == 0) throw new InvalidOperationException($"{label} tidak boleh kosong.");
    }

    /// <summary>Mengirim rujukan baru lalu mencatatnya. Mengembalikan nomor rujukan dari Sisrute.</summary>
    public async Task<string> SimpanAsync(RujukanSisrute r)
    {
        Periksa(r);
        await using var db = await Db.OpenAsync(settings);
        if (await db.CountAsync("SELECT COUNT(*) FROM sisrute_rujukan_keluar WHERE no_rawat=@p0", r.NoRawat) > 0)
            throw new InvalidOperationException("Kunjungan ini sudah punya rujukan Sisrute. Ganti atau hapus yang lama.");
        var jawab = await _client.SisruteAsync(HttpMethod.Post, "/rujukan", Muatan(r));
        var nomor = jawab.Jalur("data.RUJUKAN.NOMOR").Teks();
        if (nomor.Length == 0) throw new HasilTidakPastiException("Sisrute menerima rujukan tetapi nomornya tidak terbaca. Periksa di Sisrute sebelum mengirim ulang.");
        try
        {
            await db.BeginAsync();
            var kolom = RujukanSisrute.Kolom.Select(k => k.Kolom).ToList();
            await db.ExecAsync($"INSERT INTO sisrute_rujukan_keluar (no_rawat,no_rujuk,{string.Join(',', kolom)}) VALUES (@p0,@p1," +
                               $"{string.Join(',', kolom.Select((_, i) => "@p" + (i + 2)))})", [r.NoRawat, nomor, .. Nilai(r)]);
            await db.ExecAsync("""
                INSERT INTO rujuk (no_rujuk,no_rawat,rujuk_ke,tgl_rujuk,keterangan_diagnosa,kd_dokter,kat_rujuk,ambulance,keterangan,jam)
                SELECT @p0,no_rawat,LEFT(@p1,150),DATE(@p2),@p3,kd_dokter,'-','-',@p4,TIME(@p2) FROM reg_periksa WHERE no_rawat=@p5
                """, nomor, r["nm_faskes_tujuan"], r["tgl_rujuk"], r["diagnosa_rujuk"], r["keadaan_umum"], r.NoRawat);
            await db.CommitAsync();
        }
        catch (Exception ex) when (ex is not HasilTidakPastiException)
        {
            throw new HasilTidakPastiException($"Rujukan {nomor} sudah terkirim ke Sisrute tetapi gagal dicatat. Catat nomornya dan jangan kirim ulang.");
        }
        return nomor;
    }

    public async Task UbahAsync(RujukanSisrute r, string nomor)
    {
        Periksa(r);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var kolom = RujukanSisrute.Kolom.Select(k => k.Kolom).ToList();
        if (await db.ExecAsync($"UPDATE sisrute_rujukan_keluar SET {string.Join(',', kolom.Select((k, i) => $"{k}=@p{i + 2}"))} " +
                               "WHERE no_rawat=@p0 AND no_rujuk=@p1", [r.NoRawat, nomor, .. Nilai(r)]) == 0)
            throw new InvalidOperationException("Rujukan tidak ditemukan. Tampilkan ulang datanya.");
        await _client.SisruteAsync(HttpMethod.Put, "/rujukan/" + Uri.EscapeDataString(nomor), Muatan(r));
        await db.CommitAsync();
    }

    public async Task BatalAsync(string nomor, string nik, string nama)
    {
        if (nik.Trim().Length == 0 || nama.Trim().Length == 0) throw new InvalidOperationException("Petugas yang membatalkan wajib diisi.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        await db.ExecAsync("DELETE FROM rujuk WHERE no_rujuk=@p0", nomor);
        if (await db.ExecAsync("DELETE FROM sisrute_rujukan_keluar WHERE no_rujuk=@p0", nomor) == 0)
            throw new InvalidOperationException("Rujukan tidak ditemukan. Tampilkan ulang datanya.");
        await _client.SisruteAsync(HttpMethod.Put, "/rujukan/batal/" + Uri.EscapeDataString(nomor),
            new JsonObject { ["PETUGAS"] = new JsonObject { ["NIK"] = nik.Trim(), ["NAMA"] = nama.Trim() } });
        await db.CommitAsync();
    }
}
