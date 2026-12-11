namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Pengkajian awal keperawatan rawat inap umum (<c>RMPenilaianAwalKeperawatanRanap.java</c>), dengan skala Morse, Sydney dan skrining gizi.</summary>
public static class FormKeperawatanRanap
{
    private static readonly (string Pilihan, int Nilai)[][] Morse =
    [
        [("Tidak", 0), ("Ya", 25)],
        [("Tidak", 0), ("Ya", 15)],
        [("Tidak Ada/Kursi Roda/Perawat/Tirah Baring", 0), ("Tongkat/Alat Penopang", 15), ("Berpegangan Pada Perabot", 30)],
        [("Tidak", 0), ("Ya", 20)],
        [("Normal/Tirah Baring/Imobilisasi", 0), ("Lemah", 10), ("Terganggu", 20)],
        [("Sadar Akan Kemampuan Diri Sendiri", 0), ("Sering Lupa Akan Keterbatasan Yang Dimiliki", 15)],
    ];

    /// <summary>Nilai bila "Ya" pada tiap butir skala Sydney.</summary>
    private static readonly int[] NilaiSydney = [4, 3, 3, 3, 2, 2, 2, 2, 1, 1, 1];

    private static readonly string[] PilihanGizi1 =
        ["Tidak ada penurunan berat badan", "Tidak yakin/ tidak tahu/ terasa baju lebih longgar", "Ya 1-5 kg", "Ya 6-10 kg", "Ya 11-15 kg", "Ya > 15 kg"];
    private static readonly int[] NilaiGizi1 = [0, 2, 1, 2, 3, 4];

    private static string Ambil(IDictionary<string, string> isi, string kolom) => isi.TryGetValue(kolom, out var v) ? v : "";

