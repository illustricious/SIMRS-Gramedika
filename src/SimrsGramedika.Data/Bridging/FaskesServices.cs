using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

internal static class Faskes
{
    public static Row Baris(IEnumerable<(string, object?)> isi) => new(isi.ToDictionary(x => x.Item1, x => x.Item2));

    /// <summary>Baris dari daftar JSON; nama kolom hasil sama dengan nama di jawaban.</summary>
    public static List<Row> Daftar(JsonElement e, params string[] kolom)
    {
        var daftar = e.ValueKind == JsonValueKind.Array ? e : e.Isi("list");
        return daftar.ValueKind != JsonValueKind.Array ? []
            : daftar.EnumerateArray().Select(x => Baris(kolom.Select(k => (k, (object?)x.Isi(k).Teks())))).ToList();
    }

    public static string Wajib(this DatabaseSettings s, string kunci) => s.KhanzaProperties.GetValueOrDefault(kunci, "").Trim() is { Length: > 0 } v
        ? v : throw new InvalidOperationException($"Kredensial BPJS belum lengkap: {kunci}. Impor database.xml Khanza lewat Pengaturan Koneksi.");
}

/// <summary>Resep dan pelayanan obat di Apotek Online BPJS.</summary>
public sealed class ApotekService(DatabaseSettings settings, BpjsClient? client = null)
{
    private readonly BpjsClient _client = client ?? new(settings);

