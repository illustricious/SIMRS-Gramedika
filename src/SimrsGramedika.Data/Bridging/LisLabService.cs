using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

/// <summary>LIS yang didukung layar Data Permintaan Laboratorium Khanza.</summary>
public enum Lis { Lica, Sysmex, Elims, Teras, Medqlab, SmartLab, Softmedix, VansLab, Slims }

/// <summary>Hasil satu item pemeriksaan dari LIS.</summary>
public sealed record HasilLis(string Nilai, string NilaiRujukan, string Keterangan);

/// <summary>
/// Bridging alat laboratorium mengikuti DlgCariPermintaanLab, ApiLICA, ApiSOFTMEDIX, ApiMEDQLAB dan
/// tampil...() di DlgPeriksaLaboratorium.
/// </summary>
public sealed class LisLabService(DatabaseSettings settings, HttpClient? http = null)
{
    private readonly HttpClient _http = http ?? Integrasi.Http;

    public static string Nama(Lis lis) => lis switch
    {
        Lis.Lica => "LICA", Lis.Sysmex => "Sysmex", Lis.Elims => "ELIMS", Lis.Teras => "TERAS", Lis.Medqlab => "MEDQLAB",
        Lis.SmartLab => "SMARTLAB", Lis.Softmedix => "SOFTMEDIX", Lis.VansLab => "VANSLAB", _ => "SLIMS",
    };

    /// <summary>Khanza tidak mengambil hasil SMARTLAB; TERAS dibuka lewat halaman web.</summary>
    public static bool BisaAmbil(Lis lis) => lis != Lis.SmartLab;

    /// <summary>Kunci pencocokan hasil dengan item template: Sysmex memakai nama pemeriksaan, lainnya id_template.</summary>
    public static string Kunci(Lis lis, int idTemplate, string pemeriksaan) =>
        lis == Lis.Sysmex ? pemeriksaan.Trim() : idTemplate.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Halaman TERAS (apiteras.php untuk kirim, apiteras2.php untuk ambil) di server web Khanza.</summary>
    public Uri HalamanTeras(string noOrder, bool ambil)
    {
        string Isi(string k) => Isian(k, "TERAS");
        return Integrasi.Alamat($"http://{Isi("HOSTHYBRIDWEB")}:{Isi("PORTWEB")}/{Isi("HYBRIDWEB").Trim('/')}/apiteras{(ambil ? "2" : "")}.php" +
            $"?nopermintaan={Uri.EscapeDataString(noOrder)}", "HOSTHYBRIDWEB");
    }

    private string Isian(string kunci, string lis) =>
        settings.KhanzaProperties.GetValueOrDefault(kunci, "").Trim() is { Length: > 0 } v ? v
            : throw new InvalidOperationException($"Setelan {lis} belum lengkap: {kunci}. Impor database.xml Khanza lewat Pengaturan Koneksi.");

    private DatabaseSettings DatabaseLis(Lis lis)
    {
        var akhiran = Nama(lis).ToUpperInvariant();
        if (!int.TryParse(Isian("PORT" + akhiran, akhiran), out var port))
            throw new InvalidOperationException($"Setelan {akhiran} belum lengkap: PORT{akhiran}.");
        return new()
        {
            Host = Isian("HOST" + akhiran, akhiran), Port = port, Database = Isian("DATABASE" + akhiran, akhiran),
            User = Isian("USER" + akhiran, akhiran), Password = settings.KhanzaProperties.GetValueOrDefault("PAS" + akhiran, ""),
        };
    }

