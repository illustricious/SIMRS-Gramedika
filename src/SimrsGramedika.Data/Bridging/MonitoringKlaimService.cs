using System.Globalization;
using System.Text.Json;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Monitoring verifikasi klaim (BPJSMonitoringKlaim): klaim per tanggal SEP, dilengkapi data SEP lokal.</summary>
public sealed class MonitoringKlaimService(DatabaseSettings settings, BpjsClient? client = null)
{
    private readonly BpjsClient _client = client ?? new BpjsClient(settings);

    /// <param name="jenis">0 semua, 1 rawat inap, 2 rawat jalan.</param>
    /// <param name="status">0 semua, 1 proses, 2 pending, 3 klaim.</param>
    public async Task<List<Row>> CariAsync(DateOnly dari, DateOnly sampai, int jenis, int status, string cari, IProgress<string>? kemajuan = null)
    {
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        await using var db = await Db.OpenAsync(settings);
        var tanggal = await db.QueryAsync("SELECT DISTINCT tglsep FROM bridging_sep WHERE tglsep BETWEEN @p0 AND @p1 ORDER BY tglsep",
            dari.ToDateTime(TimeOnly.MinValue), sampai.ToDateTime(TimeOnly.MinValue));
        var hasil = new List<Row>();
        foreach (var t in tanggal)
        {
            var hari = t.Dt("tglsep")!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            kemajuan?.Report($"Mengambil klaim tanggal {hari}...");
            foreach (var j in jenis == 0 ? new[] { 1, 2 } : [jenis])
                foreach (var s in status == 0 ? new[] { 1, 2, 3 } : [status])
                {
                    JsonElement klaim;
                    try { klaim = (await _client.GetAsync(LayananBpjs.VClaim, $"/Monitoring/Klaim/Tanggal/{hari}/JnsPelayanan/{j}/Status/{s}")).Isi("klaim"); }
                    catch (BpjsException ex) when (ex.Kode == "201") { continue; }
                    if (klaim.ValueKind != JsonValueKind.Array) continue;
                    foreach (var k in klaim.EnumerateArray())
                        if (await BarisAsync(db, k) is { } baris && Cocok(baris, cari)) hasil.Add(new Row(baris));
                }
        }
        return hasil;
    }

    private static bool Cocok(Dictionary<string, object?> baris, string cari) =>
        cari.Trim().Length == 0 || baris.Values.Any(v => Convert.ToString(v, CultureInfo.InvariantCulture)!.Contains(cari.Trim(), StringComparison.OrdinalIgnoreCase));

    private static async Task<Dictionary<string, object?>?> BarisAsync(Db db, JsonElement k)
    {
        var sep = await db.FirstAsync("""
            SELECT no_sep,no_rawat,nomr,nama_pasien,no_kartu,tglsep,IF(jnspelayanan='1','Rawat Inap','Rawat Jalan') AS jenis,
                   diagawal,nmdiagnosaawal,nmpolitujuan,klsrawat FROM bridging_sep WHERE no_sep=@p0
            """, k.Jalur("noSEP").Teks());
        if (sep is null) return null;
        var baris = new[] { "no_sep", "no_rawat", "nomr", "nama_pasien", "no_kartu", "tglsep", "jenis", "diagawal", "nmdiagnosaawal", "nmpolitujuan", "klsrawat" }
            .ToDictionary(n => n, n => sep[n]);
        decimal Biaya(string n) => decimal.TryParse(k.Jalur("biaya." + n).Teks(), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0;
        baris["inacbg"] = (k.Jalur("Inacbg.kode").Teks() + " " + k.Jalur("Inacbg.nama").Teks()).Trim();
        baris["status"] = k.Jalur("status").Teks();
        baris["nofpk"] = k.Jalur("noFPK").Teks();
        baris["pengajuan"] = Biaya("byPengajuan");
        baris["disetujui"] = Biaya("bySetujui");
        baris["gruper"] = Biaya("byTarifGruper");
        baris["tarifrs"] = Biaya("byTarifRS");
        baris["topup"] = Biaya("byTopup");
        baris["selisih"] = Biaya("bySetujui") - Biaya("byTopup") - Biaya("byTarifRS");
        return baris;
    }
}