    public async Task<List<Row>> ResepAsync(string jenis, DateOnly dari, DateOnly sampai, string cari)
    {
        var ppk = settings.Wajib("KODEPPKAPOTEKBPJS");
        var hasil = new List<Row>();
        foreach (var j in jenis == "0" ? ["1", "2", "3"] : new[] { jenis })
        {
            try
            {
                var jawab = await _client.KirimAsync(HttpMethod.Post, LayananBpjs.Apotek, "/daftarresep", new JsonObject
                {
                    ["kdppk"] = ppk, ["KdJnsObat"] = j, ["JnsTgl"] = "TGLRSP",
                    ["TglMulai"] = $"{dari:yyyy-MM-dd} 00:00:01", ["TglAkhir"] = $"{sampai:yyyy-MM-dd} 23:59:59",
                });
                hasil.AddRange(Faskes.Daftar(jawab, "NOAPOTIK", "NOSEP_KUNJUNGAN", "NORESEP", "NOKARTU", "NAMA", "KDJNSOBAT", "TGLENTRY",
                    "TGLRESEP", "TGLPELRSP", "BYTAGRSP", "BYVERRSP"));
            }
            // 201: jenis obat ini tidak punya resep pada rentang tanggal tersebut.
            catch (BpjsException ex) when (ex.Kode == "201" && jenis == "0") { }
        }
        cari = cari.Trim();
        return hasil.Where(r => cari.Length == 0 || $"{r.S("NOAPOTIK")} {r.S("NORESEP")} {r.S("NOKARTU")} {r.S("NAMA")}"
            .Contains(cari, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public Task HapusResepAsync(Row r) => _client.KirimAsync(HttpMethod.Delete, LayananBpjs.Apotek, "/hapusresep", new JsonObject
    {
        ["nosjp"] = r.S("NOAPOTIK"), ["refasalsjp"] = r.S("NOSEP_KUNJUNGAN"), ["noresep"] = r.S("NORESEP"),
    });

    public async Task<List<Row>> PelayananAsync(string noSep)
    {
        if (noSep.Trim().Length == 0) return [];
        var jawab = await _client.GetAsync(LayananBpjs.Apotek, "/pelayanan/obat/daftar/" + Uri.EscapeDataString(noSep.Trim()));
        string[] kepala = ["noSepApotek", "noSepAsal", "noresep", "nokartu", "nmpst", "nmjnsobat", "tglpelayanan"];
        var obat = jawab.Isi("listobat");
        if (obat.ValueKind != JsonValueKind.Array) return [];
        return obat.EnumerateArray().Select(o => Faskes.Baris(
            kepala.Select(k => (k, (object?)jawab.Isi(k).Teks()))
                .Concat(new[] { "kodeobat", "namaobat", "tipeobat", "signa1", "signa2", "hari", "jumlah", "harga" }
                    .Select(k => (k, (object?)o.Isi(k).Teks()))))).ToList();
    }

    public Task HapusObatAsync(Row r) => _client.KirimAsync(HttpMethod.Delete, LayananBpjs.Apotek, "/pelayanan/obat/hapus", new JsonObject
    {
        ["nosepapotek"] = r.S("noSepApotek"), ["noresep"] = r.S("noresep"), ["kodeobat"] = r.S("kodeobat"), ["tipeobat"] = r.S("tipeobat"),
    });
}

/// <summary>Pendaftaran, kegiatan kelompok, dan pembatalan data PCare.</summary>
public sealed class PcareService(DatabaseSettings settings, BpjsClient? client = null)
{
    private readonly BpjsClient _client = client ?? new(settings);

    private Task<JsonElement> Kirim(HttpMethod cara, string jalur, JsonObject? isi = null) =>
        _client.KirimAsync(cara, LayananBpjs.PCare, jalur, isi ?? []);

    public async Task<(string Nama, string Aktif, string Provider)> PesertaAsync(string noKartu)
    {
        if (noKartu.Trim().Length == 0) throw new InvalidOperationException("Nomor kartu peserta wajib diisi.");
        var p = await _client.GetAsync(LayananBpjs.PCare, "/peserta/" + Uri.EscapeDataString(noKartu.Trim()));
        return (p.Isi("nama").Teks(), p.Isi("aktif").Teks(), p.Jalur("kdProviderPst.kdProvider").Teks());
    }

    public async Task<List<Row>> KunjunganAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT r.no_rawat,r.no_rkm_medis,p.nm_pasien,p.no_peserta,r.tgl_registrasi,
                   m.kd_poli_pcare,m.nm_poli_pcare
            FROM reg_periksa r JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
            LEFT JOIN maping_poliklinik_pcare m ON m.kd_poli_rs=r.kd_poli
            WHERE CONCAT_WS(' ',r.no_rawat,r.no_rkm_medis,p.nm_pasien) LIKE @p0
            ORDER BY r.tgl_registrasi DESC,r.jam_reg DESC LIMIT 200
            """, "%" + cari.Trim() + "%");
    }

    public async Task<List<Row>> PendaftaranAsync(DateOnly dari, DateOnly sampai, string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT * FROM pcare_pendaftaran WHERE tglDaftar BETWEEN @p0 AND @p1
              AND CONCAT_WS(' ',no_rawat,no_rkm_medis,nm_pasien,noKartu,noUrut,status) LIKE @p2 ORDER BY tglDaftar,noUrut
            """, dari.ToDateTime(TimeOnly.MinValue), sampai.ToDateTime(TimeOnly.MinValue), "%" + cari.Trim() + "%");
    }

    private static readonly (string Nama, string Label)[] Angka =
    [
        ("sistole", "Sistole"), ("diastole", "Diastole"), ("beratBadan", "Berat Badan"), ("tinggiBadan", "Tinggi Badan"),
        ("respRate", "Respiratory Rate"), ("lingkarPerut", "Lingkar Perut"), ("heartRate", "Heart Rate"),
    ];

    /// <param name="isi">Nilai per nama kolom pcare_pendaftaran.</param>
    public async Task<string> DaftarkanAsync(DateOnly tanggal, IReadOnlyDictionary<string, string> isi)
    {
        string N(string k) => isi.GetValueOrDefault(k, "").Trim();
        foreach (var (k, label) in new[] { ("no_rawat", "Kunjungan"), ("noKartu", "No. Kartu"), ("kdPoli", "Poli PCare"), ("kdProviderPeserta", "Provider peserta") })
            if (N(k).Length == 0) throw new InvalidOperationException($"{label} tidak boleh kosong.");
        var kirim = new JsonObject
        {
            ["kdProviderPeserta"] = N("kdProviderPeserta"), ["tglDaftar"] = tanggal.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture),
            ["noKartu"] = N("noKartu"), ["kdPoli"] = N("kdPoli"), ["keluhan"] = N("keluhan").Length > 0 ? N("keluhan") : "Tidak Ada",
            ["kunjSakit"] = N("kunjSakit") == "Kunjungan Sakit", ["rujukBalik"] = 0, ["kdTkp"] = N("kdTkp")[..2],
        };
        foreach (var (k, label) in Angka)
            kirim[k] = double.TryParse(N(k), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n
                : throw new InvalidOperationException($"{label} harus diisi angka.");
        await using var db = await Db.OpenAsync(settings);
        if (await db.CountAsync("SELECT COUNT(*) FROM pcare_pendaftaran WHERE no_rawat=@p0", N("no_rawat")) > 0)
            throw new InvalidOperationException("Kunjungan ini sudah terdaftar di PCare.");
        var urut = (await Kirim(HttpMethod.Post, "/pendaftaran", kirim)).Isi("message").Teks();
        if (urut.Length == 0) throw new HasilTidakPastiException("PCare menerima pendaftaran tetapi nomor urutnya tidak terbaca. Periksa di PCare.");
        try
        {
            await db.ExecAsync("""
                INSERT INTO pcare_pendaftaran (no_rawat,tglDaftar,no_rkm_medis,nm_pasien,kdProviderPeserta,noKartu,kdPoli,nmPoli,keluhan,kunjSakit,
                    sistole,diastole,beratBadan,tinggiBadan,respRate,lingkar_perut,heartRate,rujukBalik,kdTkp,noUrut,status)
                VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p15,@p16,'0',@p17,@p18,'Terkirim')
                """, [N("no_rawat"), tanggal.ToDateTime(TimeOnly.MinValue), N("no_rkm_medis"), N("nm_pasien"), N("kdProviderPeserta"),
                    N("noKartu"), N("kdPoli"), N("nmPoli"), N("keluhan"), N("kunjSakit"), N("sistole"), N("diastole"), N("beratBadan"),
                    N("tinggiBadan"), N("respRate"), N("lingkarPerut"), N("heartRate"), N("kdTkp"), urut]);
        }
        catch (Exception)
        {
            throw new HasilTidakPastiException($"Pendaftaran terkirim ke PCare dengan nomor urut {urut} tetapi gagal dicatat. Jangan kirim ulang.");
        }
        return urut;
    }

    public async Task HapusPendaftaranAsync(Row r)
    {
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.ExecAsync("DELETE FROM pcare_pendaftaran WHERE no_rawat=@p0", r.S("no_rawat")) == 0)
            throw new InvalidOperationException("Data tidak ditemukan. Tampilkan ulang datanya.");
        if (r.S("status") != "Gagal")
        {
            var tanggal = ((DateTime)r["tglDaftar"]!).ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
            await Kirim(HttpMethod.Delete, $"/pendaftaran/peserta/{Uri.EscapeDataString(r.S("noKartu"))}/tglDaftar/{tanggal}" +
                $"/noUrut/{Uri.EscapeDataString(r.S("noUrut"))}/kdPoli/{Uri.EscapeDataString(r.S("kdPoli"))}");
        }
        await db.CommitAsync();
    }

