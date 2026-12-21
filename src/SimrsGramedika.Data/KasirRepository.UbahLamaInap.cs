using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;

namespace SimrsGramedika.Data;

/// <summary>Satu baris kamar_inap untuk layar Ubah Lama Inap. Tanggal dan jam keluar kosong bila pasien masih di kamar.</summary>
public sealed record KamarInapUbah(
    string KdKamar, string Bangsal, DateTime TglMasuk, TimeSpan JamMasuk, DateTime? TglKeluar, TimeSpan? JamKeluar,
    decimal Lama, decimal Tarif, decimal Total);

/// <summary>Isian baru untuk satu baris; kunci asal (kamar, tanggal dan jam masuk) dipakai untuk mencari barisnya.</summary>
public sealed record UbahKamarInap(
    string KdKamar, DateTime TglMasukAsal, TimeSpan JamMasukAsal,
    DateTime TglMasuk, TimeSpan JamMasuk, DateTime? TglKeluar, TimeSpan? JamKeluar, decimal Lama);

public partial class KasirRepository
{
    private sealed record KamarInapMentah(
        string KdKamar, string Bangsal, string TglMasuk, string JamMasuk, string? TglKeluar, string? JamKeluar,
        decimal Lama, decimal Tarif, decimal Total);

    public const decimal LamaInapTerbesar = 3650m;

    public async Task<IReadOnlyList<KamarInapUbah>> DaftarKamarInapUbahAsync(string noRawat, CancellationToken ct = default)
    {
        var mentah = await db.Database.SqlQueryRaw<KamarInapMentah>("""
            SELECT k.kd_kamar AS KdKamar,b.nm_bangsal AS Bangsal,
                   DATE_FORMAT(k.tgl_masuk,'%Y-%m-%d') AS TglMasuk,TIME_FORMAT(k.jam_masuk,'%H:%i:%s') AS JamMasuk,
                   DATE_FORMAT(NULLIF(k.tgl_keluar,'0000-00-00'),'%Y-%m-%d') AS TglKeluar,
                   TIME_FORMAT(IF(k.tgl_keluar IS NULL OR k.tgl_keluar='0000-00-00',NULL,k.jam_keluar),'%H:%i:%s') AS JamKeluar,
                   CAST(COALESCE(k.lama,0) AS DECIMAL(20,4)) AS Lama,CAST(COALESCE(k.trf_kamar,0) AS DECIMAL(20,4)) AS Tarif,
                   CAST(COALESCE(k.ttl_biaya,0) AS DECIMAL(20,4)) AS Total
            FROM kamar_inap k JOIN kamar m ON m.kd_kamar=k.kd_kamar JOIN bangsal b ON b.kd_bangsal=m.kd_bangsal
            WHERE k.no_rawat={0} ORDER BY k.tgl_masuk,k.jam_masuk
            """, noRawat).ToListAsync(ct);
        return mentah.Select(m => new KamarInapUbah(m.KdKamar, m.Bangsal,
            DateTime.ParseExact(m.TglMasuk, "yyyy-MM-dd", CultureInfo.InvariantCulture), TimeSpan.Parse(m.JamMasuk, CultureInfo.InvariantCulture),
            m.TglKeluar is null ? null : DateTime.ParseExact(m.TglKeluar, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            m.JamKeluar is null ? null : TimeSpan.Parse(m.JamKeluar, CultureInfo.InvariantCulture),
            m.Lama, m.Tarif, m.Total)).ToList();
    }

    /// <summary>
    /// Ubah Lama Inap pada billing Ranap Khanza: tanggal dan jam masuk, tanggal dan jam keluar, serta lama tiap kamar;
    /// biaya kamar dihitung ulang menjadi lama × tarif kamar yang tercatat. Hanya sebelum tagihan disimpan. Semua baris
    /// dalam satu transaksi. Beda dari Java: baris dicari lewat kunci lengkap (kamar, tanggal, jam masuk), pasien yang masih
    /// di kamar tidak diberi tanggal keluar otomatis, dan keluar tidak boleh lebih awal dari masuk.
    /// </summary>
    public async Task UbahLamaInapAsync(string noRawat, IReadOnlyList<UbahKamarInap> baris, AuthenticatedUser user,
        CancellationToken ct = default)
    {
        if (!user.HasPermission("billing_ranap")) throw new InvalidOperationException("Akun tidak memiliki hak billing rawat inap.");
        if (baris.Count == 0) throw new ArgumentException("Tidak ada data kamar yang diubah.");
        foreach (var b in baris)
        {
            if (b.Lama < 0 || b.Lama > LamaInapTerbesar || b.Lama != Bulatkan(b.Lama))
                throw new ArgumentException($"Lama inap kamar {b.KdKamar} harus 0 sampai {LamaInapTerbesar:0} hari, paling banyak empat desimal.");
            if ((b.TglKeluar is null) != (b.JamKeluar is null))
                throw new ArgumentException($"Tanggal dan jam keluar kamar {b.KdKamar} harus diisi bersama atau dikosongkan bersama.");
            if (b.TglKeluar is { } keluar && keluar.Date + b.JamKeluar!.Value < b.TglMasuk.Date + b.JamMasuk)
                throw new ArgumentException($"Waktu keluar kamar {b.KdKamar} lebih awal dari waktu masuk.");
        }
        var kunci = baris.Select(b => (b.KdKamar, Tgl: b.TglMasuk.Date, b.JamMasuk)).ToList();
        if (kunci.Distinct().Count() != kunci.Count)
            throw new ArgumentException("Dua baris kamar memiliki kamar, tanggal dan jam masuk yang sama.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var reg = await KunjunganRanap.KunciAsync(db, noRawat, ct);
        await KunjunganRanap.PastikanBelumDitagihAsync(db, reg, ct);
        if (await db.Database.SqlQuery<bool>($"""
                SELECT (EXISTS(SELECT 1 FROM nota_jalan WHERE no_rawat={noRawat}) OR
                    EXISTS(SELECT 1 FROM nota_inap WHERE no_rawat={noRawat})) AS Value
                """).SingleAsync(ct))
            throw new InvalidOperationException("Nota kunjungan ini sudah ada, lama inap tidak bisa diubah.");
        foreach (var b in baris)
        {
            var diubah = await db.Database.ExecuteSqlRawAsync("""
                UPDATE kamar_inap SET tgl_masuk={0},jam_masuk={1},tgl_keluar={2},jam_keluar={3},lama={4},ttl_biaya={4}*COALESCE(trf_kamar,0)
                WHERE no_rawat={5} AND kd_kamar={6} AND tgl_masuk={7} AND jam_masuk={8}
                """, [b.TglMasuk.Date, b.JamMasuk, b.TglKeluar?.Date, b.JamKeluar, b.Lama,
                      noRawat, b.KdKamar, b.TglMasukAsal.Date, b.JamMasukAsal], ct);
            if (diubah != 1) throw new InvalidOperationException($"Data kamar {b.KdKamar} sudah berubah. Muat ulang daftarnya.");
        }
        await tx.CommitAsync(ct);
    }
}
