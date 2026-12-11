using System.Globalization;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.RekamMedis;

public enum JenisBidang { Teks, Angka, Pilihan, Tanggal, Jam, Lookup }

/// <summary>Satu isian catatan. Bidang tanggal dan jam yang ikut kunci tidak bisa diubah setelah disimpan.</summary>
public sealed record BidangCatatan(string Kolom, string Label, JenisBidang Jenis = JenisBidang.Teks, int Maks = 0,
    string[]? Pilihan = null, bool Wajib = true, string? LookupSql = null);

/// <summary>
/// Catatan per kunjungan rawat inap yang tidak punya kolom pemilik, sehingga tidak masuk FormKlinis:
/// Data HAIs, Klasifikasi Pasien Ranap dan Insiden Keselamatan Pasien (<c>DlgDataHAIs</c>,
/// <c>DlgDataKlasifikasiPasienRanap</c>, <c>DlgDataInsidenKeselamatan</c>).
/// </summary>
public sealed record CatatanRanap(string Tile, string Judul, string Tabel, string Izin, string[] Kunci, BidangCatatan[] Bidang,
    bool BisaUbah, bool KamarOtomatis)
{
    public Func<IReadOnlyDictionary<string, string>, string?>? Periksa { get; init; }

    public static readonly string[] YaTidak = ["TIDAK", "IYA"];

    private static BidangCatatan Angka(string kolom, string label) => new(kolom, label, JenisBidang.Angka, 4);

    public static readonly CatatanRanap Klasifikasi = new("btnKlasifikasiPasienRanap", "Klasifikasi Pasien Ranap",
        "data_klasifikasi_pasien_ranap", "klasifikasi_pasien_ranap", ["tanggal"],
        [
            new("tanggal", "Tanggal", JenisBidang.Tanggal),
            new("Minimal", "Ketergantungan Minimal", JenisBidang.Pilihan, Pilihan: YaTidak),
            new("Partial", "Ketergantungan Partial", JenisBidang.Pilihan, Pilihan: YaTidak),
            new("Total", "Ketergantungan Total", JenisBidang.Pilihan, Pilihan: YaTidak),
        ], BisaUbah: true, KamarOtomatis: true)
    {
        Periksa = isi => new[] { "Minimal", "Partial", "Total" }.All(k => isi.GetValueOrDefault(k) != "IYA")
            ? "Pilih IYA pada salah satu klasifikasi ketergantungan pasien." : null,
    };

    public static readonly CatatanRanap Hais = new("btnDataHAIs", "Data HAIs", "data_HAIs", "data_HAIs", ["tanggal"],
        [
            new("tanggal", "Tanggal", JenisBidang.Tanggal),
            Angka("ETT", "ETT"), Angka("CVL", "CVL"), Angka("IVL", "IVL"), Angka("UC", "UC"), Angka("VAP", "VAP"),
            Angka("IAD", "IAD"), Angka("PLEB", "PLEB"), Angka("ISK", "ISK"), Angka("ILO", "ILO"), Angka("HAP", "HAP"),
            Angka("Tinea", "Tinea"), Angka("Scabies", "Scabies"),
            new("DEKU", "Dekubitus", JenisBidang.Pilihan, Pilihan: ["IYA", "TIDAK"]),
            new("SPUTUM", "Hasil Kultur Sputum", JenisBidang.Teks, 200, Wajib: false),
            new("DARAH", "Hasil Kultur Darah", JenisBidang.Teks, 200, Wajib: false),
            new("URINE", "Hasil Kultur Urine", JenisBidang.Teks, 200, Wajib: false),
            new("ANTIBIOTIK", "Antibiotik", JenisBidang.Teks, 200, Wajib: false),
        ], BisaUbah: true, KamarOtomatis: true);

    public static readonly CatatanRanap Insiden = new("btnInsidenKeselamatanPasien", "Insiden Keselamatan Pasien",
        "insiden_keselamatan_pasien", "insiden_keselamatan_pasien", ["tgl_kejadian", "jam_kejadian"],
        [
            new("tgl_kejadian", "Tanggal Kejadian", JenisBidang.Tanggal),
            new("jam_kejadian", "Jam Kejadian", JenisBidang.Jam),
            new("tgl_lapor", "Tanggal Lapor", JenisBidang.Tanggal),
            new("jam_lapor", "Jam Lapor", JenisBidang.Jam),
            new("kode_insiden", "Insiden", JenisBidang.Lookup,
                LookupSql: "SELECT kode_insiden AS kode,nama_insiden AS nama FROM insiden_keselamatan ORDER BY kode_insiden"),
            new("nip", "Petugas Pelapor", JenisBidang.Lookup,
                LookupSql: "SELECT nip AS kode,nama FROM petugas WHERE status='1' ORDER BY nama"),
            new("lokasi", "Lokasi Kejadian", JenisBidang.Teks, 60),
            new("kronologis", "Kronologis", JenisBidang.Teks, 300),
            new("unit_terkait", "Unit Terkait", JenisBidang.Teks, 60),
            new("akibat", "Akibat", JenisBidang.Teks, 150),
            new("tindakan_insiden", "Tindakan Saat Insiden", JenisBidang.Teks, 150),
            new("identifikasi_masalah", "Identifikasi Masalah", JenisBidang.Teks, 150),
            new("rtl", "Rekomendasi dan Tindak Lanjut", JenisBidang.Teks, 150),
        ], BisaUbah: false, KamarOtomatis: false);

    public static readonly IReadOnlyList<CatatanRanap> Semua = [Klasifikasi, Hais, Insiden];

    public static CatatanRanap? Cari(string? tile) => Semua.FirstOrDefault(c => c.Tile == tile);
}