    public async Task<List<Row>> KegiatanAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT * FROM pcare_kegiatan_kelompok WHERE CONCAT_WS(' ',eduId,namaClub,nmKegiatan,materi,pembicara,lokasi) LIKE @p0
            ORDER BY tglPelayanan DESC
            """, "%" + cari.Trim() + "%");
    }

    public async Task<string> SimpanKegiatanAsync(string clubId, string namaClub, DateOnly tanggal, string kegiatan, string kelompok,
        string materi, string pembicara, string lokasi, string keterangan, string biaya)
    {
        if (!long.TryParse(clubId.Trim(), out var club)) throw new InvalidOperationException("Club ID harus berupa angka.");
        if (materi.Trim().Length == 0 || pembicara.Trim().Length == 0 || lokasi.Trim().Length == 0)
            throw new InvalidOperationException("Materi, pembicara, dan lokasi wajib diisi.");
        if (!double.TryParse(biaya.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var rupiah))
            throw new InvalidOperationException("Biaya harus berupa angka.");
        await using var db = await Db.OpenAsync(settings);
        var edu = (await Kirim(HttpMethod.Post, "/kelompok/kegiatan", new JsonObject
        {
            ["eduId"] = null, ["clubId"] = club, ["tglPelayanan"] = tanggal.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture),
            ["kdKegiatan"] = kegiatan[..2], ["kdKelompok"] = kelompok[..2], ["materi"] = materi.Trim(), ["pembicara"] = pembicara.Trim(),
            ["lokasi"] = lokasi.Trim(), ["keterangan"] = keterangan.Trim(), ["biaya"] = rupiah,
        })).Isi("message").Teks();
        if (edu.Length == 0) throw new HasilTidakPastiException("PCare menerima kegiatan tetapi Edu ID tidak terbaca. Periksa di PCare.");
        await db.ExecAsync("INSERT INTO pcare_kegiatan_kelompok VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10)",
            edu, clubId.Trim(), namaClub.Trim(), tanggal.ToDateTime(TimeOnly.MinValue), kegiatan, kelompok, materi.Trim(), pembicara.Trim(),
            lokasi.Trim(), keterangan.Trim(), rupiah);
        return edu;
    }

    private async Task HapusAsync(string sql, object?[] kunci, string jalur)
    {
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.ExecAsync(sql, kunci) == 0) throw new InvalidOperationException("Data tidak ditemukan. Tampilkan ulang datanya.");
        await Kirim(HttpMethod.Delete, jalur);
        await db.CommitAsync();
    }

    public Task HapusKegiatanAsync(string eduId) => HapusAsync("DELETE FROM pcare_kegiatan_kelompok WHERE eduId=@p0", [eduId],
        "/kelompok/kegiatan/" + Uri.EscapeDataString(eduId));

    public async Task<List<Row>> PesertaKegiatanAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT k.eduId,k.namaClub,k.tglPelayanan,k.materi,s.no_rkm_medis,p.nm_pasien,p.no_peserta
            FROM pcare_peserta_kegiatan_kelompok s JOIN pcare_kegiatan_kelompok k ON k.eduId=s.eduId
            JOIN pasien p ON p.no_rkm_medis=s.no_rkm_medis
            WHERE CONCAT_WS(' ',k.eduId,k.namaClub,s.no_rkm_medis,p.nm_pasien) LIKE @p0 ORDER BY k.tglPelayanan DESC,p.nm_pasien
            """, "%" + cari.Trim() + "%");
    }

    public async Task TambahPesertaAsync(string eduId, string noRm)
    {
        await using var db = await Db.OpenAsync(settings);
        var kartu = await db.StrAsync("SELECT no_peserta FROM pasien WHERE no_rkm_medis=@p0", noRm) ?? "";
        if (eduId.Length == 0 || kartu.Length == 0) throw new InvalidOperationException("Pilih kegiatan dan pasien yang punya nomor kartu.");
        await db.BeginAsync();
        await db.ExecAsync("INSERT INTO pcare_peserta_kegiatan_kelompok (eduId,no_rkm_medis) VALUES (@p0,@p1)", eduId, noRm);
        await Kirim(HttpMethod.Post, "/kelompok/peserta", new JsonObject { ["eduId"] = eduId, ["noKartu"] = kartu });
        await db.CommitAsync();
    }

    public Task HapusPesertaAsync(Row r) => HapusAsync("DELETE FROM pcare_peserta_kegiatan_kelompok WHERE eduId=@p0 AND no_rkm_medis=@p1",
        [r.S("eduId"), r.S("no_rkm_medis")],
        $"/kelompok/peserta/{Uri.EscapeDataString(r.S("eduId"))}/{Uri.EscapeDataString(r.S("no_peserta"))}");

    public Task HapusObatAsync(Row r) => HapusAsync(
        "DELETE FROM pcare_obat_diberikan WHERE noKunjungan=@p0 AND kdObatSK=@p1 AND kode_brng=@p2",
        [r.S("noKunjungan"), r.S("kdObatSK"), r.S("kode_brng")],
        $"/obat/{Uri.EscapeDataString(r.S("kdObatSK"))}/kunjungan/{Uri.EscapeDataString(r.S("noKunjungan"))}");

    public Task HapusTindakanAsync(Row r) => HapusAsync(
        $"DELETE FROM {(r.S("asal") == "Ranap" ? "pcare_tindakan_ranap_diberikan" : "pcare_tindakan_ralan_diberikan")} WHERE noKunjungan=@p0 AND kdTindakanSK=@p1",
        [r.S("noKunjungan"), r.S("kdTindakanSK")],
        $"/tindakan/{Uri.EscapeDataString(r.S("kdTindakanSK"))}/kunjungan/{Uri.EscapeDataString(r.S("noKunjungan"))}");
}

