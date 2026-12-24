using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Hasil baca radiolog dari RIS FUJI untuk satu pemeriksaan.</summary>
public sealed record EksposiRis(string Proyeksi, string Kv, string Mas, string Ffd, string Bsf, string Inak, string JmlPenyinaran, string Dosis);

public sealed record HasilRis(string Ekspertise, IReadOnlyDictionary<string, EksposiRis> Eksposi);

/// <summary>Bridging radiologi mengikuti DlgCariPermintaanRadiologi, ApiCareStream, dan DlgPeriksaRadiologi.tampilFuji.</summary>
public sealed class RisRadiologiService(DatabaseSettings settings, HttpClient? http = null)
{
    private readonly HttpClient _http = http ?? Integrasi.Http;

    private string Isian(string kunci, string nama) =>
        settings.KhanzaProperties.GetValueOrDefault(kunci, "").Trim() is { Length: > 0 } v ? v
            : throw new InvalidOperationException($"Setelan {nama} belum lengkap: {kunci}. Impor database.xml Khanza lewat Pengaturan Koneksi.");

    private DatabaseSettings Fuji() => new()
    {
        Host = Isian("HOSTFUJI", "RIS FUJI"), Database = Isian("DATABASEFUJI", "RIS FUJI"), User = Isian("USERFUJI", "RIS FUJI"),
        Port = int.TryParse(Isian("PORTFUJI", "RIS FUJI"), out var port) ? port
            : throw new InvalidOperationException("Setelan RIS FUJI belum lengkap: PORTFUJI."),
        Password = settings.KhanzaProperties.GetValueOrDefault("PASFUJI", ""),
    };

    private async Task<IReadOnlyList<Row>> OrderAsync(string noOrder)
    {
        await using var db = await Db.OpenAsync(settings);
        var rows = await db.QueryAsync("""
            SELECT q.noorder,q.no_rawat,r.no_rkm_medis,p.nm_pasien,p.jk,DATE_FORMAT(p.tgl_lahir,'%Y-%m-%d') AS tgl_lahir,p.no_tlp,p.alamat,
                   DATE_FORMAT(q.tgl_permintaan,'%Y-%m-%d') AS tgl_permintaan,TIME_FORMAT(q.jam_permintaan,'%H:%i:%s') AS jam_permintaan,
                   d.nm_dokter,q.status,u.nm_poli,
                   (SELECT b.nm_bangsal FROM kamar_inap i JOIN kamar k ON k.kd_kamar=i.kd_kamar JOIN bangsal b ON b.kd_bangsal=k.kd_bangsal
                     WHERE i.no_rawat=r.no_rawat ORDER BY i.tgl_masuk DESC,i.jam_masuk DESC LIMIT 1) AS nm_bangsal,
                   (SELECT x.nm_dokter FROM set_pjlab s JOIN dokter x ON x.kd_dokter=s.kd_dokterrad LIMIT 1) AS dokter_rad,
                   q.informasi_tambahan,q.diagnosa_klinis,j.kd_jenis_prw,j.nm_perawatan,j.bagian_rs,j.bhp,j.tarif_perujuk,j.tarif_tindakan_dokter,
                   j.tarif_tindakan_petugas,j.kso,j.menejemen,j.total_byr
            FROM permintaan_radiologi q JOIN reg_periksa r ON r.no_rawat=q.no_rawat JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
            JOIN dokter d ON d.kd_dokter=q.dokter_perujuk LEFT JOIN poliklinik u ON u.kd_poli=r.kd_poli
            JOIN permintaan_pemeriksaan_radiologi x ON x.noorder=q.noorder JOIN jns_perawatan_radiologi j ON j.kd_jenis_prw=x.kd_jenis_prw
            WHERE q.noorder=@p0 ORDER BY j.kd_jenis_prw
            """, noOrder);
        return rows.Count > 0 ? rows : throw new InvalidOperationException("Permintaan radiologi atau pemeriksaannya tidak ditemukan.");
    }

    /// <summary>RIS FUJI menyimpan nomor permintaan tanpa awalan PR.</summary>
    private static string NomorFuji(string noOrder) => noOrder.Replace("PR", "");

    private static string Ruang(Row r) => r.S("status") == "ranap" ? r.S("nm_bangsal") : r.S("nm_poli");

