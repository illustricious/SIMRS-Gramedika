using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Keuangan;

/// <summary>Komponen sumber rawat jalan yang ditampilkan untuk persiapan billing parsial.</summary>
public sealed record TindakanParsial(string Jenis, string Kode, string Dokter, string Petugas, string SourceKey,
    DateTime? Tanggal, TimeSpan? Jam, string Nama, decimal Biaya, string Status);

public sealed record RincianTarifLabPa(string Nama, decimal BagianRs, decimal Bhp, decimal Perujuk,
    decimal Dokter, decimal Petugas, decimal Kso, decimal Manajemen, decimal Total);

public sealed class BillingParsialService(DatabaseSettings settings, AuthenticatedUser user)
{
    /// <summary>Rincian tarif satu pemeriksaan PA; hasil klinis PA bukan komponen tagihan tersendiri.</summary>
    public async Task<RincianTarifLabPa> RincianLabPaAsync(string noRawat, string sourceKey)
    {
        if (!user.HasPermission("kasir_ralan") && !user.HasPermission("billing_ralan"))
            throw new InvalidOperationException("Akun tidak memiliki hak billing rawat jalan.");
        var key = sourceKey.Split('|');
        if (key.Length != 3 || key[0] != "labpa")
            throw new ArgumentException("Pilih pemeriksaan Laboratorium PA.", nameof(sourceKey));
        await using var db = await Db.OpenAsync(settings);
        var row = await db.FirstAsync("""
            SELECT j.nm_perawatan,j.bagian_rs,j.bhp,j.tarif_perujuk,j.tarif_tindakan_dokter,
                   j.tarif_tindakan_petugas,j.kso,j.menejemen,j.total_byr
            FROM permintaan_pemeriksaan_labpa p
            JOIN permintaan_labpa r ON r.noorder=p.noorder
            JOIN jns_perawatan_lab j ON j.kd_jenis_prw=p.kd_jenis_prw
            WHERE r.no_rawat=@p0 AND r.status='ralan' AND p.noorder=@p1 AND p.kd_jenis_prw=@p2
            """, noRawat, key[1], key[2])
            ?? throw new InvalidOperationException("Pemeriksaan PA tidak ditemukan. Muat ulang daftar.");
        decimal Nilai(string kolom) => Convert.ToDecimal(row[kolom] ?? 0m);
        return new(row.S("nm_perawatan"), Nilai("bagian_rs"), Nilai("bhp"), Nilai("tarif_perujuk"),
            Nilai("tarif_tindakan_dokter"), Nilai("tarif_tindakan_petugas"), Nilai("kso"),
            Nilai("menejemen"), Nilai("total_byr"));
    }