/// <summary>Referensi dan SJP Inhealth Mandiri.</summary>
public sealed class InhealthService(DatabaseSettings settings, HttpClient? http = null)
{
    private readonly HttpClient _http = http ?? Integrasi.Http;

    private async Task<string> PpkAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.StrAsync("SELECT kode_ppkinhealth FROM setting LIMIT 1") is { Length: > 0 } v ? v
            : throw new InvalidOperationException("Kode PPK Inhealth belum diisi di Setting Instansi.");
    }

    private async Task<JsonElement> KirimAsync(string jalur, string ppk, params (string Nama, string Nilai)[] isi)
    {
        var badan = new JsonObject { ["token"] = settings.Wajib("TOKENINHEALTH"), ["kodeprovider"] = ppk };
        foreach (var (n, v) in isi) badan[n] = v;
        using var minta = new HttpRequestMessage(HttpMethod.Post,
            Integrasi.Alamat(settings.Wajib("URLAPIINHEALTH"), "URLAPIINHEALTH").AbsoluteUri.TrimEnd('/') + jalur)
        { Content = new StringContent(badan.ToJsonString(), Encoding.UTF8, "application/json") };
        using var akar = await Integrasi.KirimAsync(_http, minta, "Sisrute", CancellationToken.None);
        return akar.RootElement.Clone();
    }

    private static void Terima(JsonElement e)
    {
        if (e.Isi("ERRORCODE").Teks() != "00")
            throw new InvalidOperationException("Inhealth: " + (e.Isi("ERRORDESC").Teks() is { Length: > 0 } p ? p : "permintaan ditolak."));
    }

    public async Task<List<Row>> PoliAsync(string cari) =>
        Faskes.Daftar(await KirimAsync("/api/Poli", await PpkAsync(), ("keyword", cari.Trim())), "KDPOLI", "NMPOLI");

    public async Task<List<Row>> FaskesAsync(string cari) =>
        Faskes.Daftar(await KirimAsync("/api/ProviderRujukan", await PpkAsync(), ("keyword", cari.Trim())), "KDPROVIDER", "NMPROVIDER", "LOKASI");

    public async Task<string> EligibilitasAsync(string noKartu, DateOnly tanggal)
    {
        var e = await KirimAsync("/api/EligibilitasPeserta", await PpkAsync(), ("nokainhealth", noKartu.Trim()),
            ("tglpelayanan", tanggal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("jenispelayanan", "3"), ("poli", "UMU"));
        Terima(e);
        return e.Isi("ERRORDESC").Teks() is { Length: > 0 } p ? p : "Peserta eligible.";
    }

    public async Task<List<Row>> SjpAsync(DateOnly dari, DateOnly sampai, string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT * FROM bridging_inhealth WHERE tglsep>=@p0 AND tglsep<@p1
              AND CONCAT_WS(' ',no_sjp,no_rawat,nomr,nama_pasien,nmppkrujukan,nmpolitujuan) LIKE @p2 ORDER BY tglsep
            """, dari.ToDateTime(TimeOnly.MinValue), sampai.AddDays(1).ToDateTime(TimeOnly.MinValue), "%" + cari.Trim() + "%");
    }

    /// <summary>Kolom bridging_inhealth yang diisi dari form SJP.</summary>
    public static readonly (string Kolom, string Label)[] Isian =
    [
        ("no_rawat", "No. Rawat"), ("nomr", "No. RM"), ("nama_pasien", "Pasien"), ("tanggal_lahir", "Tgl. Lahir"), ("jkel", "J.K."),
        ("no_kartu", "No. Kartu Inhealth"), ("no_rujukan", "No. Rujukan"), ("tglrujukan", "Tgl. Rujukan"), ("kdppkrujukan", "Kode PPK Rujukan"),
        ("nmppkrujukan", "PPK Rujukan"), ("jnspelayanan", "Jenis Pelayanan (1-4)"), ("diagawal", "Diagnosa Utama"),
        ("nmdiagnosaawal", "Nama Diagnosa"), ("diagawal2", "Diagnosa Tambahan"), ("nmdiagnosaawal2", "Nama Diagnosa Tambahan"),
        ("kdpolitujuan", "Kode Poli"), ("nmpolitujuan", "Poli"), ("klsrawat", "Kelas Rawat"), ("klsdesc", "Nama Kelas"),
        ("lakalantas", "Kecelakaan (0-2)"), ("catatan", "Catatan"), ("idakomodasi", "Kode Jenis Pelayanan Ruang"),
    ];

    private static (string, string)[] Umum(IReadOnlyDictionary<string, string> d, string user) =>
    [
        ("nomormedicalreport", d["nomr"]), ("nomorasalrujukan", d["no_rujukan"]), ("kodeproviderasalrujukan", d["kdppkrujukan"]),
        ("tanggalasalrujukan", d["tglrujukan"]), ("kodediagnosautama", d["diagawal"]), ("poli", d["kdpolitujuan"]), ("username", user),
        ("informasitambahan", d["catatan"]), ("kodediagnosatambahan", d["diagawal2"]), ("kecelakaankerja", d["lakalantas"]),
    ];

    private static void Periksa(IReadOnlyDictionary<string, string> d)
    {
        foreach (var (k, label) in new[] { ("no_rawat", "No. Rawat"), ("no_kartu", "No. Kartu"), ("diagawal", "Diagnosa"), ("kdpolitujuan", "Poli") })
            if (d.GetValueOrDefault(k, "").Length == 0) throw new InvalidOperationException($"{label} tidak boleh kosong.");
    }

    public async Task<string> SimpanAsync(IReadOnlyDictionary<string, string> d, DateOnly tanggal, string user)
    {
        Periksa(d);
        var ppk = await PpkAsync();
        await using var db = await Db.OpenAsync(settings);
        if (await db.CountAsync("SELECT COUNT(*) FROM bridging_inhealth WHERE no_rawat=@p0", d["no_rawat"]) > 0)
            throw new InvalidOperationException("Kunjungan ini sudah punya SJP.");
        var e = await KirimAsync("/api/SimpanSJP", ppk, [("tanggalpelayanan", tanggal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("jenispelayanan", d["jnspelayanan"]), ("nokainhealth", d["no_kartu"]), .. Umum(d, user), ("kelasrawat", d["klsrawat"]),
            ("kodejenpelruangrawat", d["idakomodasi"])]);
        Terima(e);
        var nomor = e.Isi("NOSJP").Teks();
        if (nomor.Length == 0) throw new HasilTidakPastiException("Inhealth menerima SJP tetapi nomornya tidak terbaca.");
        try
        {
            var kolom = Isian.Select(i => i.Kolom).ToList();
            await db.ExecAsync($"INSERT INTO bridging_inhealth (no_sjp,tglsep,kdppkpelayanan,user,{string.Join(',', kolom)}) VALUES (@p0,@p1,@p2,@p3," +
                               $"{string.Join(',', kolom.Select((_, i) => "@p" + (i + 4)))})",
                [nomor, tanggal.ToDateTime(TimeOnly.MinValue), ppk, user, .. kolom.Select(k => (object?)d.GetValueOrDefault(k, ""))]);
        }
        catch (Exception)
        {
            throw new HasilTidakPastiException($"SJP {nomor} sudah terbit tetapi gagal dicatat. Catat nomornya dan jangan kirim ulang.");
        }
        return nomor;
    }

    public async Task UbahAsync(string noSjp, IReadOnlyDictionary<string, string> d, string user)
    {
        Periksa(d);
        var ppk = await PpkAsync();
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var kolom = Isian.Select(i => i.Kolom).Where(k => k != "no_rawat").ToList();
        if (await db.ExecAsync($"UPDATE bridging_inhealth SET {string.Join(',', kolom.Select((k, i) => $"{k}=@p{i + 1}"))} WHERE no_sjp=@p0",
                [noSjp, .. kolom.Select(k => (object?)d.GetValueOrDefault(k, ""))]) == 0)
            throw new InvalidOperationException("SJP tidak ditemukan. Tampilkan ulang datanya.");
        Terima(await KirimAsync("/api/UpdateSJP", ppk, [("nosjp", noSjp), .. Umum(d, user)]));
        await db.CommitAsync();
    }

    public async Task HapusAsync(string noSjp, string user)
    {
        var ppk = await PpkAsync();
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.ExecAsync("DELETE FROM bridging_inhealth WHERE no_sjp=@p0", noSjp) == 0)
            throw new InvalidOperationException("SJP tidak ditemukan. Tampilkan ulang datanya.");
        Terima(await KirimAsync("/api/HapusSJP", ppk, ("nosjp", noSjp), ("alasanhapus", "kesalahan-input"), ("username", user)));
        await db.CommitAsync();
    }

    public async Task<List<Row>> KunjunganAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT r.no_rawat,r.no_rkm_medis AS nomr,p.nm_pasien AS nama_pasien,p.tgl_lahir AS tanggal_lahir,
                   IF(p.jk='L','LAKI-LAKI','PEREMPUAN') AS jkel,p.no_peserta AS no_kartu
            FROM reg_periksa r JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
            WHERE CONCAT_WS(' ',r.no_rawat,r.no_rkm_medis,p.nm_pasien) LIKE @p0
            ORDER BY r.tgl_registrasi DESC,r.jam_reg DESC LIMIT 200
            """, "%" + cari.Trim() + "%");
    }
}
