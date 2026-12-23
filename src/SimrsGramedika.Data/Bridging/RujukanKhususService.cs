using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

public sealed record KodeNama(string Kode, string Nama);

/// <summary>Rujukan khusus VClaim (BPJSRujukanKhusus).</summary>
public sealed class RujukanKhususService(DatabaseSettings settings, string kodePetugas, BpjsClient? client = null)
{
    public const string Izin = "bpjs_rujukan_khusus";

    private readonly BpjsClient _client = client ?? new BpjsClient(settings);
    private readonly string _petugas = kodePetugas.Replace(" ", "") is { Length: >= 9 } p ? p[..9] : kodePetugas;

    /// <param name="jenis">"diagnosa" atau "procedure".</param>
    public async Task<List<Row>> ReferensiAsync(string jenis, string cari)
    {
        if (cari.Trim().Length == 0) throw new InvalidOperationException("Isi kata pencarian.");
        var isi = (await _client.GetAsync(LayananBpjs.VClaim, $"/referensi/{jenis}/{Uri.EscapeDataString(cari.Trim())}")).Isi(jenis);
        return isi.ValueKind != JsonValueKind.Array ? [] : isi.EnumerateArray()
            .Select(e => new Row(new() { ["kode"] = e.Isi("kode").Teks(), ["nama"] = e.Isi("nama").Teks() })).ToList();
    }