    /// <summary>Membaca komponen tersimpan; transaksi pembayaran dikelola BillingParsialTransaksi.</summary>
    public async Task<IReadOnlyList<TindakanParsial>> DaftarTindakanAsync(string noRawat)
    {
        if (!user.HasPermission("kasir_ralan") && !user.HasPermission("billing_ralan"))
            throw new InvalidOperationException("Akun tidak memiliki hak billing rawat jalan.");
        if (string.IsNullOrWhiteSpace(noRawat)) throw new ArgumentException("No. rawat wajib diisi.", nameof(noRawat));
        await using var db = await Db.OpenAsync(settings);
        var rows = await db.QueryAsync("""
            SELECT 'Dokter' jenis,t.kd_jenis_prw kode,t.kd_dokter dokter,'' petugas,
                   CONCAT('dr|',t.kd_jenis_prw,'|',t.kd_dokter,'|',t.tgl_perawatan,'|',t.jam_rawat) source_key,
                   t.tgl_perawatan tanggal,t.jam_rawat jam,j.nm_perawatan nama,t.biaya_rawat biaya,t.stts_bayar status
            FROM rawat_jl_dr t JOIN jns_perawatan j ON j.kd_jenis_prw=t.kd_jenis_prw WHERE t.no_rawat=@p0
            UNION ALL
            SELECT 'Petugas',t.kd_jenis_prw,'',t.nip,
                   CONCAT('pr|',t.kd_jenis_prw,'|',t.nip,'|',t.tgl_perawatan,'|',t.jam_rawat),
                   t.tgl_perawatan,t.jam_rawat,j.nm_perawatan,t.biaya_rawat,t.stts_bayar
            FROM rawat_jl_pr t JOIN jns_perawatan j ON j.kd_jenis_prw=t.kd_jenis_prw WHERE t.no_rawat=@p0
            UNION ALL
            SELECT 'Dokter & Petugas',t.kd_jenis_prw,t.kd_dokter,t.nip,
                   CONCAT('drpr|',t.kd_jenis_prw,'|',t.kd_dokter,'|',t.nip,'|',t.tgl_perawatan,'|',t.jam_rawat),
                   t.tgl_perawatan,t.jam_rawat,j.nm_perawatan,t.biaya_rawat,t.stts_bayar
            FROM rawat_jl_drpr t JOIN jns_perawatan j ON j.kd_jenis_prw=t.kd_jenis_prw WHERE t.no_rawat=@p0
            UNION ALL
            SELECT 'Registrasi','REG','','',CONCAT('reg|',r.no_rawat),r.tgl_registrasi,r.jam_reg,'Registrasi poli',COALESCE(r.biaya_reg,0),
                   CASE WHEN pr.no_rawat IS NULL THEN 'Belum' ELSE 'Sudah' END
            FROM reg_periksa r LEFT JOIN permintaan_registrasi pr ON pr.no_rawat=r.no_rawat
            WHERE r.no_rawat=@p0 AND r.status_lanjut='Ralan'
            UNION ALL
            SELECT 'Radiologi',p.kd_jenis_prw,'','',CONCAT('rad|',r.noorder,'|',p.kd_jenis_prw),r.tgl_permintaan,r.jam_permintaan,j.nm_perawatan,
                   COALESCE(j.total_byr,0),COALESCE(p.stts_bayar,'Belum')
            FROM permintaan_pemeriksaan_radiologi p
            JOIN permintaan_radiologi r ON r.noorder=p.noorder
            JOIN jns_perawatan_radiologi j ON j.kd_jenis_prw=p.kd_jenis_prw
            WHERE r.no_rawat=@p0 AND r.status='ralan'
            UNION ALL
            SELECT 'Laboratorium PK',p.kd_jenis_prw,'','',CONCAT('labpk|',r.noorder,'|',p.kd_jenis_prw),r.tgl_permintaan,r.jam_permintaan,j.nm_perawatan,
                   COALESCE(j.total_byr,0),COALESCE(p.stts_bayar,'Belum')
            FROM permintaan_pemeriksaan_lab p
            JOIN permintaan_lab r ON r.noorder=p.noorder
            JOIN jns_perawatan_lab j ON j.kd_jenis_prw=p.kd_jenis_prw
            WHERE r.no_rawat=@p0 AND r.status='ralan'
            UNION ALL
            SELECT 'Laboratorium PA',p.kd_jenis_prw,'','',CONCAT('labpa|',r.noorder,'|',p.kd_jenis_prw),r.tgl_permintaan,r.jam_permintaan,j.nm_perawatan,
                   COALESCE(j.total_byr,0),COALESCE(p.stts_bayar,'Belum')
            FROM permintaan_pemeriksaan_labpa p
            JOIN permintaan_labpa r ON r.noorder=p.noorder
            JOIN jns_perawatan_lab j ON j.kd_jenis_prw=p.kd_jenis_prw
            WHERE r.no_rawat=@p0 AND r.status='ralan'
            UNION ALL
            SELECT 'Laboratorium MB',p.kd_jenis_prw,'','',CONCAT('labmb|',r.noorder,'|',p.kd_jenis_prw),r.tgl_permintaan,r.jam_permintaan,j.nm_perawatan,
                   COALESCE(j.total_byr,0),COALESCE(p.stts_bayar,'Belum')
            FROM permintaan_pemeriksaan_labmb p
            JOIN permintaan_labmb r ON r.noorder=p.noorder
            JOIN jns_perawatan_lab j ON j.kd_jenis_prw=p.kd_jenis_prw
            WHERE r.no_rawat=@p0 AND r.status='ralan'
            UNION ALL
            SELECT 'Obat',d.kode_brng,'','',CONCAT('obat|',d.tgl_perawatan,'|',d.jam,'|',d.kode_brng),d.tgl_perawatan,d.jam,b.nama_brng,COALESCE(d.total,0),
                   CASE WHEN p.kode_brng IS NULL THEN 'Belum' ELSE 'Sudah' END
            FROM detail_pemberian_obat d
            JOIN databarang b ON b.kode_brng=d.kode_brng
            LEFT JOIN permintaan_obat p ON p.tanggal=d.tgl_perawatan AND p.jam=d.jam
                 AND p.no_rawat=d.no_rawat AND p.kode_brng=d.kode_brng
            WHERE d.no_rawat=@p0 AND d.status='Ralan'
            UNION ALL
            SELECT 'Detail Laboratorium PK',CONCAT(d.kd_jenis_prw,'/',d.id_template),'','',CONCAT('labdetailpk|',r.noorder,'|',d.kd_jenis_prw,'|',d.id_template),r.tgl_permintaan,
                   r.jam_permintaan,t.Pemeriksaan,COALESCE(t.biaya_item,0),COALESCE(d.stts_bayar,'Belum')
            FROM permintaan_detail_permintaan_lab d
            JOIN permintaan_lab r ON r.noorder=d.noorder
            JOIN template_laboratorium t ON t.id_template=d.id_template
            WHERE r.no_rawat=@p0 AND r.status='ralan'
            UNION ALL
            SELECT 'Detail Laboratorium MB',CONCAT(d.kd_jenis_prw,'/',d.id_template),'','',CONCAT('labdetailmb|',r.noorder,'|',d.kd_jenis_prw,'|',d.id_template),r.tgl_permintaan,
                   r.jam_permintaan,t.Pemeriksaan,COALESCE(t.biaya_item,0),COALESCE(d.stts_bayar,'Belum')
            FROM permintaan_detail_permintaan_labmb d
            JOIN permintaan_labmb r ON r.noorder=d.noorder
            JOIN template_laboratorium t ON t.id_template=d.id_template
            WHERE r.no_rawat=@p0 AND r.status='ralan'
            ORDER BY tanggal,jam,jenis,kode,dokter,petugas
            """, noRawat.Trim());
        return rows.Select(r => new TindakanParsial(r.S("jenis"), r.S("kode"), r.S("dokter"), r.S("petugas"),r.S("source_key"),
            r.Dt("tanggal"), r["jam"] is TimeSpan jam ? jam : null,
            r.S("nama"), Convert.ToDecimal(r["biaya"] ?? throw new InvalidOperationException("Biaya tindakan kosong.")), r.S("status"))).ToList();
    }
}
