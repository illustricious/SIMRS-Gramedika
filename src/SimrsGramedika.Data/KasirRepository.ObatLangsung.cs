using Microsoft.EntityFrameworkCore;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Core.Entities;
using SimrsGramedika.Data.Keuangan;

namespace SimrsGramedika.Data;

public partial class KasirRepository
{
    private const decimal BatasTagihanObatLangsung = 999_999_999_999m;

    public async Task<decimal> MuatTagihanObatLangsungAsync(string noRawat, CancellationToken ct = default) =>
        await db.Database.SqlQuery<decimal>($"""
            SELECT CAST(COALESCE(SUM(besar_tagihan),0) AS DECIMAL(20,4)) AS Value
            FROM tagihan_obat_langsung WHERE no_rawat={noRawat}
            """).SingleAsync(ct);

    /// <summary>Set or clear the direct medicine charge before the visit is billed.</summary>
    public async Task SimpanTagihanObatLangsungAsync(string noRawat, decimal besar, AuthenticatedUser user,
        CancellationToken ct = default)
    {
        if (besar < 0 || besar > BatasTagihanObatLangsung || besar != Bulatkan(besar))
            throw new ArgumentException("Tagihan obat langsung harus nol atau lebih, maksimal empat desimal.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var reg = await KunjunganRanap.KunciAsync(db, noRawat, ct);
        if (reg.Status == StatusRegistrasi.Batal) throw new InvalidOperationException("Registrasi pasien sudah dibatalkan.");
        if (reg.StatusLanjut == StatusLanjut.RawatInap)
        {
            if (!user.HasPermission("billing_ranap")) throw new InvalidOperationException("Akun tidak memiliki hak billing rawat inap.");
        }
        else if (!user.HasPermission("kasir_ralan") && !user.HasPermission("billing_ralan"))
            throw new InvalidOperationException("Akun tidak memiliki hak billing rawat jalan.");

        if (reg.StatusBayar == StatusBayar.SudahBayar || await TagihanKunjungan.SudahDitagihAsync(db, noRawat, ct)
            || await db.Database.SqlQuery<bool>($"""
                SELECT (EXISTS(SELECT 1 FROM nota_jalan WHERE no_rawat={noRawat}) OR
                        EXISTS(SELECT 1 FROM nota_inap WHERE no_rawat={noRawat})) AS Value
                """).SingleAsync(ct))
            throw new InvalidOperationException("Tagihan kunjungan ini sudah disimpan; biaya obat langsung tidak bisa diubah.");

        // The legacy table has no unique key on no_rawat. Rewrite it under the visit lock so old duplicates
        // cannot be charged twice and concurrent app users cannot create duplicate rows.
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM tagihan_obat_langsung WHERE no_rawat={noRawat}", ct);
        if (besar > 0)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO tagihan_obat_langsung(no_rawat,besar_tagihan) VALUES ({noRawat},{besar})
                """, ct);
        await tx.CommitAsync(ct);
    }
}
