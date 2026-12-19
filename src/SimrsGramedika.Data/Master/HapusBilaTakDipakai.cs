namespace SimrsGramedika.Data.Master;

/// <summary>
/// Hapus master yang di Khanza bisa dihapus. Pemakaian diperiksa dulu di semua tabel yang merujuk (dari DDL), termasuk
/// yang relasinya CASCADE: Java akan ikut menghapus data pemakainya, di sini ditolak.
/// </summary>
public static class HapusMaster
{
    public static readonly IReadOnlyDictionary<string, (string Tabel, string Kolom)[]> Pemakai = new Dictionary<string, (string Tabel, string Kolom)[]>
    {
        ["surat_lemari"] = [("surat_keluar", "kd_lemari"), ("surat_masuk", "kd_lemari")],
        ["surat_rak"] = [("surat_keluar", "kd_rak"), ("surat_masuk", "kd_rak")],
        ["surat_map"] = [("surat_keluar", "kd_map"), ("surat_masuk", "kd_map")],
        ["surat_ruang"] = [("surat_keluar", "kd_ruang"), ("surat_masuk", "kd_ruang")],
        ["surat_sifat"] = [("surat_keluar", "kd_sifat"), ("surat_masuk", "kd_sifat")],
        ["surat_balas"] = [("surat_keluar", "kd_balas"), ("surat_masuk", "kd_balas")],
        ["surat_status"] = [("surat_keluar", "kd_status"), ("surat_masuk", "kd_status")],
        ["surat_klasifikasi"] = [("surat_keluar", "kd_klasifikasi"), ("surat_masuk", "kd_klasifikasi"), ("surat_sub_klasifikasi", "kd_klasifikasi")],
        ["surat_indeks"] = [("surat_keluar_disposisi", "kd_indeks"), ("surat_keluar_kendali", "kd_indeks"), ("surat_masuk_disposisi", "kd_indeks"), ("surat_masuk_kendali", "kd_indeks")],
        ["pcra_icra_identifkasi_risiko_infeksi"] = [("pcra_icra_pengkajian_risiko_prakonstruksi_infeksi", "kode_risiko")],
        ["pcra_icra_identifkasi_risiko_kebakaran"] = [("pcra_icra_pengkajian_risiko_prakonstruksi_kebakaran", "kode_risiko")],
        ["pcra_icra_identifkasi_risiko_keselamatan"] = [("pcra_icra_pengkajian_risiko_prakonstruksi_keselamatan", "kode_risiko")],
        ["pcra_icra_identifkasi_risiko_utilitas"] = [("pcra_icra_pengkajian_risiko_prakonstruksi_utilitas", "kode_risiko")],
        ["pcra_icra_jenis_aktivitas_proyek"] = [("pcra_icra_pengkajian_risiko_prakonstruksi", "kode_aktivitas")],
        ["pcra_icra_kelas_risiko_pencegahan"] = [("pcra_icra_pengkajian_risiko_prakonstruksi", "kode_kelas_risiko")],
        ["pcra_icra_lokasi_kelompok_risiko_area"] = [("pcra_icra_pengkajian_risiko_prakonstruksi_kelompok_area", "kode_area")],
        ["pcra_icra_persyaratan_harus_dipenuhi"] = [("pcra_icra_pengkajian_risiko_prakonstruksi_persyaratan", "kode_persyaratan")],
        ["pcra_icra_tindakan_pengendalian"] = [("pcra_icra_pengkajian_risiko_prakonstruksi_pengendalian", "kode_pengendalian")],
        ["kategori_piutang_jasa_perusahaan"] = [("detail_piutang_jasa_perusahaan", "kode_kategori")],
        ["master_kesimpulan_anjuran_mcu"] = [],
        ["insiden_keselamatan"] = [("insiden_keselamatan_pasien", "kode_insiden")],
        ["tokomember"] = [("toko_bayar_piutang", "no_member"), ("tokopenjualan", "no_member"), ("tokopiutang", "no_member"), ("tokoreturjual", "no_member"), ("tokoreturpiutang", "no_member")],
    };

    public static MasterSpec HapusBilaTakDipakai(this MasterSpec spec)
    {
        if (!Pemakai.TryGetValue(spec.Table, out var pemakai)) return spec;
        if (pemakai.Length == 0) return spec with { CanDelete = true, Hint = null };
        var kunci = spec.Fields.Single(f => f.Key).Column;
        return spec with
        {
            CanDelete = true,
            Hint = "Data yang masih dipakai tidak dapat dihapus.",
            BeforeDelete = async (db, keys) =>
            {
                foreach (var (tabel, kolom) in pemakai)
                    if (await db.CountAsync($"SELECT COUNT(*) FROM `{tabel}` WHERE `{kolom}`=@p0", [keys[kunci]]) > 0)
                        throw new InvalidOperationException("Data ini masih dipakai dan tidak dapat dihapus.");
            },
        };
    }
}
