// Dihasilkan dari RMHasil*.java dan skema Khanza oleh skrip sesaat; label mengikuti header tabel Java, panjang = yang lebih pendek antara Java dan skema.
namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Hasil pemeriksaan penunjang (USG, EKG, echo, endoskopi, OCT, slit lamp, treadmill): satu catatan dokter per kunjungan.</summary>
internal static class FormPenunjang
{
    public const string Kelompok = "Hasil Pemeriksaan Penunjang";

    public static readonly FormKlinis EndoskopiFaringLaring = new(
        "btnHasilEndoskopiFaringLaring", "Hasil Endoskopi Faring/Laring", "hasil_endoskopi_faring_laring", "hasil_endoskopi_faring_laring", PemilikForm.Dokter,
        [
            new("diagnosa_klinis", "Kiriman Dari", 50, Wajib: true),
            new("kiriman_dari", "Diagnosa Klinis", 50),
            new("faring_uvula", "Uvula", 50),
            new("faring_arkus_faring", "Arkus Faring", 50),
            new("faring_dinding_posterior", "Dinding Posterior", 50),
            new("faring_tonsil", "Tonsil", 50),
            new("laring_tonsil_lingual", "Tonsil Lingual", 50),
            new("laring_valekula", "Valekula", 50),
            new("laring_sinus_piriformis", "Sinus Piriformis", 50),
            new("laring_epiglotis", "Epiglotis", 50),
            new("laring_arytenoid", "Arytenoid", 50),
            new("laring_plika_ventrikularis", "Ventrikularis", 50),
            new("laring_pita_suara", "Pita Suara", 50),
            new("laring_rima_vocalis", "Rima Vocalis", 50),
            new("laring_lainlain", "Lain-lain", 100),
            new("kesan", "Kesan", 300, Wajib: true),
            new("saran", "Saran", 300),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static readonly FormKlinis EndoskopiHidung = new(
        "btnHasilEndoskopiHidung", "Hasil Endoskopi Hidung", "hasil_endoskopi_hidung", "hasil_endoskopi_hidung", PemilikForm.Dokter,
        [
            new("diagnosa_klinis", "Kiriman Dari", 50, Wajib: true),
            new("kiriman_dari", "Diagnosa Klinis", 50),
            new("kondisi_hidung_kanan", "Hidung Kanan", Pilihan: ["Lapang", "Sempit", "Mukosa Edema"]),
            new("kondisi_hidung_kiri", "Hidung Kiri", Pilihan: ["Lapang", "Sempit", "Mukosa Edema"]),
            new("kavum_nasi_kanan", "Kavum Nasi Kanan", Pilihan: ["Mukosa Pucat", "Mukosa Hiperemis", "Massa", "Polip"]),
            new("kavum_nasi_kiri", "Kavum Nasi Kiri", Pilihan: ["Mukosa Pucat", "Mukosa Hiperemis", "Massa", "Polip"]),
            new("konka_inferior_kanan", "Konka Inferior Kanan", Pilihan: ["Eutrofi", "Hipertrofi", "Atrofi"]),
            new("konka_inferior_kiri", "Konka Inferior Kiri", Pilihan: ["Eutrofi", "Hipertrofi", "Atrofi"]),
            new("meatus_medius_kanan", "Meatus Medius Kanan", Pilihan: ["Terbuka", "Tertutup", "Mukosa Edema", "Polip", "Sekret"]),
            new("meatus_medius_kiri", "Meatus Medius Kiri", Pilihan: ["Terbuka", "Tertutup", "Mukosa Edema", "Polip", "Sekret"]),
            new("septum_kanan", "Septum Kanan", Pilihan: ["Lurus", "Deviasi", "Spina"]),
            new("septum_kiri", "Septum Kiri", Pilihan: ["Lurus", "Deviasi", "Spina"]),
            new("nasofaring_kanan", "Nasofaring Kanan", Pilihan: ["Normal", "Adenoid", "Keradangan", "Massa"]),
            new("nasofaring_kiri", "Nasofaring Kiri", Pilihan: ["Normal", "Adenoid", "Keradangan", "Massa"]),
            new("lainlain_kanan", "Lain-lain Kanan", 100),
            new("lainlain_kiri", "Lain-lain Kiri", 100),
            new("kesimpulan", "Kesimpulan", 300, Wajib: true),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static readonly FormKlinis EndoskopiTelinga = new(
        "btnHasilEndoskopiTelinga", "Hasil Endoskopi Telinga", "hasil_endoskopi_telinga", "hasil_endoskopi_telinga", PemilikForm.Dokter,
        [
            new("diagnosa_klinis", "Kiriman Dari", 50, Wajib: true),
            new("kiriman_dari", "Diagnosa Klinis", 50),
            new("bentuk_liang_telinga_kanan", "Telinga Kanan", Pilihan: ["Lapang", "Sempit", "Destruksi"]),
            new("bentuk_liang_telinga_kiri", "Telinga Kiri", Pilihan: ["Lapang", "Sempit", "Destruksi"]),
            new("kondisi_liang_telinga_kanan", "Liang Telinga Kanan", Pilihan: ["Serumen", "Sekret", "Jamur", "Kolesteatoma", "Massa/Jaringan", "Benda Asing", "Lainnya"]),
            new("keterangan_kondisi_liang_telinga_kanan", "Keterangan Liang Telinga Kanan", 30),
            new("kondisi_liang_telinga_kiri", "Liang Telinga Kiri", Pilihan: ["Serumen", "Sekret", "Jamur", "Kolesteatoma", "Massa/Jaringan", "Benda Asing", "Lainnya"]),
            new("keterangan_kondisi_liang_telinga_kiri", "Keterangan Liang Telinga Kiri", 30),
            new("membran_timpani_intak_kanan", "Intak Kanan", Pilihan: ["Normal", "Hiperemis", "Bulging", "Retraksi", "Sklerotik"]),
            new("membran_timpani_intak_kiri", "Intak Kiri", Pilihan: ["Normal", "Hiperemis", "Bulging", "Retraksi", "Sklerotik"]),
            new("membran_timpani_perforasi_kanan", "Perforasi Kanan", Pilihan: ["Sentral", "Atik", "Marginal", "Lainnya"]),
            new("keterangan_membran_timpani_perforasi_kanan", "Keterangan Perforasi Kanan", 30),
            new("membran_timpani_perforasi_kiri", "Perforasi Kiri", Pilihan: ["Sentral", "Atik", "Marginal", "Lainnya"]),
            new("keterangan_membran_timpani_perforasi_kiri", "Keterangan Perforasi Kiri", 30),
            new("kavum_timpani_mukosa_kanan", "Mukosa Kanan", 40),
            new("kavum_timpani_mukosa_kiri", "Mukosa Kiri", 40),
            new("kavum_timpani_osikel_kanan", "Osikel Kanan", 40),
            new("kavum_timpani_osikel_kiri", "Osikel Kiri", 40),
            new("kavum_timpani_isthmus_kanan", "Isthmus Kanan", 40),
            new("kavum_timpani_isthmus_kiri", "Isthmus Kiri", 40),
            new("kavum_timpani_anterior_kanan", "Anterior Kanan", 40),
            new("kavum_timpani_anterior_kiri", "Anterior Kiri", 40),
            new("kavum_timpani_posterior_kanan", "Posterior Kanan", 40),
            new("kavum_timpani_posterior_kiri", "Posterior Kiri", 40),
            new("lainlain_kanan", "Lain-lain Telinga Kanan", 100),
            new("lainlain_kiri", "Lain-lain Telinga Kiri", 100),
            new("kesimpulan", "Kesimpulan", 300, Wajib: true),
            new("anjuran", "Anjuran", 300, Wajib: true),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static readonly FormKlinis EKG = new(
        "btnHasilPemeriksaanEKG", "Hasil Pemeriksaan EKG", "hasil_pemeriksaan_ekg", "hasil_pemeriksaan_ekg", PemilikForm.Dokter,
        [
            new("diagnosa_klinis", "Kiriman Dari", 50, Wajib: true),
            new("kiriman_dari", "Diagnosa Klinis", 50),
            new("irama", "Irama", 40, Wajib: true),
            new("laju_jantung", "Laju Jantung", 30),
            new("gelombangp", "Gelombang P", 15),
            new("intervalpr", "Interval PR", 40),
            new("axis", "Axis", 40),
            new("kompleksqrs", "Kompleks QRS", 40),
            new("segmenst", "Segmen ST", Pilihan: ["Normal", "Tidak Normal"]),
            new("gelombangt", "Gelombang T", Pilihan: ["Normal", "Tidak Normal"]),
            new("kesimpulan", "Kesimpulan", 200, Wajib: true),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static readonly FormKlinis Echo = new(
        "btnHasilPemeriksaanECHO", "Hasil Pemeriksaan ECHO", "hasil_pemeriksaan_echo", "hasil_pemeriksaan_echo", PemilikForm.Dokter,
        [
            new("sistolik", "F Sistolik LV", 30, Wajib: true),
            new("diastolic", "F Diastolic LV", 30),
            new("kontraktilitas", "Kontraktilitas RV", 30),
            new("dimensi_ruang", "Dimensi Ruang Jantung", 50),
            new("katup", "Katup-katup", 50),
            new("analisa_segmental", "Analisa Segmental", 100),
            new("erap", "eRAP", 15),
            new("lain_lain", "Lain-lain", 100),
            new("kesimpulan", "Kesimpulan", 200, Wajib: true),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static readonly FormKlinis EchoPediatrik = new(
        "btnHasilPemeriksaanECHOPediatrik", "Hasil Pemeriksaan ECHO Pediatrik", "hasil_pemeriksaan_echo_pediatrik", "hasil_pemeriksaan_echo_pediatrik", PemilikForm.Dokter,
        [
            new("diagnosa_klinis", "Diagnosa Klinis", 50, Wajib: true),
            new("kiriman_dari", "Kiriman Dari", 50),
            new("situs", "Situs", 100),
            new("av_va", "AV-VA", 100),
            new("drainase_vena_pulmonalis", "Drainase Vena Pulmonalis", 100),
            new("katup_mitral", "Mitral", 100),
            new("katup_aorta", "Aorta", 100),
            new("katup_tricuspid", "Tricuspid", 100),
            new("katup_pulmonal", "Pulmonal", 100),
            new("katup_septum_atrium", "Septum Atrium", 100),
            new("katup_septum_ventrikal", "Septum Ventrikal", 100),
            new("katup_arkus_aorta", "Arkus Aorta", 100),
            new("katup_keterangan_lainnya", "Lain-lain", 100),
            new("ruang_jantung", "Ruang Jantung", 100),
            new("mode_ivds", "IVDS", 20),
            new("mode_ivss", "IVSS", 20),
            new("mode_lvid_dextra", "LVID dextra", 20),
            new("mode_lvid_sinistra", "LVID sinistra", 20),
            new("mode_lvpw_dextra", "LVPW dextra", 20),
            new("mode_lvpw_sinistra", "LVPW sinistra", 20),
            new("mode_ejection_fraction", "Ejection Fraction", 20),
            new("mode_fraction_shotening", "Fraction Shotening", 20),
            new("doppler", "Doppler", 100),
            new("kesimpulan", "Kesimpulan", 250, Wajib: true),
            new("saran", "Saran", 100),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static readonly FormKlinis OCT = new(
        "btnHasilPemeriksaanOCT", "Hasil Pemeriksaan OCT", "hasil_pemeriksaan_oct", "hasil_pemeriksaan_oct", PemilikForm.Dokter,
        [
            new("diagnosa_klinis", "Kiriman Dari", 50, Wajib: true),
            new("kiriman_dari", "Diagnosa Klinis", 50),
            new("hasil_pemeriksaan", "Hasil Pemeriksaan", 1000, Wajib: true),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static readonly FormKlinis SlitLamp = new(
        "btnHasilPemeriksaanSlitLamp", "Hasil Pemeriksaan Slit Lamp", "hasil_pemeriksaan_slit_lamp", "hasil_pemeriksaan_slit_lamp", PemilikForm.Dokter,
        [
            new("diagnosa_klinis", "Kiriman Dari", 50, Wajib: true),
            new("kiriman_dari", "Diagnosa Klinis", 50),
            new("hasil_pemeriksaan", "Hasil Pemeriksaan", 1000, Wajib: true),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static readonly FormKlinis Treadmill = new(
        "btnHasilPemeriksaanTreadmill", "Hasil Pemeriksaan Treadmill", "hasil_pemeriksaan_treadmill", "hasil_pemeriksaan_treadmill", PemilikForm.Dokter,
        [
            new("kiriman_dari", "Kiriman Dari", 50),
            new("diagnosa_klinis", "Diagnosa Klinis", 50, Wajib: true),
            new("protokol", "Protokol", Pilihan: ["Bruce", "Modified Bruce", "Balke", "Naughton", "Lainnya"]),
            new("keterangan_protokol", "Keterangan Protokol", 30, WajibUbah: true),
            new("td_awal", "TD Awal", 8),
            new("nadi_awal", "Nadi Awal", 5),
            new("denyut_jantung_maksimal", "Denyut Jantung Maksimal Teoritis", 5),
            new("hasil_pemeriksaan", "Hasil Pemeriksaan", 1000, Wajib: true),
            new("temuan_ekg", "Temuan EKG", 200),
            new("kapasitas_fungsional", "Kapasitas Fungsional", 200),
            new("interpretasi", "Interpretasi", 200),
            new("kesimpulan", "Kesimpulan", 300, Wajib: true),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static readonly FormKlinis USG = new(
        "btnHasilPemeriksaanUSG", "Hasil USG Kandungan", "hasil_pemeriksaan_usg", "hasil_pemeriksaan_usg", PemilikForm.Dokter,
        [
            new("diagnosa_klinis", "Kiriman Dari", 50, Wajib: true),
            new("kiriman_dari", "Diagnosa Klinis", 50),
            new("hta", "HTA", 40, Wajib: true),
            new("kantong_gestasi", "Jenis Prestasi", 6),
            new("ukuran_bokongkepala", "GS", 6),
            new("jenis_prestasi", "CRL", 30),
            new("diameter_biparietal", "DBP", 6),
            new("panjang_femur", "FL", 6),
            new("lingkar_abdomen", "AC", 6),
            new("tafsiran_berat_janin", "TBJ", 6),
            new("usia_kehamilan", "Usia Kehamilan", 15),
            new("plasenta_berimplatansi", "Plasenta Berimplatansi", 50),
            new("derajat_maturitas", "Derajat Maturitas", Pilihan: ["0", "1", "2", "3"]),
            new("jumlah_air_ketuban", "Air Ketuban", Pilihan: ["Cukup", "Berkurang"]),
            new("indek_cairan_ketuban", "Peluang Sex", 40),
            new("kelainan_kongenital", "Indeks Cairan Ketuban (ICK)", 60),
            new("peluang_sex", "Kelainan Kongenital Mayor", Pilihan: ["Laki-laki", "Perempuan", "-"]),
            new("kesimpulan", "Kesimpulan", 200, Wajib: true),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static readonly FormKlinis USGAbdomen = new(
        "btnHasilUSGAbdomen", "Hasil USG Abdomen", "hasil_pemeriksaan_usg_abdomen", "hasil_pemeriksaan_usg_abdomen", PemilikForm.Dokter,
        [
            new("diagnosa_klinis", "Kiriman Dari", 50, Wajib: true),
            new("kiriman_dari", "Diagnosa Klinis", 50),
            new("esofagus", "Esofagus", 200),
            new("colon", "Colon", 200),
            new("gaster", "Gaster", 200),
            new("hepar", "Hepar", 200),
            new("gall_blader", "Gall Blader", 200),
            new("lien", "Lien", 200),
            new("pancreas", "Pancreas", 200),
            new("ginjal_dextra", "Ginjal Dextra", 200),
            new("ginjal_sinistra", "Ginjal Sinistra", 200),
            new("kesimpulan", "Kesimpulan", 300, Wajib: true),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static readonly FormKlinis USGGynecologi = new(
        "btnHasilUSGGynecologi", "Hasil USG Gynecologi", "hasil_pemeriksaan_usg_gynecologi", "hasil_usg_gynecologi", PemilikForm.Dokter,
        [
            new("diagnosa_klinis", "Kiriman Dari", 50, Wajib: true),
            new("kiriman_dari", "Diagnosa Klinis", 50),
            new("uterus", "Uterus", 200),
            new("parametrium", "Parametrium", 200),
            new("ovarium", "Ovarium", 200),
            new("doppler", "Doppler", 200),
            new("kesimpulan", "Kesimpulan", 300, Wajib: true),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static readonly FormKlinis USGNeonatus = new(
        "btnHasilUSGNeonatus", "Hasil USG Neonatus", "hasil_pemeriksaan_usg_neonatus", "hasil_usg_neonatus", PemilikForm.Dokter,
        [
            new("diagnosa_klinis", "Kiriman Dari", 50, Wajib: true),
            new("kiriman_dari", "Diagnosa Klinis", 50),
            new("ventrikal_sinistra", "Ventrikel Sinistra", 200, Wajib: true),
            new("ventrikal_dextra", "Ventrikel Dextra", 200, Wajib: true),
            new("kesan", "Kesan", 200),
            new("kesimpulan", "Kesimpulan", 300),
            new("saran", "Saran", 200),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static readonly FormKlinis USGUrologi = new(
        "btnHasilUSGUrologi", "Hasil USG Urologi", "hasil_pemeriksaan_usg_urologi", "hasil_usg_urologi", PemilikForm.Dokter,
        [
            new("diagnosa_klinis", "Kiriman Dari", 50, Wajib: true),
            new("kiriman_dari", "Diagnosa Klinis", 50),
            new("ginjal_kanan", "Ginjal Kanan", 200, Wajib: true),
            new("ginjal_kiri", "Ginjal Kiri", 200, Wajib: true),
            new("vesica_urinaria", "Vesica Urinaria", 200),
            new("tambahan", "Tambahan", 300),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = Kelompok,
    };

    public static IReadOnlyList<FormKlinis> Semua => [EndoskopiFaringLaring, EndoskopiHidung, EndoskopiTelinga, EKG, Echo, EchoPediatrik, OCT, SlitLamp, Treadmill, USG, USGAbdomen, USGGynecologi, USGNeonatus, USGUrologi];
}