public sealed class CatatanRanapRepository(DatabaseSettings settings)
{
    private static void Izin(AuthenticatedUser user, CatatanRanap spec)
    {
        if (!user.HasPermission(spec.Izin)) throw new InvalidOperationException("Akun tidak memiliki hak untuk menu ini.");
    }

    /// <summary>Kamar terakhir kunjungan; bayi gabung memakai kamar ibunya, seperti Java.</summary>
    public async Task<string> KamarAsync(string noRawat)
    {
        await using var db = await Db.OpenAsync(settings);
        var induk = await db.StrAsync("SELECT no_rawat FROM ranap_gabung WHERE no_rawat2=@p0 LIMIT 1", noRawat);
        return await db.StrAsync("SELECT IFNULL(kd_kamar,'') FROM kamar_inap WHERE no_rawat=@p0 ORDER BY tgl_masuk DESC,jam_masuk DESC LIMIT 1",
            induk.Length > 0 ? induk : noRawat);
    }

    public async Task<List<(string Kode, string Nama)>> LookupAsync(string sql)
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync(sql)).Select(r => (r.S("kode"), r.S("nama"))).ToList();
    }

    /// <summary>Pesan kesalahan isian, atau <c>null</c> bila sah.</summary>
    public static string? Validasi(CatatanRanap spec, IReadOnlyDictionary<string, string> isi)
    {
        foreach (var b in spec.Bidang)
        {
            var nilai = (isi.GetValueOrDefault(b.Kolom) ?? "").Trim();
            if (nilai.Length == 0)
            {
                if (b.Wajib) return $"{b.Label} wajib diisi.";
                continue;
            }
            switch (b.Jenis)
            {
                case JenisBidang.Angka when !(int.TryParse(nilai, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n <= 9999):
                    return $"{b.Label} harus angka 0-9999.";
                case JenisBidang.Pilihan when !b.Pilihan!.Contains(nilai):
                    return $"{b.Label} tidak sah.";
                case JenisBidang.Tanggal when !DateTime.TryParseExact(nilai, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _):
                    return $"{b.Label} bukan tanggal yang sah.";
                case JenisBidang.Jam when !TimeSpan.TryParseExact(nilai, "hh\\:mm\\:ss", CultureInfo.InvariantCulture, out _):
                    return $"{b.Label} harus berformat jj:mm:dd.";
                case JenisBidang.Teks when b.Maks > 0 && nilai.Length > b.Maks:
                    return $"{b.Label} maksimal {b.Maks} karakter.";
            }
        }
        return spec.Periksa?.Invoke(isi);
    }

    private static object? Nilai(BidangCatatan b, IReadOnlyDictionary<string, string> isi)
    {
        var v = (isi.GetValueOrDefault(b.Kolom) ?? "").Trim();
        return b.Jenis switch
        {
            JenisBidang.Angka => v.Length == 0 ? 0 : int.Parse(v, CultureInfo.InvariantCulture),
            _ => v,
        };
    }

    private static async Task<string> PastikanKunjunganAsync(Db db, string noRawat)
    {
        if (await db.CountAsync("SELECT COUNT(*) FROM reg_periksa WHERE no_rawat=@p0", noRawat) == 0)
            throw new InvalidOperationException("Kunjungan tidak ditemukan.");
        return noRawat;
    }

    public async Task SimpanAsync(AuthenticatedUser user, CatatanRanap spec, string noRawat, IReadOnlyDictionary<string, string> isi)
    {
        Izin(user, spec);
        if (Validasi(spec, isi) is { } salah) throw new InvalidOperationException(salah);
        foreach (var b in spec.Bidang.Where(b => b.Jenis == JenisBidang.Lookup))
        {
            await using var cek = await Db.OpenAsync(settings);
            var ada = (await cek.QueryAsync(b.LookupSql!)).Any(r => r.S("kode") == isi[b.Kolom].Trim());
            if (!ada) throw new InvalidOperationException($"{b.Label} tidak ditemukan.");
        }
        await using var db = await Db.OpenAsync(settings);
        await PastikanKunjunganAsync(db, noRawat);
        var kolom = new List<string> { "no_rawat" };
        var args = new List<object?> { noRawat };
        foreach (var b in spec.Bidang) { kolom.Add(b.Kolom); args.Add(Nilai(b, isi)); }
        if (spec.KamarOtomatis)
        {
            var kamar = await KamarAsync(noRawat);
            if (kamar.Length == 0) throw new InvalidOperationException("Kunjungan ini belum punya kamar rawat inap.");
            kolom.Add("kd_kamar"); args.Add(kamar);
        }
        var sql = $"INSERT INTO {spec.Tabel}({string.Join(',', kolom)}) VALUES({string.Join(',', kolom.Select((_, i) => "@p" + i))})";
        try { await db.ExecAsync(sql, [.. args]); }
        catch (MySqlConnector.MySqlException e) when (e.ErrorCode == MySqlConnector.MySqlErrorCode.DuplicateKeyEntry)
        {
            throw new InvalidOperationException("Data untuk kunjungan dan tanggal itu sudah ada.");
        }
    }

    public async Task UbahAsync(AuthenticatedUser user, CatatanRanap spec, string noRawat, IReadOnlyDictionary<string, string> isi)
    {
        Izin(user, spec);
        if (!spec.BisaUbah) throw new InvalidOperationException("Data ini tidak bisa diubah.");
        if (Validasi(spec, isi) is { } salah) throw new InvalidOperationException(salah);
        var ubah = spec.Bidang.Where(b => !spec.Kunci.Contains(b.Kolom)).ToList();
        var args = new List<object?>();
        foreach (var b in ubah) args.Add(Nilai(b, isi));
        var set = string.Join(',', ubah.Select((b, i) => $"{b.Kolom}=@p{i}"));
        args.Add(noRawat);
        var where = $"no_rawat=@p{args.Count - 1}";
        foreach (var k in spec.Kunci)
        {
            args.Add(Nilai(spec.Bidang.First(b => b.Kolom == k), isi));
            where += $" AND {k}=@p{args.Count - 1}";
        }
        await using var db = await Db.OpenAsync(settings);
        if (await db.ExecAsync($"UPDATE {spec.Tabel} SET {set} WHERE {where}", [.. args]) == 0)
            throw new InvalidOperationException("Data tidak ditemukan.");
    }

    public async Task HapusAsync(AuthenticatedUser user, CatatanRanap spec, string noRawat, IReadOnlyDictionary<string, string> kunci)
    {
        Izin(user, spec);
        var args = new List<object?> { noRawat };
        var where = "no_rawat=@p0";
        foreach (var k in spec.Kunci)
        {
            args.Add(Nilai(spec.Bidang.First(b => b.Kolom == k), kunci));
            where += $" AND {k}=@p{args.Count - 1}";
        }
        await using var db = await Db.OpenAsync(settings);
        if (await db.ExecAsync($"DELETE FROM {spec.Tabel} WHERE {where}", [.. args]) == 0)
            throw new InvalidOperationException("Data tidak ditemukan.");
    }
}
