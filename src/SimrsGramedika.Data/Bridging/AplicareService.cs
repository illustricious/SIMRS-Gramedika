using System.Text.Json.Nodes;
using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

public sealed record KamarAplicare(string KodeKelas, string KdBangsal, string NamaBangsal, string Kelas, int Kapasitas, int Tersedia,
    int Pria, int Wanita, int PriaWanita);

/// <summary>Ketersediaan Kamar Aplicare (AplicareKetersediaanKamar).</summary>
public sealed class AplicareService(DatabaseSettings settings, BpjsClient? client = null)
{
    public static readonly string[] Kelas = ["Kelas 1", "Kelas 2", "Kelas 3", "Kelas Utama", "Kelas VIP", "Kelas VVIP"];

    private readonly BpjsClient _client = client ?? new BpjsClient(settings);

    public async Task<List<Row>> DaftarAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT a.*,b.nm_bangsal FROM aplicare_ketersediaan_kamar a JOIN bangsal b ON b.kd_bangsal=a.kd_bangsal
            WHERE CONCAT_WS(' ',a.kode_kelas_aplicare,a.kd_bangsal,b.nm_bangsal,a.kelas) LIKE @p0 ORDER BY b.nm_bangsal,a.kelas
            """, "%" + cari.Trim() + "%");
    }

    public async Task<List<Row>> BangsalAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("SELECT kd_bangsal AS kode,nm_bangsal AS nama FROM bangsal WHERE status='1' AND CONCAT(kd_bangsal,' ',nm_bangsal) LIKE @p0 ORDER BY nm_bangsal",
            "%" + cari.Trim() + "%");
    }

    /// <summary>Jumlah tempat tidur dan yang kosong menurut data kamar rumah sakit.</summary>
    public async Task<(int Kapasitas, int Tersedia)> HitungAsync(string kdBangsal, string kelas)
    {
        await using var db = await Db.OpenAsync(settings);
        const string sql = "SELECT COUNT(*) FROM kamar WHERE statusdata='1' AND kd_bangsal=@p0 AND kelas=@p1";
        return ((int)await db.CountAsync(sql, kdBangsal, kelas), (int)await db.CountAsync(sql + " AND status='KOSONG'", kdBangsal, kelas));
    }

    private static void Periksa(KamarAplicare k)
    {
        if (k.KodeKelas.Length == 0 || k.KdBangsal.Length == 0) throw new InvalidOperationException("Kelas Aplicare dan ruang wajib diisi.");
        if (!Kelas.Contains(k.Kelas)) throw new InvalidOperationException("Kelas kamar tidak dikenal.");
        if (new[] { k.Kapasitas, k.Tersedia, k.Pria, k.Wanita, k.PriaWanita }.Any(n => n < 0))
            throw new InvalidOperationException("Jumlah tidak boleh negatif.");
        if (k.Tersedia > k.Kapasitas) throw new InvalidOperationException("Tersedia melebihi kapasitas.");
    }

    private static JsonObject Isi(KamarAplicare k) => new()
    {
        ["kodekelas"] = k.KodeKelas, ["koderuang"] = k.KdBangsal, ["namaruang"] = k.NamaBangsal, ["kapasitas"] = k.Kapasitas.ToString(),
        ["tersedia"] = k.Tersedia.ToString(), ["tersediapria"] = k.Pria.ToString(), ["tersediawanita"] = k.Wanita.ToString(),
        ["tersediapriawanita"] = k.PriaWanita.ToString(),
    };

    public Task SimpanAsync(KamarAplicare k) => KerjaAsync(k, "create", Isi(k), db => db.ExecAsync("""
        INSERT INTO aplicare_ketersediaan_kamar (kode_kelas_aplicare,kd_bangsal,kelas,kapasitas,tersedia,tersediapria,tersediawanita,tersediapriawanita)
        VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)
        """, k.KodeKelas, k.KdBangsal, k.Kelas, k.Kapasitas, k.Tersedia, k.Pria, k.Wanita, k.PriaWanita));

    /// <summary>Kelas Aplicare, ruang, dan kelas adalah kunci di Aplicare, jadi yang diubah hanya jumlahnya.</summary>
    public Task UbahAsync(KamarAplicare k) => KerjaAsync(k, "update", Isi(k), async db =>
    {
        if (await db.ExecAsync("""
                UPDATE aplicare_ketersediaan_kamar SET kapasitas=@p3,tersedia=@p4,tersediapria=@p5,tersediawanita=@p6,tersediapriawanita=@p7
                WHERE kode_kelas_aplicare=@p0 AND kd_bangsal=@p1 AND kelas=@p2
                """, k.KodeKelas, k.KdBangsal, k.Kelas, k.Kapasitas, k.Tersedia, k.Pria, k.Wanita, k.PriaWanita) == 0)
            throw new InvalidOperationException("Data tidak ditemukan. Untuk kelas atau ruang lain, hapus lalu simpan baru.");
    });

    public Task HapusAsync(KamarAplicare k) => KerjaAsync(k, "delete",
        new() { ["kodekelas"] = k.KodeKelas, ["koderuang"] = k.KdBangsal },
        db => db.ExecAsync("DELETE FROM aplicare_ketersediaan_kamar WHERE kode_kelas_aplicare=@p0 AND kd_bangsal=@p1 AND kelas=@p2",
            k.KodeKelas, k.KdBangsal, k.Kelas));

    /// <summary>Ubah di database dulu (belum di-commit), kirim, lalu commit hanya bila Aplicare menerima.</summary>
    private async Task KerjaAsync(KamarAplicare k, string kerja, JsonObject isi, Func<Db, Task> lokal)
    {
        if (kerja != "delete") Periksa(k);
        _ = KredensialBpjs.Baca(settings, LayananBpjs.Aplicare);
        await using var db = await Db.OpenAsync(settings);
        var ppk = await db.StrAsync("SELECT kode_ppk FROM setting ORDER BY (aktifkan='Yes') DESC,nama_instansi LIMIT 1");
        if (string.IsNullOrWhiteSpace(ppk)) throw new InvalidOperationException("Kode PPK rumah sakit belum diisi di pengaturan.");
        await db.BeginAsync();
        try { await lokal(db); }
        catch (MySqlException ex) { throw new InvalidOperationException($"Data belum bisa disimpan, jadi belum dikirim ke Aplicare. {ex.Message}"); }
        await _client.KirimAsync(HttpMethod.Post, LayananBpjs.Aplicare, $"/rest/bed/{kerja}/{Uri.EscapeDataString(ppk)}", isi);
        try { await db.CommitAsync(); }
        catch (Exception ex) { throw new HasilTidakPastiException($"Aplicare sudah berubah, tetapi data SIMRS gagal diperbarui. ({ex.Message})"); }
    }
}
