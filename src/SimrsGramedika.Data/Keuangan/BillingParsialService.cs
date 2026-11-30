using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Keuangan;

/// <summary>Identitas tindakan sumber untuk persiapan billing parsial rawat jalan.</summary>
public sealed record TindakanParsial(string Jenis, string Kode, string Dokter, string Petugas,
    DateTime Tanggal, TimeSpan Jam, string Nama, decimal Biaya, string Status);

public sealed class BillingParsialService(DatabaseSettings settings, AuthenticatedUser user)
{
    /// <summary>Hanya membaca tindakan tersimpan; belum melakukan pembayaran atau pembatalan.</summary>
    public async Task<IReadOnlyList<TindakanParsial>> DaftarTindakanAsync(string noRawat)
    {
        if (!user.HasPermission("kasir_ralan") && !user.HasPermission("billing_ralan"))
            throw new InvalidOperationException("Akun tidak memiliki hak billing rawat jalan.");
        if (string.IsNullOrWhiteSpace(noRawat)) throw new ArgumentException("No. rawat wajib diisi.", nameof(noRawat));
        await using var db = await Db.OpenAsync(settings);
        var rows = await db.QueryAsync("""
            SELECT 'Dokter' jenis,t.kd_jenis_prw kode,t.kd_dokter dokter,'' petugas,t.tgl_perawatan tanggal,
                   t.jam_rawat jam,j.nm_perawatan nama,t.biaya_rawat biaya,t.stts_bayar status
            FROM rawat_jl_dr t JOIN jns_perawatan j ON j.kd_jenis_prw=t.kd_jenis_prw WHERE t.no_rawat=@p0
            UNION ALL
            SELECT 'Petugas',t.kd_jenis_prw,'',t.nip,t.tgl_perawatan,t.jam_rawat,j.nm_perawatan,t.biaya_rawat,t.stts_bayar
            FROM rawat_jl_pr t JOIN jns_perawatan j ON j.kd_jenis_prw=t.kd_jenis_prw WHERE t.no_rawat=@p0
            UNION ALL
            SELECT 'Dokter & Petugas',t.kd_jenis_prw,t.kd_dokter,t.nip,t.tgl_perawatan,t.jam_rawat,j.nm_perawatan,t.biaya_rawat,t.stts_bayar
            FROM rawat_jl_drpr t JOIN jns_perawatan j ON j.kd_jenis_prw=t.kd_jenis_prw WHERE t.no_rawat=@p0
            ORDER BY tanggal,jam,jenis,kode,dokter,petugas
            """, noRawat.Trim());
        return rows.Select(r => new TindakanParsial(r.S("jenis"), r.S("kode"), r.S("dokter"), r.S("petugas"),
            r.Dt("tanggal") ?? throw new InvalidOperationException("Tanggal tindakan tidak valid."),
            r["jam"] is TimeSpan jam ? jam : throw new InvalidOperationException("Jam tindakan tidak valid."),
            r.S("nama"), Convert.ToDecimal(r["biaya"] ?? throw new InvalidOperationException("Biaya tindakan kosong.")), r.S("status"))).ToList();
    }
}