    public static readonly FormKlinis PenilaianAwal = new(
        "btnPenilaianAwalKeperawatanRanap", "Pengkajian Awal Keperawatan Rawat Inap Umum",
        "penilaian_awal_keperawatan_ranap", "penilaian_awal_keperawatan_ranap", PemilikForm.Petugas,
        [
            new("nip2", "Pengkaji 2", 20, Wajib: true, LookupSql: "SELECT nip AS kode,nama FROM petugas ORDER BY nama", Bagian: "Pengkaji dan DPJP"),
            new("kd_dokter", "DPJP", 20, Wajib: true, LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("informasi", "Informasi", Pilihan: ["Autoanamnesis", "Alloanamnesis"], Bagian: "I. Riwayat Kesehatan"),
            new("ket_informasi", "Keterangan Informasi", Maks: 30),
            new("tiba_diruang_rawat", "Tiba di Ruang Rawat", Pilihan: ["Jalan Tanpa Bantuan", "Kursi Roda", "Brankar"]),
            new("kasus_trauma", "Kasus Trauma", Pilihan: ["Trauma", "Non Trauma"]),
            new("cara_masuk", "Cara Masuk", Pilihan: ["Poli", "IGD", "Lain-lain"]),
            new("rps", "Riwayat Penyakit Sekarang", Maks: 300, Wajib: true),
            new("rpd", "Riwayat Penyakit Dahulu", Maks: 100),
            new("rpk", "Riwayat Penyakit Keluarga", Maks: 100),
            new("rpo", "Riwayat Pengobatan", Maks: 100),
            new("riwayat_pembedahan", "Pembedahan", Maks: 40),
            new("riwayat_dirawat_dirs", "Dirawat Dirs", Maks: 40),
            new("alat_bantu_dipakai", "Alat Bantu Dipakai", Pilihan: ["Tidak Ada", "Kacamata", "Prothesa", "Alat Bantu Dengar", "Lain-lain"]),
            new("riwayat_kehamilan", "Kehamilan", Pilihan: ["Tidak", "Ya"]),
            new("riwayat_kehamilan_perkiraan", "Kehamilan Perkiraan", Maks: 30),
            new("riwayat_tranfusi", "Tranfusi", Maks: 40),
            new("riwayat_alergi", "Alergi", Maks: 40),
            new("riwayat_merokok", "Merokok", Pilihan: ["Tidak", "Ya"]),
            new("riwayat_merokok_jumlah", "Merokok Jumlah", Maks: 5),
            new("riwayat_alkohol", "Alkohol", Pilihan: ["Tidak", "Ya"]),
            new("riwayat_alkohol_jumlah", "Alkohol Jumlah", Maks: 5),
            new("riwayat_narkoba", "Narkoba", Pilihan: ["Tidak", "Ya"]),
            new("riwayat_olahraga", "Olahraga", Pilihan: ["Tidak", "Ya"]),
            new("pemeriksaan_mental", "Mental", Maks: 40, Bagian: "II. Pemeriksaan Fisik"),
            new("pemeriksaan_keadaan_umum", "Keadaan Umum", Pilihan: ["Baik", "Sedang", "Buruk"]),
            new("pemeriksaan_gcs", "GCS", Maks: 10),
            new("pemeriksaan_td", "TD (mmHg)", Maks: 8),
            new("pemeriksaan_nadi", "Nadi (x/menit)", Maks: 5),
            new("pemeriksaan_rr", "RR (x/menit)", Maks: 5),
            new("pemeriksaan_suhu", "Suhu (°C)", Maks: 5),
            new("pemeriksaan_spo2", "SpO2 (%)", Maks: 5),
            new("pemeriksaan_bb", "BB (Kg)", Maks: 5),
            new("pemeriksaan_tb", "TB (Cm)", Maks: 5),
            new("pemeriksaan_susunan_kepala", "Susunan Kepala", Pilihan: ["TAK", "Hydrocephalus", "Hematoma", "Lain-lain"], Bagian: "III. Pemeriksaan Sistem Organ"),
            new("pemeriksaan_susunan_kepala_keterangan", "Susunan Kepala Keterangan", Maks: 50),
            new("pemeriksaan_susunan_wajah", "Susunan Wajah", Pilihan: ["TAK", "Asimetris", "Kelainan Kongenital"]),
            new("pemeriksaan_susunan_wajah_keterangan", "Susunan Wajah Keterangan", Maks: 50),
            new("pemeriksaan_susunan_leher", "Susunan Leher", Pilihan: ["TAK", "Kaku Kuduk", "Pembesaran Thyroid", "Pembesaran KGB"]),
            new("pemeriksaan_susunan_kejang", "Susunan Kejang", Pilihan: ["TAK", "Kuat", "Ada"]),
            new("pemeriksaan_susunan_kejang_keterangan", "Susunan Kejang Keterangan", Maks: 50),
            new("pemeriksaan_susunan_sensorik", "Susunan Sensorik", Pilihan: ["TAK", "Sakit Nyeri", "Rasa kebas"]),
            new("pemeriksaan_kardiovaskuler_denyut_nadi", "Kardiovaskuler Denyut Nadi", Pilihan: ["Teratur", "Tidak Teratur"]),
            new("pemeriksaan_kardiovaskuler_sirkulasi", "Kardiovaskuler Sirkulasi", Pilihan: ["Akral Hangat", "Akral Dingin", "Edema"]),
            new("pemeriksaan_kardiovaskuler_sirkulasi_keterangan", "Kardiovaskuler Sirkulasi Keterangan", Maks: 50),
            new("pemeriksaan_kardiovaskuler_pulsasi", "Kardiovaskuler Pulsasi", Pilihan: ["Kuat", "Lemah", "Lain-lain"]),
            new("pemeriksaan_respirasi_pola_nafas", "Respirasi Pola Nafas", Pilihan: ["Normal", "Bradipnea", "Tachipnea"]),
            new("pemeriksaan_respirasi_retraksi", "Respirasi Retraksi", Pilihan: ["Tidak Ada", "Ringan", "Berat"]),
            new("pemeriksaan_respirasi_suara_nafas", "Respirasi Suara Nafas", Pilihan: ["Vesikuler", "Wheezing", "Rhonki"]),
            new("pemeriksaan_respirasi_volume_pernafasan", "Respirasi Volume Pernafasan", Pilihan: ["Normal", "Hiperventilasi", "Hipoventilasi"]),
            new("pemeriksaan_respirasi_jenis_pernafasan", "Respirasi Jenis Pernafasan", Pilihan: ["Pernafasan Dada", "Alat Bantu Pernafasaan"]),
            new("pemeriksaan_respirasi_jenis_pernafasan_keterangan", "Respirasi Jenis Pernafasan Keterangan", Maks: 50),
            new("pemeriksaan_respirasi_irama_nafas", "Respirasi Irama Nafas", Pilihan: ["Teratur", "Tidak Teratur"]),
            new("pemeriksaan_respirasi_batuk", "Respirasi Batuk", Pilihan: ["Tidak", "Ya : Produktif", "Ya : Non Produktif"]),
            new("pemeriksaan_gastrointestinal_mulut", "Gastrointestinal Mulut", Pilihan: ["TAK", "Stomatitis", "Mukosa Kering", "Bibir Pucat", "Lain-lain"]),
            new("pemeriksaan_gastrointestinal_mulut_keterangan", "Gastrointestinal Mulut Keterangan", Maks: 50),
            new("pemeriksaan_gastrointestinal_gigi", "Gastrointestinal Gigi", Pilihan: ["TAK", "Karies", "Goyang", "Lain-lain"]),
            new("pemeriksaan_gastrointestinal_gigi_keterangan", "Gastrointestinal Gigi Keterangan", Maks: 50),
            new("pemeriksaan_gastrointestinal_lidah", "Gastrointestinal Lidah", Pilihan: ["TAK", "Kotor", "Gerak Asimetris", "Lain-lain"]),
            new("pemeriksaan_gastrointestinal_lidah_keterangan", "Gastrointestinal Lidah Keterangan", Maks: 50),
            new("pemeriksaan_gastrointestinal_tenggorokan", "Gastrointestinal Tenggorokan", Pilihan: ["TAK", "Gangguan Menelan", "Sakit Menelan", "Lain-lain"]),
            new("pemeriksaan_gastrointestinal_tenggorokan_keterangan", "Gastrointestinal Tenggorokan Keterangan", Maks: 50),
            new("pemeriksaan_gastrointestinal_abdomen", "Gastrointestinal Abdomen", Pilihan: ["Supel", "Asictes", " Tegang", "Nyeri Tekan/Lepas", "Lain-lain"]),
            new("pemeriksaan_gastrointestinal_abdomen_keterangan", "Gastrointestinal Abdomen Keterangan", Maks: 50),
            new("pemeriksaan_gastrointestinal_peistatik_usus", "Gastrointestinal Peistatik Usus", Pilihan: ["TAK", "Tidak Ada Bising Usus", "Hiperistaltik"]),
            new("pemeriksaan_gastrointestinal_anus", "Gastrointestinal Anus", Pilihan: ["TAK", "Atresia Ani"]),
            new("pemeriksaan_neurologi_pengelihatan", "Neurologi Pengelihatan", Pilihan: ["TAK", "Ada Kelainan"]),
            new("pemeriksaan_neurologi_pengelihatan_keterangan", "Neurologi Pengelihatan Keterangan", Maks: 50),
            new("pemeriksaan_neurologi_alat_bantu_penglihatan", "Neurologi Alat Bantu Penglihatan", Pilihan: ["Tidak", "Kacamata", "Lensa Kontak"]),
            new("pemeriksaan_neurologi_pendengaran", "Neurologi Pendengaran", Pilihan: ["TAK", "Berdengung", "Nyeri", "Tuli", "Keluar Cairan", "Lain-lain"]),
            new("pemeriksaan_neurologi_bicara", "Neurologi Bicara", Pilihan: ["Jelas", "Tidak Jelas"]),
            new("pemeriksaan_neurologi_bicara_keterangan", "Neurologi Bicara Keterangan", Maks: 50),
            new("pemeriksaan_neurologi_sensorik", "Neurologi Sensorik", Pilihan: ["TAK", "Sakit Nyeri", "Rasa Kebas", "Lain-lain"]),
            new("pemeriksaan_neurologi_motorik", "Neurologi Motorik", Pilihan: ["TAK", "Hemiparese", "Tetraparese", "Tremor", "Lain-lain"]),
            new("pemeriksaan_neurologi_kekuatan_otot", "Neurologi Kekuatan Otot", Pilihan: ["Kuat", "Lemah"]),
            new("pemeriksaan_integument_warnakulit", "Integument Warnakulit", Pilihan: ["Pucat", "Sianosis", "Normal", "Lain-lain"]),
            new("pemeriksaan_integument_turgor", "Integument Turgor", Pilihan: ["Baik", "Sedang", "Buruk"]),
            new("pemeriksaan_integument_kulit", "Integument Kulit", Pilihan: ["Normal", "Rash/Kemerahan", "Luka", "Memar", "Ptekie", "Bula"]),
            new("pemeriksaan_integument_dekubitas", "Integument Dekubitas", Pilihan: ["Tidak Ada", "Usia > 65 tahun", "Obesitas", "Imobilisasi", "Paraplegi/Vegetative State", "Dirawat Di HCU", "Penyakit Kronis (DM, CHF, CKD)", "Inkontinentia Uri/Alvi"]),
            new("pemeriksaan_muskuloskletal_pergerakan_sendi", "Muskuloskletal Pergerakan Sendi", Pilihan: ["Bebas", "Terbatas"]),
            new("pemeriksaan_muskuloskletal_kekauatan_otot", "Muskuloskletal Kekauatan Otot", Pilihan: ["Baik", "Lemah", "Tremor"]),
            new("pemeriksaan_muskuloskletal_nyeri_sendi", "Muskuloskletal Nyeri Sendi", Pilihan: ["Tidak Ada", "Ada"]),
            new("pemeriksaan_muskuloskletal_nyeri_sendi_keterangan", "Muskuloskletal Nyeri Sendi Keterangan", Maks: 50),
            new("pemeriksaan_muskuloskletal_oedema", "Muskuloskletal Oedema", Pilihan: ["Tidak Ada", "Ada"]),
            new("pemeriksaan_muskuloskletal_oedema_keterangan", "Muskuloskletal Oedema Keterangan", Maks: 50),
            new("pemeriksaan_muskuloskletal_fraktur", "Muskuloskletal Fraktur", Pilihan: ["Tidak Ada", "Ada"]),
            new("pemeriksaan_muskuloskletal_fraktur_keterangan", "Muskuloskletal Fraktur Keterangan", Maks: 50),
            new("pemeriksaan_eliminasi_bab_frekuensi_jumlah", "Eliminasi Bab Frekuensi Jumlah", Maks: 5, Bagian: "IV. Eliminasi"),
            new("pemeriksaan_eliminasi_bab_frekuensi_durasi", "Eliminasi Bab Frekuensi Durasi", Maks: 10),
            new("pemeriksaan_eliminasi_bab_konsistensi", "Eliminasi Bab Konsistensi", Maks: 30),
            new("pemeriksaan_eliminasi_bab_warna", "Eliminasi Bab Warna", Maks: 30),
            new("pemeriksaan_eliminasi_bak_frekuensi_jumlah", "Eliminasi Bak Frekuensi Jumlah", Maks: 5),
            new("pemeriksaan_eliminasi_bak_frekuensi_durasi", "Eliminasi Bak Frekuensi Durasi", Maks: 10),
            new("pemeriksaan_eliminasi_bak_warna", "Eliminasi Bak Warna", Maks: 30),
            new("pemeriksaan_eliminasi_bak_lainlain", "Eliminasi Bak Lainlain", Maks: 30),
            new("pola_aktifitas_makanminum", "Aktifitas Makanminum", Pilihan: ["Mandiri", "Bantuan Orang Lain"], Bagian: "V. Pola Aktivitas, Nutrisi dan Tidur"),
            new("pola_aktifitas_mandi", "Aktifitas Mandi", Pilihan: ["Mandiri", "Bantuan Orang Lain"]),
            new("pola_aktifitas_eliminasi", "Aktifitas Eliminasi", Pilihan: ["Mandiri", "Bantuan Orang Lain"]),
            new("pola_aktifitas_berpakaian", "Aktifitas Berpakaian", Pilihan: ["Mandiri", "Bantuan Orang Lain"]),
            new("pola_aktifitas_berpindah", "Aktifitas Berpindah", Pilihan: ["Mandiri", "Bantuan Orang Lain"]),
            new("pola_nutrisi_frekuesi_makan", "Nutrisi Frekuesi Makan", Maks: 3),
            new("pola_nutrisi_jenis_makanan", "Nutrisi Jenis Makanan", Maks: 20),
            new("pola_nutrisi_porsi_makan", "Nutrisi Porsi Makan", Maks: 3),
            new("pola_tidur_lama_tidur", "Tidur Lama Tidur", Maks: 3),
            new("pola_tidur_gangguan", "Tidur Gangguan", Pilihan: ["Tidak Ada Gangguan", "Insomnia"]),
            new("pengkajian_fungsi_kemampuan_sehari", "Kemampuan Sehari", Pilihan: ["Mandiri", "Bantuan Minimal", "Bantuan Sebagian", "Ketergantungan Total"], Bagian: "VI. Pengkajian Fungsi"),
            new("pengkajian_fungsi_aktifitas", "Aktifitas", Pilihan: ["Tirah Baring", "Duduk", "Berjalan"]),
            new("pengkajian_fungsi_berjalan", "Berjalan", Pilihan: ["TAK", "Penurunan Kekuatan/ROM", "Paralisis", "Sering Jatuh", "Deformitas", "Hilang Keseimbangan", "Riwayat Patah Tulang", "Lain-lain"]),
            new("pengkajian_fungsi_berjalan_keterangan", "Berjalan Keterangan", Maks: 40),
            new("pengkajian_fungsi_ambulasi", "Ambulasi", Pilihan: ["Walker", "Tongkat", "Kursi Roda", "Tidak Menggunakan"]),
            new("pengkajian_fungsi_ekstrimitas_atas", "Ekstrimitas Atas", Pilihan: ["TAK", "Lemah", "Oedema", "Tidak Simetris", "Lain-lain"]),
            new("pengkajian_fungsi_ekstrimitas_atas_keterangan", "Ekstrimitas Atas Keterangan", Maks: 40),
            new("pengkajian_fungsi_ekstrimitas_bawah", "Ekstrimitas Bawah", Pilihan: ["TAK", "Varises", "Oedema", "Tidak Simetris", "Lain-lain"]),
            new("pengkajian_fungsi_ekstrimitas_bawah_keterangan", "Ekstrimitas Bawah Keterangan", Maks: 40),
            new("pengkajian_fungsi_menggenggam", "Menggenggam", Pilihan: ["Tidak Ada Kesulitan", "Terakhir", "Lain-lain"]),
            new("pengkajian_fungsi_menggenggam_keterangan", "Menggenggam Keterangan", Maks: 40),
            new("pengkajian_fungsi_koordinasi", "Koordinasi", Pilihan: ["Tidak Ada Kesulitan", "Ada Masalah"]),
            new("pengkajian_fungsi_koordinasi_keterangan", "Koordinasi Keterangan", Maks: 40),
            new("pengkajian_fungsi_kesimpulan", "Kesimpulan", Pilihan: ["Ya (Co DPJP)", "Tidak (Tidak Perlu Co DPJP)"]),
            new("riwayat_psiko_kondisi_psiko", "Psiko Kondisi Psiko", Pilihan: ["Tidak Ada Masalah", "Marah", "Takut", "Depresi", "Cepat Lelah", "Cemas", "Gelisah", "Sulit Tidur", "Lain-lain"], Bagian: "VII. Psikososial, Spiritual dan Budaya"),
            new("riwayat_psiko_gangguan_jiwa", "Psiko Gangguan Jiwa", Pilihan: ["Ya", "Tidak"]),
            new("riwayat_psiko_perilaku", "Psiko Perilaku", Pilihan: ["Tidak Ada Masalah", "Perilaku Kekerasan", "Gangguan Efek", "Gangguan Memori", "Halusinasi", "Kecenderungan Percobaan Bunuh Diri", "Lain-lain"]),
            new("riwayat_psiko_perilaku_keterangan", "Psiko Perilaku Keterangan", Maks: 40),
            new("riwayat_psiko_hubungan_keluarga", "Psiko Hubungan Keluarga", Pilihan: ["Harmonis", "Kurang Harmonis", "Tidak Harmonis", "Konflik Besar"]),
            new("riwayat_psiko_tinggal", "Psiko Tinggal", Pilihan: ["Sendiri", "Orang Tua", "Suami/Istri", "Keluarga", "Lain-lain"]),
            new("riwayat_psiko_tinggal_keterangan", "Psiko Tinggal Keterangan", Maks: 40),
            new("riwayat_psiko_nilai_kepercayaan", "Psiko Nilai Kepercayaan", Pilihan: ["Tidak Ada", "Ada"]),
            new("riwayat_psiko_nilai_kepercayaan_keterangan", "Psiko Nilai Kepercayaan Keterangan", Maks: 40),
            new("riwayat_psiko_pendidikan_pj", "Psiko Pendidikan Pj", Pilihan: ["-", "TS", "TK", "SD", "SMP", "SMA", "SLTA/SEDERAJAT", "D1", "D2", "D3", "D4", "S1", "S2", "S3"]),
            new("riwayat_psiko_edukasi_diberikan", "Psiko Edukasi Diberikan", Pilihan: ["Pasien", "Keluarga"]),
            new("riwayat_psiko_edukasi_diberikan_keterangan", "Psiko Edukasi Diberikan Keterangan", Maks: 40),
            new("penilaian_nyeri", "Nyeri", Pilihan: ["Tidak Ada Nyeri", "Nyeri Akut", "Nyeri Kronis"], Bagian: "VIII. Penilaian Nyeri"),
            new("penilaian_nyeri_penyebab", "Nyeri Penyebab", Pilihan: ["Proses Penyakit", "Benturan", "Lain-lain"]),
            new("penilaian_nyeri_ket_penyebab", "Nyeri Ket Penyebab", Maks: 50),
            new("penilaian_nyeri_kualitas", "Nyeri Kualitas", Pilihan: ["Seperti Tertusuk", "Berdenyut", "Teriris", "Tertindih", "Tertiban", "Lain-lain"]),
            new("penilaian_nyeri_ket_kualitas", "Nyeri Ket Kualitas", Maks: 50),
            new("penilaian_nyeri_lokasi", "Nyeri Lokasi", Maks: 50),
            new("penilaian_nyeri_menyebar", "Nyeri Menyebar", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_nyeri_skala", "Nyeri Skala", Pilihan: ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10"]),
            new("penilaian_nyeri_waktu", "Nyeri Waktu", Maks: 5),
            new("penilaian_nyeri_hilang", "Nyeri Hilang", Pilihan: ["Istirahat", "Medengar Musik", "Minum Obat"]),
            new("penilaian_nyeri_ket_hilang", "Nyeri Ket Hilang", Maks: 50),
            new("penilaian_nyeri_diberitahukan_dokter", "Nyeri Diberitahukan Dokter", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_nyeri_jam_diberitahukan_dokter", "Nyeri Jam Diberitahukan Dokter", Maks: 10),
            new("penilaian_jatuhmorse_skala1", "1. Riwayat Jatuh (1 Tahun Terakhir)", Pilihan: ["Tidak", "Ya"], Bagian: "IX. Risiko Jatuh (Morse)"),
            new("penilaian_jatuhmorse_nilai1", "Nilai Morse 1", Otomatis: true),
            new("penilaian_jatuhmorse_skala2", "2. Diagnosis Sekunder (≥ 2 Diagnosis Medis)", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuhmorse_nilai2", "Nilai Morse 2", Otomatis: true),
            new("penilaian_jatuhmorse_skala3", "3. Alat Bantu", Pilihan: ["Tidak Ada/Kursi Roda/Perawat/Tirah Baring", "Tongkat/Alat Penopang", "Berpegangan Pada Perabot"]),
            new("penilaian_jatuhmorse_nilai3", "Nilai Morse 3", Otomatis: true),
            new("penilaian_jatuhmorse_skala4", "4. Terpasang Infus", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuhmorse_nilai4", "Nilai Morse 4", Otomatis: true),
            new("penilaian_jatuhmorse_skala5", "5. Gaya Berjalan", Pilihan: ["Normal/Tirah Baring/Imobilisasi", "Lemah", "Terganggu"]),
            new("penilaian_jatuhmorse_nilai5", "Nilai Morse 5", Otomatis: true),
            new("penilaian_jatuhmorse_skala6", "6. Status Mental", Pilihan: ["Sadar Akan Kemampuan Diri Sendiri", "Sering Lupa Akan Keterbatasan Yang Dimiliki"]),
            new("penilaian_jatuhmorse_nilai6", "Nilai Morse 6", Otomatis: true),
            new("penilaian_jatuhmorse_totalnilai", "Total Nilai Morse", Otomatis: true),
            new("penilaian_jatuhsydney_skala1", "1. Gangguan Gaya Berjalan (Diseret, Menghentak, Diayun)", Pilihan: ["Tidak", "Ya"], Bagian: "X. Risiko Jatuh (Sydney)"),
            new("penilaian_jatuhsydney_nilai1", "Nilai Sydney 1", Otomatis: true),
            new("penilaian_jatuhsydney_skala2", "2. Pusing / Pingsan Pada Posisi Tegak", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuhsydney_nilai2", "Nilai Sydney 2", Otomatis: true),
            new("penilaian_jatuhsydney_skala3", "3. Kebingungan Setiap Saat", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuhsydney_nilai3", "Nilai Sydney 3", Otomatis: true),
            new("penilaian_jatuhsydney_skala4", "4. Nokturia / Inkontinen", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuhsydney_nilai4", "Nilai Sydney 4", Otomatis: true),
            new("penilaian_jatuhsydney_skala5", "5. Kebingungan Intermiten", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuhsydney_nilai5", "Nilai Sydney 5", Otomatis: true),
            new("penilaian_jatuhsydney_skala6", "6. Kelemahan Umum", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuhsydney_nilai6", "Nilai Sydney 6", Otomatis: true),
            new("penilaian_jatuhsydney_skala7", "7. Obat-obat Berisiko Tinggi", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuhsydney_nilai7", "Nilai Sydney 7", Otomatis: true),
            new("penilaian_jatuhsydney_skala8", "8. Riwayat Jatuh Dalam 12 Bulan Sebelumnya", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuhsydney_nilai8", "Nilai Sydney 8", Otomatis: true),
            new("penilaian_jatuhsydney_skala9", "9. Osteoporosis", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuhsydney_nilai9", "Nilai Sydney 9", Otomatis: true),
            new("penilaian_jatuhsydney_skala10", "10. Gangguan Pendengaran dan/atau Penglihatan", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuhsydney_nilai10", "Nilai Sydney 10", Otomatis: true),
            new("penilaian_jatuhsydney_skala11", "11. Usia 70 Tahun ke Atas", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuhsydney_nilai11", "Nilai Sydney 11", Otomatis: true),
            new("penilaian_jatuhsydney_totalnilai", "Total Nilai Sydney", Otomatis: true),
            new("skrining_gizi1", "1. Penurunan Berat Badan Tanpa Diinginkan (6 Bulan)", Pilihan: ["Tidak ada penurunan berat badan", "Tidak yakin/ tidak tahu/ terasa baju lebih longgar", "Ya 1-5 kg", "Ya 6-10 kg", "Ya 11-15 kg", "Ya > 15 kg"], Bagian: "XI. Skrining Gizi"),
            new("nilai_gizi1", "Nilai Gizi 1", Otomatis: true),
            new("skrining_gizi2", "2. Asupan Makan Berkurang Karena Nafsu Makan Menurun", Pilihan: ["Tidak", "Ya"]),
            new("nilai_gizi2", "Nilai Gizi 2", Otomatis: true),
            new("nilai_total_gizi", "Total Nilai Gizi", Otomatis: true),
            new("skrining_gizi_diagnosa_khusus", "Gizi Diagnosa Khusus", Pilihan: ["Tidak", "Ya"]),
            new("skrining_gizi_ket_diagnosa_khusus", "Gizi Ket Diagnosa Khusus", Maks: 50),
            new("skrining_gizi_diketahui_dietisen", "Gizi Diketahui Dietisen", Pilihan: ["Tidak", "Ya"]),
            new("skrining_gizi_jam_diketahui_dietisen", "Gizi Jam Diketahui Dietisen", Maks: 10),
            new("rencana", "Rencana Keperawatan Lainnya", Maks: 200, Bagian: "XII. Rencana Keperawatan"),
        ])
    {
        KolomPemilikKhusus = "nip1",
        SatuPerKunjungan = true,
        Rincian =
        [
            new("penilaian_awal_keperawatan_ranap_masalah", "kode_masalah", "Masalah Keperawatan",
                "SELECT kode_masalah AS kode,nama_masalah AS nama FROM master_masalah_keperawatan ORDER BY kode_masalah",
                "btnMasterMasalahKeperawatan"),
            new("penilaian_awal_keperawatan_ranap_rencana", "kode_rencana", "Rencana Keperawatan",
                "SELECT kode_rencana AS kode,rencana_keperawatan AS nama,kode_masalah AS induk FROM master_rencana_keperawatan ORDER BY kode_rencana",
                "btnMasterRencanaKeperawatan", "penilaian_awal_keperawatan_ranap_masalah"),
        ],
        Hitung = isi =>
        {
            var morse = 0;
            for (var i = 0; i < Morse.Length; i++)
            {
                var nilai = Morse[i].FirstOrDefault(x => x.Pilihan == Ambil(isi, $"penilaian_jatuhmorse_skala{i + 1}")).Nilai;
                isi[$"penilaian_jatuhmorse_nilai{i + 1}"] = nilai.ToString();
                morse += nilai;
            }
            isi["penilaian_jatuhmorse_totalnilai"] = morse.ToString();

            var sydney = 0;
            for (var i = 0; i < NilaiSydney.Length; i++)
            {
                var nilai = Ambil(isi, $"penilaian_jatuhsydney_skala{i + 1}") == "Ya" ? NilaiSydney[i] : 0;
                isi[$"penilaian_jatuhsydney_nilai{i + 1}"] = nilai.ToString();
                sydney += nilai;
            }
            isi["penilaian_jatuhsydney_totalnilai"] = sydney.ToString();

            var indeks = Array.IndexOf(PilihanGizi1, Ambil(isi, "skrining_gizi1"));
            var gizi1 = indeks >= 0 ? NilaiGizi1[indeks] : 0;
            var gizi2 = Ambil(isi, "skrining_gizi2") == "Ya" ? 1 : 0;
            isi["nilai_gizi1"] = gizi1.ToString();
            isi["nilai_gizi2"] = gizi2.ToString();
            isi["nilai_total_gizi"] = (gizi1 + gizi2).ToString();
        },
        Keterangan = isi =>
        {
            var morse = int.TryParse(isi.GetValueOrDefault("penilaian_jatuhmorse_totalnilai"), out var m) ? m : 0;
            var sydney = int.TryParse(isi.GetValueOrDefault("penilaian_jatuhsydney_totalnilai"), out var s) ? s : 0;
            var teksMorse = morse < 25 ? "Tingkat Resiko : Risiko Rendah (0-24), Tindakan : Intervensi pencegahan risiko jatuh standar"
                : morse < 45 ? "Tingkat Resiko : Risiko Sedang (25-44), Tindakan : Intervensi pencegahan risiko jatuh standar"
                : "Tingkat Resiko : Risiko Tinggi (> 45), Tindakan : Intervensi pencegahan risiko jatuh standar dan Intervensi risiko jatuh tinggi";
            var teksSydney = sydney < 4 ? "Tingkat Resiko : Risiko Rendah (1-3), Tindakan : Intervensi pencegahan risiko standar"
                : "Tingkat Resiko : Risiko Sedang (> 4), Tindakan : Intervensi pencegahan risiko tinggi";
            return $"Morse: {teksMorse}" + System.Environment.NewLine + $"Sydney: {teksSydney}";
        },
    };
}
