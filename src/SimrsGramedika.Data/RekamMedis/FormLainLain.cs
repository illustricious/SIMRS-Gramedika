namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Formulir rekam medis lain yang mengikuti pola satu tabel per kunjungan.</summary>
internal static class FormLainLain
{
    public static readonly FormKlinis PenilaianPasienTerminal = new(
        "btnPenilaianPasienTerminal", "Pengkajian Pasien Terminal", "penilaian_pasien_terminal",
        "penilaian_pasien_terminal", PemilikForm.Petugas,
        [
            new("diagnosa", "Diagnosa", 500, Wajib: true),
            new("rps", "Uraian Penyakit/Kondisi Pasien Saat Ini", 500, Wajib: true),
            new("rpd", "Riwayat Penyakit/Kondisi Sebelumnya", 500, Wajib: true),
            new("keadaan_umum", "Keadaan Umum", Pilihan: ["Sedang", "Jelek", "Sangat Jelek"]),
            new("kesadaran", "Kesadaran", Pilihan: ["Compos Mentis", "Apatis", "Delirium", "Samnolen", "Sopor", "Koma"]),
            new("td", "Tekanan Darah (mmHg)", 8, Wajib: true),
            new("nadi", "Nadi (x/menit)", 5, Wajib: true),
            new("suhu", "Suhu (°C)", 5, Wajib: true),
            new("rr", "RR (x/menit)", 5),
            new("spo2", "SpO2 (%)", 5, Wajib: true),
            new("skala_nyeri", "Skala Nyeri", Pilihan: ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10"], Wajib: true),
            new("tahap_pasien_menjelang_ajal", "Tahap Pasien Menjelang Ajal",
                Pilihan: ["Menolak", "Marah", "Menawar", "Depresi", "Menerima"]),
            new("tanda_klinis_menjelang_kematian", "Tanda Klinis Menjelang Kematian",
                Pilihan: ["Kurang/Tidak Responsif", "Nadi Cepat & Melemah", "Pernapasan Tidak Teratur & Dangkal/Ngorok",
                    "Kulit Pucat", "Ekstrimitas Dingin", "Defekasi/Berkemih Tidak Sengaja", "Mata Tidak Respon Cahaya",
                    "Penurunan Tonus Otot"]),
            new("kebutuhan_spiritual_pasien", "Kebutuhan Spiritual Pasien/Keluarga", 500, Wajib: true),
        ])
    {
        SatuPerKunjungan = true,
        Batas48Jam = false,
        IkutKunciTanggal = false,
        CekWaktuRegistrasi = false,
    };

    public static readonly FormKlinis UjiFungsiKfr = new(
        "btnUjiFungsiKFR", "Uji Fungsi/Prosedur KFR", "uji_fungsi_kfr",
        "uji_fungsi_kfr", PemilikForm.Dokter,
        [
            new("diagnosis_fungsional", "Diagnosis Fungsional", 50, Wajib: true),
            new("diagnosis_medis", "Diagnosis Medis", 50, Wajib: true),
            new("hasil_didapat", "Hasil yang Didapat", 100, Wajib: true),
            new("kesimpulan", "Kesimpulan", 100, Wajib: true),
            new("rekomedasi", "Rekomendasi", 100, Wajib: true),
        ])
    {
        SatuPerKunjungan = true,
        Batas48Jam = false,
        IkutKunciTanggal = false,
        CekWaktuRegistrasi = false,
    };

    public static readonly FormKlinis PenatalaksanaanTerapiOkupasi = new(
        "btnPenatalaksanaanTerapiOkupasi", "Penatalaksanaan Terapi Okupasi", "penatalaksanaan_terapi_okupasi",
        "penatalaksanaan_terapi_okupasi", PemilikForm.Petugas,
        [
            new("keluhan_utama", "Keluhan Utama", 400, Wajib: true),
            new("rpd", "Riwayat Penyakit Dahulu", 300),
            new("rps", "Riwayat Penyakit Sekarang", 300),
            new("anamnesa_general", "Anamnesa General", 300, Wajib: true),
            new("tanda_vital", "Tanda Vital", 150, Wajib: true),
            new("pemeriksaan_penunjang", "Pemeriksaan Penunjang", 200),
            new("spesialisasi", "Spesialisasi", Pilihan: ["Pediatri", "Dewasa", "Geriatri", "Psikososial", "-"]),
            new("keterangan_spesialisasi", "Keterangan Spesialisasi", 30),
            new("pemeriksaan_okupasi_terapi", "Pemeriksaan Okupasi Terapi", 200, Wajib: true),
            new("aset", "Aset", 150),
            new("limitasi", "Limitasi", 150),
            new("diagnosa_terapi_okupasi", "Diagnosa Terapi Okupasi", 100, Wajib: true),
            new("rencana_intervensi", "Rencana Intervensi", 400, Wajib: true),
        ]) { SatuPerKunjungan = true };

    public static readonly FormKlinis PenilaianTerapiWicara = new(
        "btnPenilaianTerapiWicara", "Pengkajian Terapi Wicara", "penilaian_terapi_wicara",
        "penilaian_terapi_wicara", PemilikForm.Petugas,
        [
            new("diagnosa_terapi_wicara", "Diagnosa Terapi Wicara", 100, Wajib: true),
            new("diagnosa_medis", "Diagnosa Medis", 100, Wajib: true),
            new("anamnesa", "Anamnesa", 300, Wajib: true),
            new("suhu", "Suhu (°C)", 5),
            new("rr", "RR (x/menit)", 5),
            new("nadi", "Nadi (x/menit)", 5),
            new("td", "Tekanan Darah (mmHg)", 8),
            new("perilaku_adaptif_kontak_mata", "Perilaku Adaptif – Kontak Mata", 50),
            new("perilaku_adaptif_atensi", "Perilaku Adaptif – Atensi", 50),
            new("perilaku_adaptif_perilaku", "Perilaku Adaptif – Perilaku", 50),
            new("kemampuan_bahasa_bicara_spontan", "Kemampuan Bahasa – Bicara Spontan", 50),
            new("kemampuan_bahasa_pemahaman_bahasa", "Kemampuan Bahasa – Pemahaman Bahasa", 50),
            new("kemampuan_bahasa_pengujaran", "Kemampuan Bahasa – Pengujaran", 50),
            new("kemampuan_bahasa_membaca", "Kemampuan Bahasa – Membaca", 50),
            new("kemampuan_bahasa_penamaan", "Kemampuan Bahasa – Penamaan", 50),
            new("organ_wicara_anatomis_lip", "Organ Wicara Anatomis – Lip", 30),
            new("organ_wicara_anatomis_tongue", "Organ Wicara Anatomis – Tongue", 30),
            new("organ_wicara_anatomis_hard_palate", "Organ Wicara Anatomis – Hard Palate", 30),
            new("organ_wicara_anatomis_soft_palate", "Organ Wicara Anatomis – Soft Palate", 30),
            new("organ_wicara_anatomis_uvula", "Organ Wicara Anatomis – Uvula", 30),
            new("organ_wicara_anatomis_mandibula", "Organ Wicara Anatomis – Mandibula", 30),
            new("organ_wicara_anatomis_maxila", "Organ Wicara Anatomis – Maxilla", 30),
            new("organ_wicara_anatomis_dental", "Organ Wicara Anatomis – Dental", 30),
            new("organ_wicara_anatomis_faring", "Organ Wicara Anatomis – Faring", 30),
            new("organ_wicara_fisiologis_lip", "Organ Wicara Fisiologis – Lip", 30),
            new("organ_wicara_fisiologis_tongue", "Organ Wicara Fisiologis – Tongue", 30),
            new("organ_wicara_fisiologis_hard_palate", "Organ Wicara Fisiologis – Hard Palate", 30),
            new("organ_wicara_fisiologis_soft_palate", "Organ Wicara Fisiologis – Soft Palate", 30),
            new("organ_wicara_fisiologis_uvula", "Organ Wicara Fisiologis – Uvula", 30),
            new("organ_wicara_fisiologis_mandibula", "Organ Wicara Fisiologis – Mandibula", 30),
            new("organ_wicara_fisiologis_maxilla", "Organ Wicara Fisiologis – Maxilla", 30),
            new("organ_wicara_fisiologis_dental", "Organ Wicara Fisiologis – Dental", 30),
            new("organ_wicara_fisiologis_faring", "Organ Wicara Fisiologis – Faring", 30),
            new("aktifitas_oral_menghisap", "Aktivitas Oral – Menghisap", 150),
            new("aktifitas_oral_mengunyah", "Aktivitas Oral – Mengunyah", 150),
            new("aktifitas_oral_meniup", "Aktivitas Oral – Meniup", 150),
            new("kemampuan_artikulasi_subtitusi", "Artikulasi – Substitusi", 150),
            new("kemampuan_artikulasi_omisi", "Artikulasi – Omisi", 150),
            new("kemampuan_artikulasi_distorsi", "Artikulasi – Distorsi", 150),
            new("kemampuan_artikulasi_adisi", "Artikulasi – Adisi", 150),
            new("resonasi", "Resonansi", Pilihan: ["Hiponasal", "Hipernasal", "Normal"]),
            new("kemampuan_suara_nada", "Suara – Nada", Pilihan: ["Nada", "Resonansi", "Rendah", "Monoton", "Normal"], Awal: "Resonansi"),
            new("kemampuan_suara_kualitas", "Suara – Kualitas", Pilihan: ["Hoarssness", "Hassness", "Normal"]),
            new("kemampuan_suara_kenyaringan", "Suara – Kenyaringan", Pilihan: ["Nyaring", "Tidak Nyaring"]),
            new("kemampuan_irama_kelancaran", "Kemampuan Irama Kelancaran", Pilihan: ["Gagap Primer", "Gagap Sekunder"]),
            new("kemampuan_menelan", "Kemampuan Menelan", 150),
            new("pernafasan", "Pernapasan", 150),
            new("tingkat_komunikasi_dekoding_pendengaran", "Dekoding – Pendengaran", 30),
            new("tingkat_komunikasi_dekoding_penglihatan", "Dekoding – Penglihatan", 30),
            new("tingkat_komunikasi_dekoding_kinesik", "Dekoding – Taktil/Kinesik", 30),
            new("tingkat_komunikasi_enkoding_bicara", "Enkoding – Bicara", 30),
            new("tingkat_komunikasi_enkoding_tulisan", "Enkoding – Tulisan", 30),
            new("tingkat_komunikasi_enkoding_mimik", "Enkoding – Mimik", 30),
            new("tingkat_komunikasi_enkoding_gesture", "Enkoding – Gestur", 30),
            new("penunjang_medis", "Penunjang Medis", 150),
            new("perencanaan_terapi_tujuan", "Tujuan Terapi Wicara", 150),
            new("perencanaan_terapi_program", "Program Terapi Wicara", 150),
            new("edukasi", "Edukasi", 150),
            new("tindak_lanjut", "Tindak Lanjut", 150),
        ])
    {
        SatuPerKunjungan = true,
        Batas48Jam = false,
        IkutKunciTanggal = false,
        CekWaktuRegistrasi = false,
    };

    public static IReadOnlyList<FormKlinis> Semua =>
        [PenilaianPasienTerminal, UjiFungsiKfr, PenatalaksanaanTerapiOkupasi, PenilaianTerapiWicara];
}
