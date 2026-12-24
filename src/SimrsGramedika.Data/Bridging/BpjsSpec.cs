using System.Globalization;
using System.Text.Json;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

public enum JenisIsian { Teks, Tanggal, Bulan, Tahun, Pilihan, TanggalPcare }

/// <param name="Pilihan">Untuk jenis Pilihan: "nilai=teks yang tampil".</param>
public sealed record IsianBpjs(string Kunci, string Label, JenisIsian Jenis = JenisIsian.Teks, params string[] Pilihan);

/// <param name="Sumber">Jalur JSON per baris; beberapa jalur dipisah "|" digabung dengan spasi. "#" berarti penanda alamat.</param>
public sealed record KolomBpjs(string Sumber, string Judul, Func<string, string>? Ubah = null);

/// <summary>Satu layar baca data BPJS: alamat, isian, letak daftar pada jawaban, dan kolomnya.</summary>
public sealed record BpjsSpec(string Judul, IsianBpjs[] Isian, (string Url, string Penanda)[] Alamat, string Daftar, KolomBpjs[] Kolom)
{
    public LayananBpjs Layanan { get; init; } = LayananBpjs.VClaim;

    /// <summary>Tampilkan tiap data sebagai pasangan Keterangan dan Nilai ke bawah, seperti jendela rujukan Khanza.</summary>
    public bool Tegak { get; init; }

    /// <summary>Lengkapi kolom no_rkm_medis, status_pasien dan no_sep dari database rumah sakit.</summary>
    public bool RujukanLokal { get; init; }

    public string? Keterangan { get; init; }
}

public sealed class BpjsRepository(DatabaseSettings settings, BpjsClient? client = null)
{
    private readonly BpjsClient _client = client ?? new BpjsClient(settings);

    public async Task<List<Row>> CariAsync(BpjsSpec spec, IReadOnlyDictionary<string, string> isian, CancellationToken ct = default)
    {
        _ = KredensialBpjs.Baca(settings, spec.Layanan);
        foreach (var i in spec.Isian)
            if (string.IsNullOrWhiteSpace(isian.GetValueOrDefault(i.Kunci)))
                throw new InvalidOperationException($"{i.Label} harus diisi.");

        var data = new List<(JsonElement Isi, string Penanda)>();
        BpjsException? kosong = null;
        foreach (var (url, penanda) in spec.Alamat)
        {
            try
            {
                var isi = (await _client.GetAsync(spec.Layanan, SusunJalur(url, isian), ct)).Jalur(spec.Daftar);
                if (isi.ValueKind == JsonValueKind.Array) data.AddRange(isi.EnumerateArray().Select(e => (e, penanda)));
                else if (isi.ValueKind == JsonValueKind.Object) data.Add((isi, penanda));
            }
            // 201 berarti data tidak ada; alamat berikutnya (misalnya rawat jalan setelah rawat inap) tetap dicoba.
            catch (BpjsException ex) when (ex.Kode == "201") { kosong ??= ex; }
        }
        if (data.Count == 0 && kosong is not null) throw kosong;

        var baris = data.Select(d => spec.Kolom.ToDictionary(k => k.Sumber, object? (k) => Nilai(k, d.Isi, d.Penanda))).ToList();
        if (spec.RujukanLokal && baris.Count > 0) await LengkapiAsync(baris);
        return spec.Tegak ? Tegakkan(spec, baris) : baris.Select(b => new Row(b)).ToList();
    }

    public static string SusunJalur(string url, IReadOnlyDictionary<string, string> isian) =>
        isian.Aggregate(url, (u, i) => u.Replace("{" + i.Key + "}", Uri.EscapeDataString(i.Value.Trim())));

    private static string Nilai(KolomBpjs kolom, JsonElement isi, string penanda)
    {
        if (kolom.Sumber == "#") return penanda;
        var teks = string.Join(' ', kolom.Sumber.Split('|').Select(j => isi.Jalur(j).Teks()).Where(t => t.Length > 0));
        return kolom.Ubah?.Invoke(teks) ?? teks;
    }

    private static List<Row> Tegakkan(BpjsSpec spec, List<Dictionary<string, object?>> data)
    {
        var hasil = new List<Row>();
        for (var i = 0; i < data.Count; i++)
            foreach (var k in spec.Kolom)
                hasil.Add(new Row(new()
                {
                    ["no"] = data.Count > 1 && k == spec.Kolom[0] ? (i + 1).ToString(CultureInfo.InvariantCulture) : "",
                    ["keterangan"] = k.Judul, ["nilai"] = data[i][k.Sumber],
                }));
        return hasil;
    }

    private async Task LengkapiAsync(List<Dictionary<string, object?>> baris)
    {
        await using var db = await Db.OpenAsync(settings);
        async Task<Dictionary<string, string>> PetaAsync(string sql, string kolom)
        {
            var kunci = baris.Select(b => (string)b[kolom]!).Where(k => k.Length > 0).Distinct().ToArray();
            var peta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var potong in kunci.Chunk(500))
                foreach (var r in await db.QueryAsync(string.Format(CultureInfo.InvariantCulture, sql,
                             string.Join(',', potong.Select((_, i) => $"@p{i}"))), potong.Cast<object?>().ToArray()))
                    peta.TryAdd(r.S("kunci"), r.S("nilai"));
            return peta;
        }
        var rm = await PetaAsync("SELECT no_peserta AS kunci,no_rkm_medis AS nilai FROM pasien WHERE no_peserta IN ({0})", "peserta.noKartu");
        var sep = await PetaAsync("SELECT no_rujukan AS kunci,no_sep AS nilai FROM bridging_sep WHERE no_rujukan IN ({0})", "noKunjungan");
        foreach (var b in baris)
        {
            var noRm = rm.GetValueOrDefault((string)b["peserta.noKartu"]!, "");
            b["no_rkm_medis"] = noRm;
            b["status_pasien"] = noRm.Length > 0 ? "Lama" : "Baru";
            b["no_sep"] = sep.GetValueOrDefault((string)b["noKunjungan"]!, "");
        }
    }
}
