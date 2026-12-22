using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Farmasi;

public sealed record BarisStokDiminta(string Kode, double Jumlah, string Aturan, IReadOnlyCollection<int> Jam);

/// <summary>
/// Permintaan stok obat di samping tempat tidur pasien rawat inap (DlgPermintaanStokPasien). Stok baru bergerak saat
/// Farmasi memvalidasinya di layar Permintaan Stok Obat Pasien.
/// </summary>
public sealed class PermintaanStokInput(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "permintaan_stok_obat_pasien";

    public async Task<List<Row>> CariObatAsync(string kata)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT b.kode_brng kode,b.nama_brng nama,s.satuan FROM databarang b LEFT JOIN kodesatuan s ON s.kode_sat=b.kode_sat
            WHERE b.status='1' AND (b.kode_brng LIKE @p0 OR b.nama_brng LIKE @p0) ORDER BY b.nama_brng LIMIT 100
            """, "%" + kata.Trim() + "%");
    }

    /// <summary>Isi permintaan yang belum divalidasi, untuk diubah.</summary>
    public async Task<(string NoRawat, string Dokter, string NamaDokter, List<(BarisStokDiminta Isi, string Nama, string Satuan)> Baris)> BacaAsync(string nomor)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        var h = await db.FirstAsync("""
            SELECT h.no_rawat,h.kd_dokter,d.nm_dokter,h.status FROM permintaan_stok_obat_pasien h
            LEFT JOIN dokter d ON d.kd_dokter=h.kd_dokter WHERE h.no_permintaan=@p0
            """, nomor) ?? throw new InvalidOperationException("Permintaan tidak ditemukan.");
        if (h.S("status") != "Belum") throw new InvalidOperationException("Permintaan sudah divalidasi Farmasi.");
        var rows = await db.QueryAsync("""
            SELECT x.*,b.nama_brng,s.satuan FROM detail_permintaan_stok_obat_pasien x
            LEFT JOIN databarang b ON b.kode_brng=x.kode_brng LEFT JOIN kodesatuan s ON s.kode_sat=b.kode_sat
            WHERE x.no_permintaan=@p0 ORDER BY b.nama_brng
            """, nomor);
        return (h.S("no_rawat"), h.S("kd_dokter"), h.S("nm_dokter"), rows.Select(r => (new BarisStokDiminta(r.S("kode_brng"), r.D("jml"), r.S("aturan_pakai"),
            Enumerable.Range(0, 24).Where(j => r.S($"jam{j:00}") == "true").ToArray()), r.S("nama_brng"), r.S("satuan"))).ToList());
    }

    /// <summary>Membuat permintaan baru, atau mengganti isi permintaan <paramref name="ubah"/> yang belum divalidasi.</summary>
    public async Task<string> SimpanAsync(string noRawat, string kdDokter, IReadOnlyList<BarisStokDiminta> baris, string? ubah = null)
    {
        PastikanIzin();
        if (kdDokter.Length == 0) throw new ArgumentException("Pilih dokter peminta.");
        if (baris.Count == 0) throw new ArgumentException("Belum ada obat yang diminta.");
        if (baris.Select(b => b.Kode).Distinct(StringComparer.OrdinalIgnoreCase).Count() != baris.Count)
            throw new ArgumentException("Satu obat hanya boleh satu baris.");
        if (baris.Any(b => b.Jumlah <= 0 || b.Aturan.Trim().Length is 0 or > 150 || b.Jam.Any(j => j is < 0 or > 23)))
            throw new ArgumentException("Isi jumlah positif, aturan pakai, dan jam antara 0 sampai 23.");

        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("""
            SET SESSION sql_mode=TRIM(BOTH ',' FROM REPLACE(REPLACE(CONCAT(',',@@SESSION.sql_mode,','),
                ',NO_ZERO_DATE,',','),',NO_ZERO_IN_DATE,',','))
            """);
        await db.BeginAsync();
        if (await db.FirstAsync("SELECT no_rawat FROM reg_periksa WHERE no_rawat=@p0 AND status_lanjut='Ranap' FOR UPDATE", noRawat) is null)
            throw new InvalidOperationException("Kunjungan rawat inap tidak ditemukan.");
        if (await TagihanKunjungan.SudahDitagihAsync(db, noRawat))
            throw new InvalidOperationException("Billing sudah terverifikasi. Hubungi kasir.");
        if (await db.CountAsync("SELECT COUNT(*) FROM dokter WHERE kd_dokter=@p0", kdDokter) == 0)
            throw new ArgumentException("Dokter tidak terdaftar.");
        var waktu = Convert.ToDateTime(await db.ScalarAsync("SELECT NOW()"));
        var nomor = ubah ?? await db.AutoNomorAsync(
            "SELECT IFNULL(MAX(CONVERT(RIGHT(no_permintaan,4),SIGNED)),0) FROM permintaan_stok_obat_pasien WHERE tgl_permintaan=@p0",
            "SP" + waktu.ToString("yyyyMMdd"), 4, waktu.Date);
        if (ubah is null)
            await db.ExecAsync("""
                INSERT INTO permintaan_stok_obat_pasien(no_permintaan,tgl_permintaan,jam,no_rawat,kd_dokter,status,tgl_validasi,jam_validasi)
                VALUES(@p0,@p1,@p2,@p3,@p4,'Belum','0000-00-00','00:00:00')
                """, nomor, waktu.Date, waktu.TimeOfDay, noRawat, kdDokter);
        else
        {
            if (await db.FirstAsync("SELECT no_permintaan FROM permintaan_stok_obat_pasien WHERE no_permintaan=@p0 AND no_rawat=@p1 AND status='Belum' FOR UPDATE", ubah, noRawat) is null)
                throw new InvalidOperationException("Permintaan sudah divalidasi atau dihapus. Muat ulang daftar.");
            await db.ExecAsync("UPDATE permintaan_stok_obat_pasien SET kd_dokter=@p1 WHERE no_permintaan=@p0", ubah, kdDokter);
            await db.ExecAsync("DELETE FROM detail_permintaan_stok_obat_pasien WHERE no_permintaan=@p0", ubah);
        }
        var kolomJam = string.Join(",", Enumerable.Range(0, 24).Select(h => $"jam{h:00}"));
        var isiJam = string.Join(",", Enumerable.Range(4, 24).Select(x => $"@p{x}"));
        foreach (var b in baris)
        {
            var jam = Enumerable.Range(0, 24).Select(h => (object?)(b.Jam.Contains(h) ? "true" : "false")).ToArray();
            if (await db.ExecAsync($"""
                    INSERT INTO detail_permintaan_stok_obat_pasien(no_permintaan,kode_brng,jml,aturan_pakai,{kolomJam})
                    SELECT @p0,kode_brng,@p2,@p3,{isiJam} FROM databarang WHERE kode_brng=@p1 AND status='1'
                    """, [nomor, b.Kode, b.Jumlah, b.Aturan.Trim(), .. jam]) != 1)
                throw new InvalidOperationException($"Obat {b.Kode} sudah tidak tersedia.");
        }
        await db.CommitAsync();
        return nomor;
    }

    private void PastikanIzin()
    {
        if (!user.HasPermission(Izin)) throw new InvalidOperationException("Akun tidak memiliki hak permintaan stok obat pasien.");
    }
}