    /// <param name="diagnosa">Yang pertama diagnosa primer, sisanya sekunder.</param>
    public async Task SimpanAsync(string noRujukan, IReadOnlyList<KodeNama> diagnosa, IReadOnlyList<KodeNama> prosedur)
    {
        noRujukan = noRujukan.Trim();
        if (noRujukan.Length == 0) throw new InvalidOperationException("No.Rujukan tidak boleh kosong.");
        if (diagnosa.Count == 0) throw new InvalidOperationException("Diagnosa primer belum dipilih.");
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        await using var db = await Db.OpenAsync(settings);
        await db.WithNamedLockAsync($"simrs.khusus.{db.Conn.Database}.{noRujukan}", "Rujukan ini sedang diproses di komputer lain.", async () =>
        {
            var pasien = await db.FirstAsync("""
                SELECT s.no_kartu,s.nama_pasien FROM bridging_rujukan_bpjs r JOIN bridging_sep s ON s.no_sep=r.no_sep WHERE r.no_rujukan=@p0
                """, noRujukan) ?? throw new InvalidOperationException("No.Rujukan belum tercatat di Data Rujukan Keluar, jadi belum dikirim ke BPJS.");
            if (await db.CountAsync("SELECT COUNT(*) FROM bridging_rujukan_bpjs_khusus WHERE no_rujukan=@p0", noRujukan) > 0)
                throw new InvalidOperationException("Rujukan ini sudah punya rujukan khusus.");

            JsonArray Daftar(IEnumerable<string> kode) => new([.. kode.Select(k => (JsonNode)new JsonObject { ["kode"] = k })]);
            var jawab = await _client.KirimAsync(HttpMethod.Post, LayananBpjs.VClaim, "/Rujukan/Khusus/insert", new JsonObject
            {
                ["noRujukan"] = noRujukan,
                ["diagnosa"] = Daftar(diagnosa.Select((d, i) => (i == 0 ? "P;" : "S;") + d.Kode)),
                ["procedure"] = Daftar(prosedur.Select(p => p.Kode)),
                ["user"] = _petugas,
            });
            try
            {
                object? Tgl(string k) =>
                    DateOnly.TryParseExact(jawab.Jalur("rujukan." + k).Teks(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
                        ? t.ToDateTime(TimeOnly.MinValue) : null;
                await db.BeginAsync();
                await db.ExecAsync("INSERT INTO bridging_rujukan_bpjs_khusus (no_rujukan,nokapst,nmpst,tglrujukan_awal,tglrujukan_berakhir) VALUES (@p0,@p1,@p2,@p3,@p4)",
                    noRujukan, pasien.S("no_kartu"), pasien.S("nama_pasien"), Tgl("tglrujukan_awal"), Tgl("tglrujukan_berakhir"));
                for (var i = 0; i < diagnosa.Count; i++)
                    await db.ExecAsync("INSERT INTO bridging_rujukan_bpjs_khusus_diagnosa (no_rujukan,status,kode_diagnosa,nama_diagnosa) VALUES (@p0,@p1,@p2,@p3)",
                        noRujukan, i == 0 ? "P" : "S", diagnosa[i].Kode, diagnosa[i].Nama);
                foreach (var p in prosedur)
                    await db.ExecAsync("INSERT INTO bridging_rujukan_bpjs_khusus_prosedur (no_rujukan,kode_prosedur,nama_prosedur) VALUES (@p0,@p1,@p2)",
                        noRujukan, p.Kode, p.Nama);
                await db.CommitAsync();
            }
            catch (Exception ex)
            {
                throw new HasilTidakPastiException($"Rujukan khusus {noRujukan} SUDAH TERBIT di BPJS, tetapi gagal disimpan di SIMRS. Jangan kirim ulang. ({ex.Message})");
            }
            finally { await db.DisposeTxAsync(); }
        });
    }

    public async Task HapusAsync(string noRujukan)
    {
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        await using var db = await Db.OpenAsync(settings);
        var r = await db.FirstAsync("SELECT tglrujukan_awal FROM bridging_rujukan_bpjs_khusus WHERE no_rujukan=@p0", noRujukan)
            ?? throw new InvalidOperationException("Data tidak ditemukan. Tampilkan ulang datanya.");
        if (r.Dt("tglrujukan_awal") is not { Year: > 1 } tgl) throw new InvalidOperationException("Tanggal awal rujukan kosong, idRujukan tidak bisa dicari di BPJS.");
        var daftar = (await _client.GetAsync(LayananBpjs.VClaim, $"/Rujukan/Khusus/List/Bulan/{tgl.Month}/Tahun/{tgl.Year}")).Isi("rujukan");
        var id = daftar.ValueKind != JsonValueKind.Array ? "" : daftar.EnumerateArray()
            .Where(e => e.Isi("norujukan").Teks() == noRujukan).Select(e => e.Isi("idrujukan").Teks()).FirstOrDefault() ?? "";
        if (id.Length == 0) throw new InvalidOperationException("Rujukan khusus ini tidak ada di daftar BPJS, jadi tidak ada yang dihapus.");

        await db.BeginAsync();
        foreach (var tabel in new[] { "bridging_rujukan_bpjs_khusus_diagnosa", "bridging_rujukan_bpjs_khusus_prosedur", "bridging_rujukan_bpjs_khusus" })
            await db.ExecAsync($"DELETE FROM {tabel} WHERE no_rujukan=@p0", noRujukan);
        try
        {
            await _client.KirimAsync(HttpMethod.Delete, LayananBpjs.VClaim, "/Rujukan/Khusus/delete", new()
            {
                ["request"] = new JsonObject { ["t_rujukan"] = new JsonObject { ["idRujukan"] = id, ["noRujukan"] = noRujukan, ["user"] = _petugas } },
            });
        }
        catch (HasilTidakPastiException ex)
        {
            throw new HasilTidakPastiException($"{ex.Message} Rujukan khusus {noRujukan} mungkin sudah terhapus di BPJS, data SIMRS belum berubah.");
        }
        try { await db.CommitAsync(); }
        catch (Exception ex) { throw new HasilTidakPastiException($"Rujukan khusus {noRujukan} sudah terhapus di BPJS, tetapi data SIMRS gagal diperbarui. ({ex.Message})"); }
    }

    public async Task<List<Row>> DaftarAsync(DateOnly dari, DateOnly sampai, string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT no_rujukan,nokapst,nmpst,tglrujukan_awal,tglrujukan_berakhir FROM bridging_rujukan_bpjs_khusus
            WHERE tglrujukan_awal BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',no_rujukan,nokapst,nmpst) LIKE @p2 ORDER BY tglrujukan_awal
            """, dari.ToDateTime(TimeOnly.MinValue), sampai.ToDateTime(TimeOnly.MinValue), "%" + cari.Trim() + "%");
    }
}
