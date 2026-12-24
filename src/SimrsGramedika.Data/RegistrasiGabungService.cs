using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

/// <summary>Satu kunjungan lain milik pasien yang sama, calon tujuan penggabungan.</summary>
public sealed record KunjunganGabung(string NoRawat, DateTime Tanggal, string Poli, string Status, string Label);

/// <summary>Hasil pemeriksaan sebelum gabung: apakah sumber sudah punya billing atau berstatus Batal (Java meminta konfirmasi).</summary>
public sealed record PeriksaGabungNoRawat(bool SumberTerverifikasi);

/// <summary>Hasil gabung: jumlah baris yang dipindahkan per tabel (hanya yang berisi).</summary>
public sealed record HasilGabungNoRawat(IReadOnlyDictionary<string, int> Dipindah);

/// <summary>
/// "Gabung Nomor Rawat" dari <c>DlgReg</c> dan <c>DlgIGD</c> (menu klik kanan, lalu klik no. rawat tujuan): seluruh data kunjungan sumber
/// dipindahkan ke no. rawat tujuan milik pasien yang sama, lalu registrasi sumber dihapus. Java menjalankannya tanpa transaksi dan
/// mengabaikan galat tiap tabel; di sini semuanya satu transaksi.
/// </summary>
public sealed class RegistrasiGabungService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "registrasi";

    /// <summary>Tabel yang dipindahkan, urut dan sama dengan daftar <c>update ... set no_rawat=? where no_rawat=?</c> di DlgReg (DlgIGD tanpa tabel satu_sehat).</summary>
    public static readonly string[] Tabel =
    [
        "asuhan_gizi", "aturan_pakai", "bayar_detail_periksa_lab", "bayar_detail_periksa_lab_perujuk", "bayar_operasi_dokter_anak",
        "bayar_operasi_dokter_anestesi", "bayar_operasi_dokter_pjanak", "bayar_operasi_dokter_umum", "bayar_operasi_operator1",
        "bayar_operasi_operator2", "bayar_operasi_operator3", "bayar_periksa_lab", "bayar_periksa_lab_perujuk", "bayar_periksa_radiologi",
        "bayar_periksa_radiologi_perujuk", "bayar_rawat_inap_dr", "bayar_rawat_inap_drpr", "bayar_rawat_jl_dr", "bayar_rawat_jl_drpr",
        "beri_bhp_radiologi", "beri_obat_operasi", "berkas_digital_perawatan", "billing", "booking_operasi", "bridging_inhealth",
        "bridging_sep", "bridging_sep_internal", "bridging_surat_pri_bpjs", "catatan_perawatan", "data_klasifikasi_pasien_ranap",
        "data_tb", "data_triase_igd", "data_triase_igddetail_skala1", "data_triase_igddetail_skala2", "data_triase_igddetail_skala3",
        "data_triase_igddetail_skala4", "data_triase_igddetail_skala5", "data_triase_igdprimer", "data_triase_igdsekunder", "deposit",
        "detail_beri_diet", "detail_nota_inap", "detail_nota_jalan", "detail_obat_racikan", "detail_pemberian_obat",
        "detail_penagihan_piutang", "detail_periksa_lab", "detail_periksa_labpa", "detail_periksa_labpa_gambar", "detail_piutang_pasien",
        "deteksi_dini_corona", "diagnosa_pasien", "dpjp_ranap", "gambar_radiologi", "hasil_radiologi", "hemodialisa",
        "inacbg_klaim_baru2", "inacbg_noklaim_corona", "insiden_keselamatan_pasien", "kamar_inap", "laporan_operasi",
        "monitoring_asuhan_gizi", "mutasi_berkas", "nota_inap", "nota_jalan", "obat_racikan", "operasi", "pcare_kunjungan_umum",
        "pcare_obat_diberikan", "pcare_pendaftaran", "pcare_tindakan_ralan_diberikan", "pcare_tindakan_ranap_diberikan",
        "pemeriksaan_ginekologi_ralan", "pemeriksaan_ginekologi_ranap", "pemeriksaan_obstetri_ralan", "pemeriksaan_obstetri_ranap",
        "pemeriksaan_ralan", "pemeriksaan_ranap", "pengembalian_deposit", "pengurangan_biaya", "penilaian_awal_keperawatan_gigi",
        "penilaian_awal_keperawatan_gigi_masalah", "penilaian_awal_keperawatan_igd", "penilaian_awal_keperawatan_igd_masalah",
        "penilaian_awal_keperawatan_kebidanan", "penilaian_awal_keperawatan_kebidanan_ranap", "penilaian_awal_keperawatan_mata",
        "penilaian_awal_keperawatan_mata_masalah", "penilaian_awal_keperawatan_ralan", "penilaian_awal_keperawatan_ralan_bayi",
        "penilaian_awal_keperawatan_ralan_bayi_masalah", "penilaian_awal_keperawatan_ralan_masalah", "penilaian_awal_keperawatan_ralan_rencana",
        "penilaian_fisioterapi", "penilaian_mcu", "penilaian_medis_igd", "penilaian_medis_ralan", "penilaian_medis_ralan_anak",
        "penilaian_medis_ralan_kandungan", "penilaian_medis_ranap", "penilaian_medis_ranap_kandungan", "perawatan_corona", "periksa_lab",
        "periksa_radiologi", "perkiraan_biaya_ranap", "permintaan_lab", "permintaan_labpa", "permintaan_obat", "permintaan_radiologi",
        "permintaan_ranap", "permintaan_registrasi", "permintaan_resep_pulang", "permintaan_stok_obat_pasien", "piutang_pasien",
        "prosedur_pasien", "ranap_gabung", "rawat_inap_dr", "rawat_inap_drpr", "rawat_inap_pr", "rawat_jl_dr", "rawat_jl_drpr",
        "rawat_jl_pr", "referensi_mobilejkn_bpjs_taskid", "resep_luar", "resep_obat", "resep_pulang", "resume_pasien", "resume_pasien_ranap",
        "returpasien", "rujuk", "rujuk_masuk", "rujukan_internal_poli", "rvp_klaim_bpjs", "saran_kesan_lab",
        "satu_sehat_clinicalimpression", "satu_sehat_condition", "satu_sehat_diagnosticreport_lab", "satu_sehat_diagnosticreport_lab_mb",
        "satu_sehat_diagnosticreport_radiologi", "satu_sehat_diet", "satu_sehat_encounter", "satu_sehat_episodeofcare",
        "satu_sehat_immunization", "satu_sehat_medicationdispense", "satu_sehat_observationttvbb", "satu_sehat_observationttvgcs",
        "satu_sehat_observationttvkesadaran", "satu_sehat_observationttvlp", "satu_sehat_observationttvnadi",
        "satu_sehat_observationttvrespirasi", "satu_sehat_observationttvspo2", "satu_sehat_observationttvsuhu",
        "satu_sehat_observationttvtb", "satu_sehat_observationttvtensi", "satu_sehat_procedure", "sisrute_rujukan_keluar", "skrining_gizi",
        "stok_obat_pasien", "surat_bebas_tato", "surat_bebas_tbc", "surat_buta_warna", "surat_cuti_hamil", "surat_hamil",
        "surat_keterangan_covid", "surat_keterangan_rawat_inap", "surat_keterangan_sehat", "surat_kewaspadaan_kesehatan", "surat_skbn",
        "suratsakit", "suratsakitpihak2", "tagihan_obat_langsung", "tambahan_biaya", "ubah_penjab", "uji_fungsi_kfr",
    ];

    /// <summary>Satu baris per kunjungan: bila tujuan sudah punya, Java membuang baris sumber (updatenya gagal lalu dihapus). Tabel lain yang bentrok ikut terhapus bersama registrasi sumber.</summary>
    private static readonly string[] BuangBilaBentrok = ["rujuk", "rujuk_masuk"];

    private void PastikanIzin()
    {
        if (!user.HasPermission(Izin)) throw new UnauthorizedAccessException("Akun ini tidak memiliki hak untuk menu Registrasi.");
    }

    /// <summary>Kunjungan lain milik pasien yang sama (calon tujuan), terbaru dulu.</summary>
    public async Task<IReadOnlyList<KunjunganGabung>> KandidatAsync(string noRawat)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        var sumber = await db.FirstAsync("SELECT no_rkm_medis FROM reg_periksa WHERE no_rawat=@p0", noRawat.Trim())
            ?? throw new InvalidOperationException("Registrasi tidak ditemukan.");
        var rows = await db.QueryAsync("""
            SELECT r.no_rawat,r.tgl_registrasi,r.jam_reg,r.stts,IFNULL(p.nm_poli,'') nm_poli
            FROM reg_periksa r LEFT JOIN poliklinik p ON p.kd_poli=r.kd_poli
            WHERE r.no_rkm_medis=@p0 AND r.no_rawat<>@p1 ORDER BY r.tgl_registrasi DESC,r.jam_reg DESC
            """, sumber.S("no_rkm_medis"), noRawat.Trim());
        return rows.Select(r =>
        {
            var tgl = r.Dt("tgl_registrasi") ?? DateTime.Today;
            return new KunjunganGabung(r.S("no_rawat"), tgl, r.S("nm_poli"), r.S("stts"),
                $"{r.S("no_rawat")} · {tgl:dd-MM-yyyy} · {r.S("nm_poli")} · {r.S("stts")}");
        }).ToList();
    }

    /// <summary>Sequel.cariRegistrasi: ada billing atau status registrasi Batal.</summary>
    private static async Task<bool> TerverifikasiAsync(Db db, string noRawat) =>
        await db.CountAsync("SELECT COUNT(*) FROM billing WHERE no_rawat=@p0", noRawat) > 0
        || await db.CountAsync("SELECT COUNT(*) FROM reg_periksa WHERE no_rawat=@p0 AND stts='Batal'", noRawat) > 0;

    /// <summary>
    /// Sequel.bentrokNoRawat: tabel yang kunci utamanya memuat no_rawat dan sudah berisi baris berkunci sama di kedua kunjungan.
    /// </summary>
    private static async Task<List<string>> BentrokAsync(Db db, string sumber, string tujuan)
    {
        // Khanza menggabungkan key_column_usage dengan dirinya sendiri; di MariaDB itu bisa lebih dari 30 detik, jadi dibaca sekali.
        var kunci = await db.QueryAsync(
            "SELECT table_name t,column_name c,constraint_name n,referenced_table_name rt,referenced_column_name rc FROM information_schema.key_column_usage WHERE table_schema=DATABASE()");
        var berelasi = kunci.Where(r => r.S("rt") == "reg_periksa" && r.S("rc") == "no_rawat" && r.S("c") == "no_rawat").Select(r => r.S("t"))
            .Where(t => !t.StartsWith("satu_sehat", StringComparison.Ordinal) && !t.StartsWith("referensi_mobilejkn", StringComparison.Ordinal) &&
                t is not ("diagnosa_pasien" or "prosedur_pasien" or "dpjp_ranap" or "rujukan_internal_poli"))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var bentrok = new List<string>();
        foreach (var tabel in kunci.Where(r => r.S("n") == "PRIMARY" && berelasi.Contains(r.S("t"))).GroupBy(r => r.S("t")).OrderBy(g => g.Key))
        {
            if (tabel.All(r => r.S("c") != "no_rawat")) continue;
            var syarat = string.Concat(tabel.Where(r => r.S("c") != "no_rawat").Select(r => $" AND b.`{r.S("c")}`=l.`{r.S("c")}`"));
            if (await db.CountAsync($"SELECT COUNT(*) FROM `{tabel.Key}` l JOIN `{tabel.Key}` b ON b.no_rawat=@p1{syarat} WHERE l.no_rawat=@p0", sumber, tujuan) > 0)
                bentrok.Add(tabel.Key.Replace('_', ' '));
        }
        return bentrok;
    }

    /// <summary>Syarat penggabungan dan apakah sumber perlu konfirmasi tambahan. Melempar bila tidak boleh digabung.</summary>
    public async Task<PeriksaGabungNoRawat> PeriksaAsync(string noRawatSumber, string noRawatTujuan)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return await PeriksaAsync(db, noRawatSumber.Trim(), noRawatTujuan.Trim());
    }

    private static async Task<PeriksaGabungNoRawat> PeriksaAsync(Db db, string sumber, string tujuan)
    {
        if (sumber.Length == 0 || tujuan.Length == 0) throw new InvalidOperationException("No. rawat sumber dan tujuan harus diisi.");
        if (sumber == tujuan) throw new InvalidOperationException("No. rawat sumber dan tujuan tidak boleh sama.");
        var s = await db.FirstAsync("SELECT no_rkm_medis FROM reg_periksa WHERE no_rawat=@p0", sumber)
            ?? throw new InvalidOperationException("Registrasi sumber tidak ditemukan.");
        var t = await db.FirstAsync("SELECT no_rkm_medis FROM reg_periksa WHERE no_rawat=@p0", tujuan)
            ?? throw new InvalidOperationException("Registrasi tujuan tidak ditemukan.");
        if (await TerverifikasiAsync(db, tujuan)) throw new InvalidOperationException("Data billing sudah terverifikasi..!!");
        if (s.S("no_rkm_medis") != t.S("no_rkm_medis")) throw new InvalidOperationException("Tidak bisa digabung karena No.RM berbeda");
        var bentrok = await BentrokAsync(db, sumber, tujuan);
        if (bentrok.Count > 0)
            throw new InvalidOperationException("Tidak bisa digabung, data berikut sudah ada di kedua No.Rawat: " + string.Join(", ", bentrok) +
                ". Hapus salah satunya dulu, lalu gabungkan kembali.");
        return new PeriksaGabungNoRawat(await TerverifikasiAsync(db, sumber));
    }

    /// <summary>
    /// Memindahkan data sumber ke tujuan lalu menghapus registrasi sumber. <paramref name="sumberTerverifikasiDisetujui"/> harus
    /// true bila <see cref="PeriksaAsync(string,string)"/> melaporkan sumber sudah terverifikasi dan petugas menyetujui.
    /// </summary>
    public async Task<HasilGabungNoRawat> GabungAsync(string noRawatSumber, string noRawatTujuan, bool sumberTerverifikasiDisetujui = false)
    {
        PastikanIzin();
        var sumber = noRawatSumber.Trim();
        var tujuan = noRawatTujuan.Trim();
        await using var db = await Db.OpenAsync(settings);
        var periksa = await PeriksaAsync(db, sumber, tujuan);
        if (periksa.SumberTerverifikasi && !sumberTerverifikasiDisetujui)
            throw new InvalidOperationException("Data billing sumber sudah terverifikasi, penggabungan perlu konfirmasi.");

        var ada = await TabelAdaAsync(db);
        var dipindah = new Dictionary<string, int>();
        await db.BeginAsync();
        try
        {
            foreach (var tabel in Tabel.Concat(ada.Where(t => !Tabel.Contains(t))).Where(ada.Contains))
            {
                // IGNORE: baris yang bentrok kunci dengan data tujuan tetap di sumber dan ikut terhapus bersama registrasi sumber (seperti Java).
                var n = await db.ExecAsync($"UPDATE IGNORE `{tabel}` SET no_rawat=@p0 WHERE no_rawat=@p1", tujuan, sumber);
                if (n > 0) dipindah[tabel] = n;
            }
            foreach (var tabel in BuangBilaBentrok.Where(ada.Contains))
                await db.ExecAsync($"DELETE FROM `{tabel}` WHERE no_rawat=@p0", sumber);

            try { await db.ExecAsync("DELETE FROM reg_periksa WHERE no_rawat=@p0", sumber); }
            catch (MySqlException ex) when (ex.ErrorCode is MySqlErrorCode.RowIsReferenced or MySqlErrorCode.RowIsReferenced2)
            {
                throw new InvalidOperationException("Registrasi sumber masih dipakai data lain yang belum bisa dipindahkan. Penggabungan dibatalkan.", ex);
            }
            await db.CommitAsync();
        }
        catch
        {
            await db.DisposeTxAsync();
            throw;
        }
        return new HasilGabungNoRawat(dipindah);
    }

    /// <summary>
    /// Tabel yang benar-benar ada dan punya kolom no_rawat, ditambah tabel lain yang berkunci asing ke reg_periksa.no_rawat
    /// (selisih dari Java: tabel itu ikut terhapus berantai bila tidak dipindahkan, jadi lebih akurat bila dipindahkan juga).
    /// </summary>
    private static async Task<HashSet<string>> TabelAdaAsync(Db db)
    {
        var rows = await db.QueryAsync("""
            SELECT c.table_name t FROM information_schema.columns c
            JOIN information_schema.tables x ON x.table_schema=c.table_schema AND x.table_name=c.table_name AND x.table_type='BASE TABLE'
            WHERE c.table_schema=DATABASE() AND c.column_name='no_rawat' AND c.table_name<>'reg_periksa'
            """);
        var semua = rows.Select(r => r.S("t")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var fk = await db.QueryAsync("""
            SELECT DISTINCT table_name t FROM information_schema.key_column_usage
            WHERE table_schema=DATABASE() AND referenced_table_name='reg_periksa' AND referenced_column_name='no_rawat' AND column_name='no_rawat'
            """);
        var diJava = Tabel.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var hasil = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in semua)
            if (diJava.Contains(t)) hasil.Add(t);
        foreach (var r in fk)
            if (semua.Contains(r.S("t"))) hasil.Add(r.S("t"));
        return hasil;
    }
}