    public async Task KirimFujiAsync(string noOrder)
    {
        var tujuan = Fuji();
        var order = await OrderAsync(noOrder);
        await using var db = await Db.OpenAsync(tujuan);
        // Kolom order_in tidak diketahui; diisi berurutan seperti Khanza. Kolom ke-3 memuat nomor permintaan.
        var kolom = await db.StrAsync(
            "SELECT COLUMN_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='order_in' AND ORDINAL_POSITION=3");
        if (string.IsNullOrEmpty(kolom)) throw new InvalidOperationException("Tabel order_in tidak ditemukan di database RIS FUJI.");
        if (await db.CountAsync($"SELECT COUNT(*) FROM order_in WHERE `{kolom}`=@p0", NomorFuji(noOrder)) > 0)
            throw new InvalidOperationException($"Permintaan {noOrder} sudah ada di RIS FUJI.");
        foreach (var r in order)
            await db.ExecAsync($"INSERT INTO order_in VALUES ({string.Join(',', Enumerable.Range(0, 22).Select(i => "@p" + i))},'0')",
                $"{r.S("tgl_permintaan")} {r.S("jam_permintaan")}", r.S("no_rkm_medis"), NomorFuji(noOrder), r.S("no_rawat"), r.S("nm_pasien"),
                r.S("tgl_lahir"), r.S("jk") == "L" ? "M" : "F", r.S("nm_dokter"), r.S("dokter_rad"), Ruang(r), r.S("kd_jenis_prw"),
                r.S("nm_perawatan"), r["bagian_rs"], r["bhp"], r["tarif_perujuk"], r["tarif_tindakan_dokter"], r["tarif_tindakan_petugas"],
                r["kso"], r["menejemen"], r["total_byr"], r.S("informasi_tambahan"), r.S("diagnosa_klinis"));
    }

    public async Task KirimCareStreamAsync(string noOrder)
    {
        var alamat = Integrasi.Alamat(Isian("URLCARESTREAM", "RIS Care Stream"), "URLCARESTREAM").AbsoluteUri.TrimEnd('/') + "/putOrder/";
        foreach (var r in await OrderAsync(noOrder))
        {
            var kode = r.S("kd_jenis_prw");
            var isi = new JsonObject
            {
                ["Order"] = new JsonObject
                {
                    ["patient"] = new JsonObject
                    {
                        ["id"] = r.S("no_rkm_medis"), ["first_name"] = r.S("nm_pasien"), ["middle_name"] = "", ["last_name"] = "",
                        ["sex"] = r.S("jk") == "L" ? "M" : "F", ["birthDate"] = r.S("tgl_lahir"), ["phone"] = r.S("no_tlp"), ["address"] = r.S("alamat"),
                        ["height"] = "", ["weight"] = "",
                        ["priority"] = r.S("informasi_tambahan").Contains("cito", StringComparison.OrdinalIgnoreCase) ? "CITO" : "",
                        ["department"] = Ruang(r),
                    },
                    ["order"] = new JsonObject
                    {
                        ["id"] = noOrder, ["serviceCode"] = kode, ["serviceName"] = r.S("nm_perawatan"), ["status"] = "NEW",
                        ["orderDate"] = $"{r.S("tgl_permintaan")} {r.S("jam_permintaan")}", ["doctor"] = r.S("nm_dokter"),
                        ["modality"] = kode.Length > 2 ? kode[..2] : kode, ["clinicalDiagnosis"] = r.S("diagnosa_klinis"),
                    },
                },
            };
            try
            {
                using var jawab = await _http.PostAsync(alamat, new StringContent(isi.ToJsonString(), Encoding.UTF8, "application/json"));
                if (!jawab.IsSuccessStatusCode)
                    throw new InvalidOperationException($"Server RIS Care Stream menolak {kode} (HTTP {(int)jawab.StatusCode}).");
            }
            catch (HttpRequestException) { throw new InvalidOperationException($"Koneksi ke server RIS Care Stream terputus saat mengirim {kode}."); }
            catch (TaskCanceledException)
            {
                throw new InvalidOperationException($"Server RIS Care Stream tidak menjawab untuk {kode}. Periksa di RIS sebelum mengirim ulang.");
            }
        }
    }

    public async Task<HasilRis> HasilFujiAsync(string noOrder)
    {
        await using var db = await Db.OpenAsync(Fuji());
        var nomor = NomorFuji(noOrder);
        var eksposi = new Dictionary<string, EksposiRis>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in await db.QueryAsync(
            "SELECT kode_tindakan,proyeksi,kV,mAS,FFD,BSF,inak,jml_penyinaran,dosis FROM order_out WHERE no_rontgen=@p0", nomor))
        {
            string S(string k) => Convert.ToString(r[k], CultureInfo.InvariantCulture) ?? "";
            eksposi.TryAdd(r.S("kode_tindakan"), new(S("proyeksi"), S("kV"), S("mAS"), S("FFD"), S("BSF"), S("inak"), S("jml_penyinaran"), S("dosis")));
        }
        var baca = await db.FirstAsync("SELECT expertise_finding,expertise_conclusion,expertise_bookmark FROM order_out WHERE no_rontgen=@p0 LIMIT 1", nomor);
        var ekspertise = baca is null ? "" :
            $"Finding : {baca.S("expertise_finding")}, Konklusi : {baca.S("expertise_conclusion")}, Bookmark : {baca.S("expertise_bookmark")}";
        // Seperti Khanza: tandai sudah diambil.
        if (eksposi.Count > 0) await db.ExecAsync("UPDATE order_out SET statusupdate='1' WHERE no_rontgen=@p0", nomor);
        return new(ekspertise, eksposi);
    }
}
