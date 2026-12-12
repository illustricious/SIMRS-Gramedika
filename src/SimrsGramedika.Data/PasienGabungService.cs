using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

/// <summary>Hasil penggabungan: jumlah baris yang dipindahkan per tabel (hanya yang berisi) dan baris sumber yang dibuang karena tujuan sudah punya.</summary>
public sealed record HasilGabungPasien(IReadOnlyDictionary<string, int> Dipindah, IReadOnlyList<string> Dibuang);

/// <summary>
/// Penggabungan dan penghapusan pasien dari <c>DlgPasien</c> (menu "Gabungkan Data RM" dan tombol Hapus).
/// Penggabungan memindahkan seluruh data no. RM sumber ke no. RM tujuan lalu menghapus pasien sumber, semuanya dalam satu transaksi.
/// </summary>
public sealed class PasienGabungService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "pasien";

    /// <summary>Tabel dan kolom yang dipindahkan. Semuanya di daftar Java kecuali yang bertanda di <see cref="TambahanDariJava"/>.</summary>
    public static readonly (string Tabel, string Kolom)[] Tabel =
    [
        ("bayar_piutang", "no_rkm_medis"), ("booking_periksa_diterima", "no_rkm_medis"), ("booking_registrasi", "no_rkm_medis"),
        ("bridging_dukcapil", "no_rkm_medis"), ("catatan_pasien", "no_rkm_medis"),
        ("pasien_bayi", "no_rkm_medis"), ("pasien_corona", "no_rkm_medis"), ("diagnosa_corona", "no_rkm_medis"),
        ("pasien_mati", "no_rkm_medis"), ("pasien_polri", "no_rkm_medis"), ("pasien_tni", "no_rkm_medis"),
        ("pcare_peserta_kegiatan_kelompok", "no_rkm_medis"), ("peminjaman_berkas", "no_rkm_medis"), ("pengaduan", "no_rkm_medis"),
        ("penjualan", "no_rkm_medis"), ("personal_pasien", "no_rkm_medis"), ("piutang", "no_rkm_medis"), ("piutang_pasien", "no_rkm_medis"),
        ("referensi_mobilejkn_bpjs_batal", "no_rkm_medis"), ("reg_periksa", "no_rkm_medis"), ("retensi_pasien", "no_rkm_medis"),
        ("returjual", "no_rkm_medis"), ("riwayat_imunisasi", "no_rkm_medis"), ("riwayat_persalinan_pasien", "no_rkm_medis"),
        ("returpiutang", "no_rkm_medis"), ("rujukanranap_dokter_rs", "no_rkm_medis"), ("sidikjaripasien", "no_rkm_medis"),
        ("skdp_bpjs", "no_rkm_medis"), ("skrining_rawat_jalan", "no_rkm_medis"), ("tagihan_bpd_jateng", "no_rkm_medis"),
        ("tagihan_mandiri", "no_rkm_medis"),
        // Tambahan di luar Java: tabel yang memegang no. RM tetapi lolos dari daftar Java (lihat dokumen audit).
        ("booking_mcu_perusahaan", "no_rkm_medis"), ("pasien_wearable", "no_rkm_medis"), ("referensi_mobilejkn_bpjs", "norm"),
        ("tagihan_bpd_jabar", "no_rkm_medis"), ("tagihan_bpd_papua", "no_rkm_medis"), ("tagihan_briva", "no_rkm_medis"),
        ("tagihan_sadewa", "no_rkm_medis"), ("penilaian_bayi_baru_lahir", "no_rkm_medis_ibu"), ("penilaian_medis_ranap_neonatus", "no_rkm_medis_ibu"),
        ("pcare_kunjungan_umum", "no_rkm_medis"), ("pcare_pendaftaran", "no_rkm_medis"), ("pcare_rujuk_internal", "no_rkm_medis"),
        ("pcare_rujuk_khusus", "no_rkm_medis"), ("pcare_rujuk_subspesialis", "no_rkm_medis"), ("sisrute_rujukan_keluar", "no_rkm_medis"),
    ];

    /// <summary>Tabel satu baris per pasien: bila tujuan sudah punya, baris sumber dibuang (data tujuan menang, seperti Java yang mengabaikan galatnya).</summary>
    private static readonly string[] SatuPerPasien =
        ["bridging_dukcapil", "catatan_pasien", "pasien_bayi", "pasien_corona", "pasien_mati", "pasien_polri", "pasien_tni", "personal_pasien", "sidikjaripasien"];

    private void PastikanIzin()
    {
        if (!user.HasPermission(Izin)) throw new UnauthorizedAccessException("Akun ini tidak memiliki hak untuk menu Pasien.");
    }

    /// <summary>Nama pasien tujuan, untuk kotak nama setelah no. RM diisi; <c>null</c> bila tidak ada.</summary>
    public async Task<string?> NamaAsync(string noRm)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        var r = await db.FirstAsync("SELECT nm_pasien FROM pasien WHERE no_rkm_medis=@p0", noRm.Trim());
        return r?.S("nm_pasien");
    }

    public async Task<HasilGabungPasien> GabungAsync(string noRmSumber, string noRmTujuan)
    {
        PastikanIzin();
        noRmSumber = noRmSumber.Trim();
        noRmTujuan = noRmTujuan.Trim();
        if (noRmSumber.Length == 0 || noRmTujuan.Length == 0) throw new InvalidOperationException("No. RM sumber dan tujuan harus diisi.");
        if (noRmSumber == noRmTujuan) throw new InvalidOperationException("No. RM dan No. RM tujuan tidak boleh sama.");

        await using var db = await Db.OpenAsync(settings);
        if (await db.CountAsync("SELECT COUNT(*) FROM pasien WHERE no_rkm_medis=@p0", noRmSumber) == 0)
            throw new InvalidOperationException("Pasien sumber tidak ditemukan.");
        if (await db.CountAsync("SELECT COUNT(*) FROM pasien WHERE no_rkm_medis=@p0", noRmTujuan) == 0)
            throw new InvalidOperationException("Data pasien tujuan tidak ditemukan.");

        var dipindah = new Dictionary<string, int>();
        var dibuang = new List<string>();
        await db.BeginAsync();
        try
        {
            foreach (var (tabel, kolom) in Tabel)
            {
                // IGNORE: baris yang bentrok kunci dengan data tujuan tidak berubah, ditangani di bawah.
                var n = await db.ExecAsync($"UPDATE IGNORE `{tabel}` SET `{kolom}`=@p0 WHERE `{kolom}`=@p1", noRmTujuan, noRmSumber);
                if (n > 0) dipindah[tabel] = n;
            }
            foreach (var tabel in SatuPerPasien)
                if (await db.ExecAsync($"DELETE FROM `{tabel}` WHERE no_rkm_medis=@p0", noRmSumber) > 0) dibuang.Add(tabel);

            try { await db.ExecAsync("DELETE FROM pasien WHERE no_rkm_medis=@p0", noRmSumber); }
            catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.RowIsReferenced || ex.ErrorCode == MySqlErrorCode.RowIsReferenced2)
            {
                throw new InvalidOperationException("Data sumber masih dipakai tabel lain yang belum bisa dipindahkan (bentrok dengan data tujuan). Penggabungan dibatalkan.", ex);
            }
            await db.CommitAsync();
        }
        catch
        {
            await db.DisposeTxAsync();
            throw;
        }
        return new HasilGabungPasien(dipindah, dibuang);
    }

    /// <summary>
    /// Menghapus pasien. Hanya pasien tanpa kunjungan dan tanpa data terkait yang boleh dihapus; data dengan relasi
    /// (kunjungan, piutang, dan sebagainya) menolak dihapus, sehingga pasien ganda diselesaikan lewat <see cref="GabungAsync"/>.
    /// </summary>
    public async Task HapusAsync(string noRm)
    {
        PastikanIzin();
        noRm = noRm.Trim();
        await using var db = await Db.OpenAsync(settings);
        if (await db.CountAsync("SELECT COUNT(*) FROM pasien WHERE no_rkm_medis=@p0", noRm) == 0)
            throw new InvalidOperationException("Pasien tidak ditemukan.");
        if (await db.CountAsync("SELECT COUNT(*) FROM reg_periksa WHERE no_rkm_medis=@p0", noRm) > 0)
            throw new InvalidOperationException("Pasien sudah punya kunjungan, tidak bisa dihapus. Bila pasien ganda, gunakan Gabungkan Data RM.");
        await db.BeginAsync();
        try
        {
            await db.ExecAsync("DELETE FROM pasien WHERE no_rkm_medis=@p0", noRm);
            await db.CommitAsync();
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.RowIsReferenced || ex.ErrorCode == MySqlErrorCode.RowIsReferenced2)
        {
            await db.DisposeTxAsync();
            throw new InvalidOperationException("Pasien masih dipakai data lain (piutang, penjualan, pinjaman berkas, dan sebagainya), tidak bisa dihapus.", ex);
        }
        catch
        {
            await db.DisposeTxAsync();
            throw;
        }
    }
}