    private sealed record Order(Row Kepala, IReadOnlyList<Row> Pemeriksaan, IReadOnlyList<Row> Item)
    {
        public bool Ranap => Kepala.S("status") == "ranap";
        public string Ruang => Ranap ? Kepala.S("kd_kamar") : Kepala.S("kd_poli");
        public string NamaRuang => Ranap ? Kepala.S("nm_bangsal") : Kepala.S("nm_poli");
        public bool Cito => Kepala.S("informasi_tambahan").Contains("cito", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<Order> OrderAsync(string noOrder)
    {
        await using var db = await Db.OpenAsync(settings);
        var r = await db.FirstAsync("""
            SELECT q.noorder,q.no_rawat,r.no_rkm_medis,p.nm_pasien,p.email,p.jk,p.tmp_lahir,DATE_FORMAT(p.tgl_lahir,'%Y-%m-%d') AS tgl_lahir,
                   p.alamat,CONCAT_WS(', ',p.alamat,kel.nm_kel,kec.nm_kec,kab.nm_kab,prop.nm_prop) AS alamat_lengkap,
                   kel.nm_kel,kec.nm_kec,kab.nm_kab,p.no_tlp,p.no_ktp,p.pekerjaan,
                   DATE_FORMAT(q.tgl_permintaan,'%Y-%m-%d') AS tgl_permintaan,TIME_FORMAT(q.jam_permintaan,'%H:%i:%s') AS jam_permintaan,
                   q.dokter_perujuk,d.nm_dokter,q.status,r.kd_poli,u.nm_poli,i.kd_kamar,k.kd_bangsal,b.nm_bangsal,k.kelas,r.kd_pj,j.png_jawab,
                   q.informasi_tambahan,q.diagnosa_klinis
            FROM permintaan_lab q JOIN reg_periksa r ON q.no_rawat=r.no_rawat
            JOIN pasien p ON r.no_rkm_medis=p.no_rkm_medis JOIN dokter d ON q.dokter_perujuk=d.kd_dokter
            JOIN penjab j ON r.kd_pj=j.kd_pj LEFT JOIN poliklinik u ON r.kd_poli=u.kd_poli
            LEFT JOIN kelurahan kel ON p.kd_kel=kel.kd_kel LEFT JOIN kecamatan kec ON p.kd_kec=kec.kd_kec
            LEFT JOIN kabupaten kab ON p.kd_kab=kab.kd_kab LEFT JOIN propinsi prop ON p.kd_prop=prop.kd_prop
            LEFT JOIN kamar_inap i ON i.no_rawat=r.no_rawat
            LEFT JOIN kamar k ON i.kd_kamar=k.kd_kamar LEFT JOIN bangsal b ON k.kd_bangsal=b.kd_bangsal
            WHERE q.noorder=@p0 ORDER BY i.tgl_masuk DESC,i.jam_masuk DESC LIMIT 1
            """, noOrder) ?? throw new InvalidOperationException("Data permintaan tidak ditemukan. Tampilkan ulang datanya.");
        if (r.S("diagnosa_klinis").Trim().Length == 0) throw new InvalidOperationException("Diagnosis klinis permintaan masih kosong.");
        var item = await db.QueryAsync("""
            SELECT x.noorder,x.kd_jenis_prw,x.id_template,t.Pemeriksaan,t.urut FROM permintaan_detail_permintaan_lab x
            LEFT JOIN template_laboratorium t ON t.id_template=x.id_template
            WHERE x.noorder=@p0 ORDER BY x.kd_jenis_prw,t.urut,x.id_template
            """, noOrder);
        if (item.Count == 0) throw new InvalidOperationException("Permintaan ini tidak punya rincian pemeriksaan.");
        var pemeriksaan = await db.QueryAsync("""
            SELECT x.kd_jenis_prw,n.nm_perawatan FROM permintaan_pemeriksaan_lab x
            JOIN jns_perawatan_lab n ON n.kd_jenis_prw=x.kd_jenis_prw WHERE x.noorder=@p0 ORDER BY x.kd_jenis_prw DESC
            """, noOrder);
        return new(r, pemeriksaan, item);
    }

    private static int Angka(Row r, string kolom) => int.TryParse(r.S(kolom), out var n) ? n : 0;

    private static string Potong(Row r, string kolom, int lebar) => r.S(kolom) is var v && v.Length > lebar ? v[..lebar] : v;

    /// <summary>Kirim permintaan; mengembalikan pesan jawaban server bila ada. TERAS memakai <see cref="HalamanTeras"/>.</summary>
    public async Task<string> KirimAsync(Lis lis, string noOrder) => lis switch
    {
        Lis.VansLab or Lis.Elims or Lis.Slims => await KirimPerantaraAsync(lis, noOrder),
        Lis.Sysmex => await KirimSysmexAsync(noOrder),
        Lis.SmartLab => await KirimSmartLabAsync(noOrder),
        Lis.Lica => await KirimLicaAsync(noOrder),
        Lis.Softmedix => await KirimSoftmedixAsync(noOrder),
        Lis.Medqlab => await KirimMedqlabAsync(noOrder),
        _ => throw new InvalidOperationException("TERAS dibuka lewat halaman web."),
    };

    private static async Task TolakGandaAsync(Db tujuan, string tabel, string kolom, string noOrder, Lis lis)
    {
        if (await tujuan.CountAsync($"SELECT COUNT(*) FROM `{tabel}` WHERE `{kolom}`=@p0", noOrder) > 0)
            throw new InvalidOperationException($"Permintaan {noOrder} sudah ada di {Nama(lis)}.");
    }

    // VANSLAB, ELIMS, dan SLIMS memakai tabel perantara yang sama bentuknya (sik_bridging_lab.sql).
    private async Task<string> KirimPerantaraAsync(Lis lis, string noOrder)
    {
        var tujuan = DatabaseLis(lis);
        var o = await OrderAsync(noOrder);
        var r = o.Kepala;
        await using var db = await Db.OpenAsync(tujuan);
        // Tabelnya tidak punya kunci unik, jadi kirim ulang akan menggandakan order.
        await TolakGandaAsync(db, "permintaan_lab", "noorder", noOrder, lis);
        // Rincian dulu, baru kepala: tabelnya MyISAM, sehingga LIS tidak boleh melihat order tanpa rincian.
        await db.ExecAsync("DELETE FROM detail_permintaan_lab WHERE noorder=@p0", noOrder);
        foreach (var x in o.Item)
            await db.ExecAsync("INSERT INTO detail_permintaan_lab (noorder,kd_jenis_prw,id_template) VALUES (@p0,@p1,@p2)",
                noOrder, x.S("kd_jenis_prw"), x["id_template"]);
        await db.ExecAsync("""
            INSERT INTO permintaan_lab (noorder,no_rawat,no_rkm_medis,nm_pasien,email,jk,tmp_lahir,tgl_lahir,alamat,tgl_permintaan,jam_permintaan,
                kode_dokter_perujuk,dokter_perujuk,status,kode_ruang,nama_ruang,kode_carabayar,nama_carabayar,informasi_tambahan,diagnosa_klinis,status_ambil)
            VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p15,@p16,@p17,@p18,@p19,'0')
            """, noOrder, r.S("no_rawat"), r.S("no_rkm_medis"), Potong(r, "nm_pasien", 40), Potong(r, "email", 50),
            r.S("jk") is "L" or "P" ? r.S("jk") : null, Potong(r, "tmp_lahir", 15), r.S("tgl_lahir").Length == 0 ? null : r.S("tgl_lahir"),
            Potong(r, "alamat_lengkap", 200), r.S("tgl_permintaan"), r.S("jam_permintaan"), r.S("dokter_perujuk"), Potong(r, "nm_dokter", 50),
            r.S("status"), o.Ruang, o.Ranap ? Potong(r, "nm_bangsal", 50) : Potong(r, "nm_poli", 50), r.S("kd_pj"), Potong(r, "png_jawab", 50),
            Potong(r, "informasi_tambahan", 60), Potong(r, "diagnosa_klinis", 80));
        return "";
    }

    private static string Tanda(int jumlah) => string.Join(',', Enumerable.Range(0, jumlah).Select(i => "@p" + i));

    // Kolom LIS_ORDER milik Sysmex tidak diketahui; Khanza mengisinya berurutan, begitu juga di sini.
    private async Task<string> KirimSysmexAsync(string noOrder)
    {
        var tujuan = DatabaseLis(Lis.Sysmex);
        var o = await OrderAsync(noOrder);
        var r = o.Kepala;
        await using var db = await Db.OpenAsync(tujuan);
        var kolomOrder = await db.StrAsync(
            "SELECT COLUMN_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='LIS_ORDER' AND ORDINAL_POSITION=13");
        if (string.IsNullOrEmpty(kolomOrder)) throw new InvalidOperationException("Tabel LIS_ORDER tidak ditemukan di database Sysmex.");
        await TolakGandaAsync(db, "LIS_ORDER", kolomOrder, noOrder, Lis.Sysmex);

        async Task Sisip(string tabel, string daftar) => await db.ExecAsync(
            $"INSERT INTO {tabel} VALUES ('0',now(),'NW',{Tanda(18)},'0')",
            r.S("no_rkm_medis"), r.S("nm_pasien"), r.S("alamat"), r.S("nm_kel"), r.S("nm_kec"), r.S("nm_kab"), "OP", r.S("tgl_lahir"), r.S("jk"),
            noOrder, $"{r.S("tgl_permintaan")} {r.S("jam_permintaan")}", $"{(o.Ranap ? r.S("kd_bangsal") : r.S("kd_poli"))}^{o.NamaRuang}",
            $"{r.S("dokter_perujuk")}^{r.S("nm_dokter")}", o.Ruang, o.Cito ? "U" : "R", r.S("diagnosa_klinis"), r.S("no_rawat"), daftar);

        // Rincian dulu supaya kepala order tidak terbaca tanpa rinciannya.
        await Sisip("LIS_ORDER_DETAIL", string.Join('~', o.Item.Select(x => x.S("id_template"))));
        await Sisip("LIS_ORDER", string.Join('~', o.Pemeriksaan.Select(x => x.S("kd_jenis_prw"))));
        return "";
    }

    private async Task<string> KirimSmartLabAsync(string noOrder)
    {
        var tujuan = DatabaseLis(Lis.SmartLab);
        var o = await OrderAsync(noOrder);
        var r = o.Kepala;
        await using var db = await Db.OpenAsync(tujuan);
        await TolakGandaAsync(db, "HisToLisHeader", "HisNoOrder", noOrder, Lis.SmartLab);
        await db.ExecAsync($"INSERT INTO HisToLisHeader VALUES ('0',{Tanda(17)},'0',@p17,'0',@p18,@p19,'A',@p20,'N','0',@p21,@p21)",
            r.S("no_rawat"), noOrder, o.Ranap ? "Rawat Inap" : "Rawat Jalan", r.S("no_rkm_medis"), r.S("nm_pasien"), r.S("jk"), r.S("tgl_lahir"),
            r.S("alamat_lengkap"), o.Ranap ? r.S("kd_bangsal") : r.S("kd_poli"), o.NamaRuang, r.S("dokter_perujuk"), r.S("nm_dokter"),
            r.S("dokter_perujuk"), r.S("nm_dokter"), r.S("diagnosa_klinis"), r.S("png_jawab"), o.Ranap ? r.S("kelas") : "Ralan",
            o.Item.Count, noOrder, r.S("nm_dokter"), o.Ranap ? r.S("kd_kamar") : r.S("nm_poli"), r.S("tgl_permintaan"));
        var baris = await db.FirstAsync("SELECT RowID FROM HisToLisHeader WHERE HisNoOrder=@p0", noOrder)
            ?? throw new InvalidOperationException("Order SMARTLAB tidak tercatat.");
        foreach (var x in o.Item)
            await db.ExecAsync("INSERT INTO HisToLisDetail VALUES ('0',@p0,@p1,'N',@p2,'0')", baris["RowID"], x.S("id_template"), r.S("tgl_permintaan"));
        return "";
    }

    private async Task<string> PanggilAsync(Lis lis, HttpMethod cara, string alamat, JsonObject? isi, Action<HttpRequestMessage> kepala)
    {
        using var minta = new HttpRequestMessage(cara, alamat);
        if (isi is not null) minta.Content = new StringContent(isi.ToJsonString(), Encoding.UTF8, "application/json");
        kepala(minta);
        try
        {
            using var jawab = await _http.SendAsync(minta);
            var teks = await jawab.Content.ReadAsStringAsync();
            return jawab.IsSuccessStatusCode ? teks
                : throw new InvalidOperationException($"Server {Nama(lis)} menolak permintaan (HTTP {(int)jawab.StatusCode}).");
        }
        catch (HttpRequestException) { throw new InvalidOperationException($"Koneksi ke server {Nama(lis)} terputus."); }
        catch (TaskCanceledException)
        {
            throw new InvalidOperationException($"Server {Nama(lis)} tidak menjawab. Periksa di LIS sebelum mengirim ulang.");
        }
    }

    private static string Ringkas(string teks) => teks.Length > 200 ? teks[..200] : teks;

    private Action<HttpRequestMessage> KepalaLica()
    {
        var kunci = Isian("KEYWSLICA", "LICA");
        return m => m.Headers.TryAddWithoutValidation("x-api-key", kunci);
    }

    private string Lica() => Integrasi.Alamat(Isian("HOSTWSLICA", "LICA"), "HOSTWSLICA").AbsoluteUri.TrimEnd('/');

    private async Task<string> KirimLicaAsync(string noOrder)
    {
        var (alamat, kepala) = (Lica(), KepalaLica());
        var o = await OrderAsync(noOrder);
        var r = o.Kepala;
        var isi = new JsonObject
        {
            ["demografi"] = new JsonObject
            {
                ["no_rkm_medis"] = r.S("no_rkm_medis"), ["nm_pasien"] = r.S("nm_pasien"), ["tgl_lahir"] = r.S("tgl_lahir"), ["jk"] = r.S("jk"),
                ["alamat"] = r.S("alamat"), ["no_telp"] = r.S("no_tlp"),
            },
            ["transaksi"] = new JsonObject
            {
                ["no_order"] = noOrder, ["tgl_permintaan"] = r.S("tgl_permintaan"),
                ["jam_permintaan"] = r.S("jam_permintaan") == "00:00:00" ? "" : r.S("jam_permintaan"),
                ["pembayaran"] = r.S("png_jawab"), ["ruangan"] = o.NamaRuang, ["jnsreg"] = "1", ["dokter"] = r.S("nm_dokter"),
            },
            ["test"] = new JsonArray([.. o.Item.Select(x => (JsonNode)new JsonObject
            {
                ["id"] = x.S("urut"), ["test_id"] = x.S("id_template"), ["test_nm"] = x.S("Pemeriksaan"), ["cito"] = "1",
            })]),
        };
        return Ringkas(await PanggilAsync(Lis.Lica, HttpMethod.Post, alamat + "/insert", isi, kepala));
    }

    private (string Alamat, string User, string Kunci) Softmedix() =>
        (Integrasi.Alamat(Isian("URLAPISOFTMEDIX", "SOFTMEDIX"), "URLAPISOFTMEDIX").AbsoluteUri.TrimEnd('/'),
         Isian("USERIDSOFTMEDIX", "SOFTMEDIX"), Isian("KEYSOFTMEDIX", "SOFTMEDIX"));

    private static string TanggalTitik(string iso) => iso.Length == 10 ? $"{iso[8..]}.{iso[5..7]}.{iso[..4]}" : "";

    private async Task<string> KirimSoftmedixAsync(string noOrder)
    {
        var (alamat, user, kunci) = Softmedix();
        var (produk, versi) = (Isian("PRODUCTSOFTMEDIX", "SOFTMEDIX"), Isian("VERSIONSOFTMEDIX", "SOFTMEDIX"));
        var o = await OrderAsync(noOrder);
        var r = o.Kepala;
        var obr = new JsonObject
        {
            ["order_control"] = "N", ["ptype"] = "OP", ["reg_no"] = r.S("no_rawat"), ["order_lab"] = noOrder,
            ["provider_id"] = r.S("kd_pj"), ["provider_name"] = $"{r.S("png_jawab")}^{r.S("pekerjaan")}",
            ["order_date"] = $"{TanggalTitik(r.S("tgl_permintaan"))} {r.S("jam_permintaan")}",
            ["clinician_id"] = r.S("dokter_perujuk"), ["clinician_name"] = r.S("nm_dokter"),
            ["bangsal_id"] = o.Ranap ? r.S("kd_bangsal") : r.S("kd_poli"), ["bangsal_name"] = o.NamaRuang,
            ["bed_id"] = o.Ranap ? r.S("kd_kamar") : "0000", ["bed_name"] = o.Ranap ? $"{r.S("kd_kamar")} {r.S("nm_bangsal")}" : "0000",
            ["class_id"] = o.Ranap ? r.S("kelas") : "0", ["class_name"] = o.Ranap ? r.S("kelas") : "0",
            ["cito"] = "N", ["med_legal"] = "N", ["user_id"] = user,
            ["reserve1"] = "", ["reserve2"] = "", ["reserve3"] = "", ["reserve4"] = "",
            ["order_test"] = new JsonArray([.. o.Item.OrderByDescending(x => Angka(x, "id_template")).Select(x => (JsonNode)x.S("id_template"))]),
        };
        var isi = new JsonObject
        {
            ["order"] = new JsonObject
            {
                ["msh"] = new JsonObject { ["product"] = produk, ["version"] = versi, ["user_id"] = user, ["key"] = kunci },
                ["pid"] = new JsonObject
                {
                    ["pmrn"] = r.S("no_rkm_medis"), ["pname"] = r.S("nm_pasien"), ["sex"] = r.S("jk"), ["birth_dt"] = TanggalTitik(r.S("tgl_lahir")),
                    ["address"] = r.S("alamat"), ["no_tlp"] = r.S("no_tlp"), ["no_hp"] = r.S("no_tlp"), ["email"] = r.S("email"), ["nik"] = r.S("no_ktp"),
                },
                ["obr"] = obr,
            },
        };
        return Ringkas(await PanggilAsync(Lis.Softmedix, HttpMethod.Post, alamat + "/order", isi, _ => { }));
    }

    private (string Alamat, Action<HttpRequestMessage> Kepala) Medqlab()
    {
        var alamat = Integrasi.Alamat(Isian("URLAPIMEDQLAB", "MEDQLAB"), "URLAPIMEDQLAB").AbsoluteUri.TrimEnd('/');
        var (id, rahasia) = (Isian("CONSIDAPIMEDQLAB", "MEDQLAB"), Isian("SECRETKEYAPIMEDQLAB", "MEDQLAB"));
        return (alamat, m =>
        {
            // Khanza mengirim secret key pada X-key; server MEDQLAB memintanya begitu.
            m.Headers.TryAddWithoutValidation("X-cons", id);
            m.Headers.TryAddWithoutValidation("X-key", rahasia);
            m.Headers.TryAddWithoutValidation("X-Time", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture));
            m.Headers.TryAddWithoutValidation("X-Sign", Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(rahasia), Encoding.UTF8.GetBytes(id))));
        });
    }

    /// <summary>MEDQLAB mengenali order dari karakter ke-5 sampai 14 nomor permintaan.</summary>
    private static string NomorMedqlab(string noOrder) =>
        noOrder.Length >= 14 ? noOrder[4..14] : throw new InvalidOperationException("Nomor permintaan terlalu pendek untuk MEDQLAB.");

    private static JsonElement Uraikan(string teks, Lis lis)
    {
        try
        {
            using var doc = JsonDocument.Parse(teks);
            return doc.RootElement.Clone();
        }
        catch (JsonException) { throw new InvalidDataException($"Server {Nama(lis)} memberi jawaban yang tidak dikenal."); }
    }

    private static JsonElement Berhasil(JsonElement akar) => akar.Jalur("metaData.code").Teks() == "200" ? akar
        : throw new InvalidOperationException("MEDQLAB: " + (akar.Jalur("metaData.message").Teks() is { Length: > 0 } p ? p : "permintaan ditolak."));

    private async Task<string> KirimMedqlabAsync(string noOrder)
    {
        var (alamat, kepala) = Medqlab();
        var nomor = NomorMedqlab(noOrder);
        var o = await OrderAsync(noOrder);
        var r = o.Kepala;
        var daftar = new JsonArray();
        foreach (var p in o.Pemeriksaan)
        {
            daftar.Add((JsonNode)new JsonObject { ["id_test"] = p.S("kd_jenis_prw"), ["nama_test"] = p.S("nm_perawatan") });
            foreach (var x in o.Item.Where(x => x.S("kd_jenis_prw") == p.S("kd_jenis_prw")).OrderByDescending(x => Angka(x, "urut")))
                daftar.Add((JsonNode)new JsonObject { ["id_test"] = x.S("id_template"), ["nama_test"] = x.S("Pemeriksaan") });
        }
        var isi = new JsonObject
        {
            ["no_pendaftaran"] = nomor, ["no_rm"] = r.S("no_rkm_medis"), ["nama_pasien"] = r.S("nm_pasien"), ["tempat_lahir"] = r.S("tmp_lahir"),
            ["tgl_lahir"] = r.S("tgl_lahir"), ["jk"] = r.S("jk"), ["alamat"] = r.S("alamat"), ["id_ward"] = o.Ruang, ["ward"] = o.NamaRuang,
            ["id_dokter"] = r.S("dokter_perujuk"), ["nama_dokter"] = r.S("nm_dokter"), ["id_jenis_pasien"] = r.S("kd_pj"),
            ["jenis_pasien"] = r.S("png_jawab"), ["id_penjamin"] = r.S("kd_pj"), ["penjamin"] = r.S("png_jawab"),
            ["cito"] = o.Cito ? "true" : "false", ["diagnose"] = "", ["icd10"] = new JsonArray(), ["order"] = daftar,
        };
        var akar = Berhasil(Uraikan(await PanggilAsync(Lis.Medqlab, HttpMethod.Post, alamat + "/api/v1/saveOrder", isi, kepala), Lis.Medqlab));
        return akar.Jalur("metaData.message").Teks();
    }

    /// <summary>Hasil per <see cref="Kunci"/>; kosong bila alat belum mengirim.</summary>
    public async Task<Dictionary<string, HasilLis>> HasilAsync(Lis lis, string noOrder)
    {
        var hasil = new Dictionary<string, HasilLis>(StringComparer.OrdinalIgnoreCase);
        void Catat(string kunci, string nilai, string rujukan, string keterangan)
        {
            if (kunci.Length > 0) hasil.TryAdd(kunci.Trim(), new(nilai, rujukan, keterangan));
        }
        IEnumerable<JsonElement> Larik(JsonElement e) => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray() : [];

        switch (lis)
        {
            case Lis.VansLab or Lis.Elims or Lis.Slims:
            {
                await using var db = await Db.OpenAsync(DatabaseLis(lis));
                foreach (var x in await db.QueryAsync("SELECT id_template,nilai,nilai_rujukan,keterangan FROM detail_hasil_lab WHERE noorder=@p0", noOrder))
                    Catat(x.S("id_template"), x.S("nilai"), x.S("nilai_rujukan"), x.S("keterangan"));
                break;
            }
            case Lis.Sysmex:
            {
                await using var db = await Db.OpenAsync(DatabaseLis(lis));
                foreach (var x in await db.QueryAsync("SELECT TEST_NM,DATA_TYP,RESULT_VALUE,RESULT_FT,UNIT,FLAG,REF_RANGE FROM RESDT WHERE ONO=@p0", noOrder))
                    Catat(x.S("TEST_NM"), x.S(x.S("DATA_TYP") == "FT" ? "RESULT_FT" : "RESULT_VALUE"), x.S("REF_RANGE"),
                        x.S("FLAG").Replace("LL", "L").Replace("HH", "H"));
                break;
            }
            case Lis.Lica:
            {
                var teks = await PanggilAsync(lis, HttpMethod.Get, $"{Lica()}/get/{Uri.EscapeDataString(noOrder)}", null, KepalaLica());
                foreach (var x in Larik(Uraikan(teks, lis).Isi("tpas")))
                    Catat(x.Isi("tindakan_id").Teks(), x.Isi("hasil").Teks(), x.Isi("nn").Teks(), x.Isi("keterangan").Teks());
                break;
            }
            case Lis.Softmedix:
            {
                var (alamat, user, kunci) = Softmedix();
                var teks = await PanggilAsync(lis, HttpMethod.Get,
                    $"{alamat}/result/{Uri.EscapeDataString(user)}/{Uri.EscapeDataString(kunci)}/{Uri.EscapeDataString(noOrder)}", null, _ => { });
                foreach (var x in Larik(Uraikan(teks, lis).Jalur("response.sampel.result_test")))
                    Catat(x.Isi("test_id").Teks(), x.Isi("hasil").Teks(), x.Isi("nilai_normal").Teks(), x.Isi("flag").Teks().Replace("null", ""));
                break;
            }
            case Lis.Medqlab:
            {
                var (alamat, kepala) = Medqlab();
                var teks = await PanggilAsync(lis, HttpMethod.Get,
                    $"{alamat}/api/v1/getResult/json?no_laboratorium={Uri.EscapeDataString(NomorMedqlab(noOrder))}", null, kepala);
                void Telusuri(JsonElement daftar)
                {
                    foreach (var x in Larik(daftar))
                    {
                        // value_memo mengalahkan value_string, lalu value.
                        var nilai = new[] { "value_memo", "value_string", "value" }.Select(n => x.Isi(n).Teks()).FirstOrDefault(v => v.Length > 0);
                        if (nilai is not null) Catat(x.Isi("testid_simrs").Teks(), nilai, x.Isi("nilai_normal").Teks(), x.Isi("flag").Teks());
                        Telusuri(x.Isi("childs"));
                    }
                }
                Telusuri(Berhasil(Uraikan(teks, lis)).Jalur("response.data.pemeriksaan"));
                break;
            }
            default:
                throw new InvalidOperationException($"{Nama(lis)} tidak menyediakan pengambilan hasil.");
        }
        return hasil;
    }
}
