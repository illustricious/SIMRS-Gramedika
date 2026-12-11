namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Pengkajian awal keperawatan rawat inap bayi/anak (<c>RMPenilaianAwalKeperawatanRanapBayiAnak.java</c>): gizi, Humpty Dumpty dan nyeri FLACC.</summary>
public static class FormKeperawatanRanapBayiAnak
{
    /// <summary>Nilai tiap pilihan skala Humpty Dumpty, berurutan sesuai pilihan.</summary>
    private static readonly int[][] Humpty =
    [
        [4, 3, 2, 1], [2, 1], [4, 3, 2, 1], [3, 2, 1], [4, 3, 2, 1], [3, 2, 1], [3, 2, 1],
    ];

    private static string Ambil(IDictionary<string, string> isi, string kolom) => isi.TryGetValue(kolom, out var v) ? v : "";

    public static readonly FormKlinis PenilaianAwal = new(
        "btnPenilaianAwalKeperawatanRanapBayiAnak", "Pengkajian Awal Keperawatan Rawat Inap Bayi/Anak",
        "penilaian_awal_keperawatan_ranap_bayi", "penilaian_awal_keperawatan_ranap_bayi", PemilikForm.Petugas,
        [
            new("nip2", "Pengkaji 2", 20, Wajib: true, LookupSql: "SELECT nip AS kode,nama FROM petugas ORDER BY nama", Bagian: "Pengkaji dan DPJP"),
            new("kd_dokter", "DPJP", 20, Wajib: true, LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("informasi", "Informasi", Pilihan: ["Autoanamnesis", "Alloanamnesis"], Bagian: "I. Riwayat Kesehatan"),
            new("ket_informasi", "Keterangan Informasi", Maks: 30),
            new("tiba_diruang_rawat", "Tiba di Ruang Rawat", Pilihan: ["Jalan Tanpa Bantuan", "Kursi Roda", "Brankar"]),
            new("rps", "Riwayat Penyakit Sekarang", Maks: 300, Wajib: true),
            new("rpd", "Riwayat Penyakit Dahulu", Maks: 150),
            new("rpk", "Riwayat Penyakit Keluarga", Maks: 150),
            new("rpo", "Riwayat Pengobatan", Maks: 150),
            new("alergi", "Alergi", Maks: 40),
            new("tumbuh_kembang_tengkurap", "Tumbuh Kembang Tengkurap", Maks: 15),
            new("tumbuh_kembang_duduk", "Tumbuh Kembang Duduk", Maks: 15),
            new("tumbuh_kembang_berdiri", "Tumbuh Kembang Berdiri", Maks: 15),
            new("tumbuh_kembang_gigi_pertama", "Tumbuh Kembang Gigi Pertama", Maks: 15),
            new("tumbuh_kembang_berjalan", "Tumbuh Kembang Berjalan", Maks: 15),
            new("tumbuh_kembang_bicara", "Tumbuh Kembang Bicara", Maks: 15),
            new("tumbuh_kembang_membaca", "Tumbuh Kembang Membaca", Maks: 15),
            new("tumbuh_kembang_menulis", "Tumbuh Kembang Menulis", Maks: 15),
            new("tumbuh_kembang_gangguan_emosi", "Tumbuh Kembang Gangguan Emosi", Maks: 30),
            new("persalinan_anakke", "Persalinan Anakke", Maks: 2),
            new("persalinan_darisaudara", "Persalinan Darisaudara", Maks: 2),
            new("persalinan_kelahiran", "Persalinan Kelahiran", Pilihan: ["Spontan", "Sectio Caesaria", "Lain-Lain"]),
            new("persalinan_kelahiran_keterangan", "Persalinan Kelahiran Keterangan", Maks: 30),
            new("persalinan_umur_kelahiran", "Persalinan Umur Kelahiran", Pilihan: ["Cukup Bulan", "Kurang Bulan"]),
            new("persalinan_kelainan_bawaan", "Persalinan Kelainan Bawaan", Pilihan: ["Tidak Ada", "Ada"]),
            new("persalinan_kelainan_bawaan_keterangan", "Persalinan Kelainan Bawaan Keterangan", Maks: 30),
            new("persalinan_bb_lahir", "Persalinan Bb Lahir", Maks: 5),
            new("persalinan_pb_lahir", "Persalinan Pb Lahir", Maks: 5),
            new("persalinan_lainnya", "Persalinan Lainnya", Maks: 100),
            new("fisik_kesadaran", "Fisik Kesadaran", Pilihan: ["Compos Mentis", "Apatis", "Somnolen", "Sopor", "Soporcoma", "Coma"]),
            new("fisik_gcs", "Fisik Gcs", Maks: 6),
            new("fisik_td", "Fisik Td", Maks: 8),
            new("fisik_rr", "Fisik Rr", Maks: 5),
            new("fisik_suhu", "Fisik Suhu", Maks: 5),
            new("fisik_nadi", "Fisik Nadi", Maks: 5),
            new("fisik_bb", "Fisik Bb", Maks: 5),
            new("fisik_tb", "Fisik Tb", Maks: 5),
            new("fisik_lp", "Fisik Lp", Maks: 5),
            new("fisik_lk", "Fisik Lk", Maks: 5),
            new("fisik_ld", "Fisik Ld", Maks: 5),
            new("saraf_pusat_kepala", "Saraf Pusat Kepala", Pilihan: ["TAK", "Hydrocephalus", "Hematoma", "Lain-lain"]),
            new("saraf_pusat_kepala_keterangan", "Saraf Pusat Kepala Keterangan", Maks: 30),
            new("saraf_pusat_wajah", "Saraf Pusat Wajah", Pilihan: ["TAK", "Asimetris", "Kelainan Kongenital"]),
            new("saraf_pusat_wajah_keterangan", "Saraf Pusat Wajah Keterangan", Maks: 30),
            new("saraf_pusat_leher", "Saraf Pusat Leher", Pilihan: ["TAK", "Kaku Kuduk", "Pembesaran Thyroid", "Pembesaran KGB"]),
            new("saraf_pusat_kejang", "Saraf Pusat Kejang", Pilihan: ["TAK", "Kuat", "Ada"]),
            new("saraf_pusat_kejang_keterangan", "Saraf Pusat Kejang Keterangan", Maks: 30),
            new("saraf_pusat_sensorik", "Saraf Pusat Sensorik", Pilihan: ["TAK", "Sakit Nyeri", "Rasa Kebas"], Bagian: "III. Pemeriksaan Sistem Organ"),
            new("kardiovaskuler_pulsasi", "Kardiovaskuler Pulsasi", Pilihan: ["Kuat", "Lemah", "Lain-lain"]),
            new("kardiovaskuler_sirkulasi", "Kardiovaskuler Sirkulasi", Pilihan: ["Akral Hangat", "Akral Dingin", "Edema"]),
            new("kardiovaskuler_sirkulasi_keterangan", "Kardiovaskuler Sirkulasi Keterangan", Maks: 30),
            new("kardiovaskuler_denyut_nadi", "Kardiovaskuler Denyut Nadi", Pilihan: ["Teratur", "Tidak Teratur"]),
            new("respirasi_retraksi", "Respirasi Retraksi", Pilihan: ["Tidak Ada", "Ringan", "Berat"]),
            new("respirasi_pola_nafas", "Respirasi Pola Nafas", Pilihan: ["Normal", "Bradipnea", "Tachipnea"]),
            new("respirasi_suara_nafas", "Respirasi Suara Nafas", Pilihan: ["Vesikuler", "Wheezing", "Rhonki"]),
            new("respirasi_batuk", "Respirasi Batuk", Pilihan: ["Tidak", "Ya : Produktif", "Ya : Non Produktif"]),
            new("respirasi_volume", "Respirasi Volume", Pilihan: ["Normal", "Hiperventilasi", "Hipoventilasi"]),
            new("respirasi_jenis_pernapasan", "Respirasi Jenis Pernapasan", Pilihan: ["Pernafasan Dada", "Alat Bantu Pernafasaan"]),
            new("respirasi_jenis_pernapasan_keterangan", "Respirasi Jenis Pernapasan Keterangan", Maks: 30),
            new("respirasi_irama", "Respirasi Irama", Pilihan: ["Teratur", "Tidak Teratur"]),
            new("gastro_mulut", "Gastro Mulut", Pilihan: ["TAK", "Stomatitis", "Mukosa Kering", "Bibir Pucat", "Lain-lain"]),
            new("gastro_mulut_keterangan", "Gastro Mulut Keterangan", Maks: 30),
            new("gastro_tenggorakan", "Gastro Tenggorakan", Pilihan: ["TAK", "Gangguan Menelan", "Sakit Menelan", "Lain-lain"]),
            new("gastro_tenggorakan_keterangan", "Gastro Tenggorakan Keterangan", Maks: 30),
            new("gastro_lidah", "Gastro Lidah", Pilihan: ["TAK", "Kotor", "Gerak Asimetris", "Lain-lain"]),
            new("gastro_lidah_keterangan", "Gastro Lidah Keterangan", Maks: 30),
            new("gastro_abdomen", "Gastro Abdomen", Pilihan: ["Supel", "Asictes", "Tegang", "Nyeri Tekan/Lepas", "Lain-lain"]),
            new("gastro_abdomen_keterangan", "Gastro Abdomen Keterangan", Maks: 30),
            new("gastro_gigi", "Gastro Gigi", Pilihan: ["TAK", "Karies", "Goyang", "Lain-lain"]),
            new("gastro_gigi_keterangan", "Gastro Gigi Keterangan", Maks: 30),
            new("gastro_usus", "Gastro Usus", Pilihan: ["TAK", "Tidak Ada Bising Usus", "Hiperistaltik"]),
            new("gastro_anus", "Gastro Anus", Pilihan: ["TAK", "Atresia Ani"]),
            new("neurologi_sensorik", "Neurologi Sensorik", Pilihan: ["TAK", "Sakit Nyeri", "Rasa Kebas", "Lain-lain"]),
            new("neurologi_pengilihatan", "Neurologi Pengilihatan", Pilihan: ["TAK", "Ada Kelainan"]),
            new("neurologi_pengilihatan_keterangan", "Neurologi Pengilihatan Keterangan", Maks: 30),
            new("neurologi_alat_bantu_penglihatan", "Neurologi Alat Bantu Penglihatan", Pilihan: ["Tidak", "Kacamata", "Lensa Kontak"]),
            new("neurologi_motorik", "Neurologi Motorik", Pilihan: ["TAK", "Hemiparese", "Tetraparese", "Tremor", "Lain-lain"]),
            new("neurologi_pendengaran", "Neurologi Pendengaran", Pilihan: ["TAK", "Berdengung", "Nyeri", "Tuli", "Keluar Cairan", "Lain-lain"]),
            new("neurologi_bicara", "Neurologi Bicara", Pilihan: ["Jelas", "Tidak Jelas"]),
            new("neurologi_bicara_keterangan", "Neurologi Bicara Keterangan", Maks: 30),
            new("neurologi_otot", "Neurologi Otot", Pilihan: ["Kuat", "Lemah"]),
            new("inte_kulit", "Inte Kulit", Pilihan: ["Normal", "Rash/Kemerahan", "Luka", "Memar", "Ptekie", "Bula"]),
            new("inte_warna_kulit", "Inte Warna Kulit", Pilihan: ["Normal", "Pucat", "Sianosis", "Lain-lain"]),
            new("inte_tugor", "Inte Tugor", Pilihan: ["Baik", "Sedang", "Buruk"]),
            new("inte_decubi", "Inte Decubi", Pilihan: ["Tidak Ada", "Usia > 65 tahun", "Obesitas", "Imobilisasi", "Paraplegi/Vegetative State", "Dirawat Di HCU", "Penyakit Kronis (DM, CHF, CKD)", "Inkontinentia Uri/Alvi"]),
            new("musku_odema", "Musku Odema", Pilihan: ["Tidak Ada", "Ada"]),
            new("musku_odema_keterangan", "Musku Odema Keterangan", Maks: 30),
            new("musku_pegerakansendi", "Musku Pegerakansendi", Pilihan: ["Bebas", "Terbatas"]),
            new("musku_otot", "Musku Otot", Pilihan: ["Baik", "Lemah", "Tremor"]),
            new("musku_fraktur", "Musku Fraktur", Pilihan: ["Tidak Ada", "Ada"]),
            new("musku_fraktur_keterangan", "Musku Fraktur Keterangan", Maks: 30),
            new("musku_nyerisendi", "Musku Nyerisendi", Pilihan: ["Tidak Ada", "Ada"]),
            new("musku_nyerisendi_keterangan", "Musku Nyerisendi Keterangan", Maks: 30),
            new("eliminasi_bab_frekuensi", "Eliminasi Bab Frekuensi", Maks: 3),
            new("eliminasi_bab_frekuensi_per", "Eliminasi Bab Frekuensi Per", Maks: 10),
            new("eliminasi_bab_konsistesi", "Eliminasi Bab Konsistesi", Maks: 20),
            new("eliminasi_bab_warna", "Eliminasi Bab Warna", Maks: 20),
            new("eliminasi_bak_frekuensi", "Eliminasi Bak Frekuensi", Maks: 3),
            new("eliminasi_bak_frekuensi_per", "Eliminasi Bak Frekuensi Per", Maks: 10),
            new("eliminasi_bak_warna", "Eliminasi Bak Warna", Maks: 20),
            new("eliminasi_bak_lainlain", "Eliminasi Bak Lainlain", Maks: 20),
            new("psiko_kondisi", "Psiko Kondisi", Pilihan: ["Tidak Ada Masalah", "Marah", "Takut", "Depresi", "Cepat Lelah", "Cemas", "Gelisah", "Sulit Tidur", "Lain-lain"]),
            new("psiko_perilaku", "Psiko Perilaku", Pilihan: ["Tidak Ada Masalah", "Perilaku Kekerasan", "Gangguan Efek", "Gangguan Memori", "Halusinasi", "Kecenderungan Percobaan Bunuh Diri", "Lain-lain"]),
            new("psiko_perilaku_keterangan", "Psiko Perilaku Keterangan", Maks: 30),
            new("psiko_gangguan_jiwa", "Psiko Gangguan Jiwa", Pilihan: ["Tidak", "Ya"]),
            new("psiko_hubungan_pasien", "Psiko Hubungan Pasien", Pilihan: ["Harmonis", "Kurang Harmonis", "Tidak Harmonis", "Konflik Besar"]),
            new("psiko_tinggal_dengan", "Psiko Tinggal Dengan", Pilihan: ["Sendiri", "Orang Tua", "Panti Asuhan", "Keluarga", "Lain-lain"]),
            new("psiko_tinggal_dengan_keterangan", "Psiko Tinggal Dengan Keterangan", Maks: 30),
            new("psiko_pekerjaan_pj", "Psiko Pekerjaan Pj", Maks: 30),
            new("psiko_nilai_kepercayaan", "Psiko Nilai Kepercayaan", Pilihan: ["Tidak Ada", "Ada"]),
            new("psiko_nilai_kepercayaan_keterangan", "Psiko Nilai Kepercayaan Keterangan", Maks: 30),
            new("psiko_pendidikan_pj", "Psiko Pendidikan Pj", Pilihan: ["-", "TS", "TK", "SD", "SMP", "SMA", "SLTA/SEDERAJAT", "D1", "D2", "D3", "D4", "S1", "S2", "S3"]),
            new("psiko_edukasi", "Psiko Edukasi", Pilihan: ["Pasien", "Keluarga", "Lainnya"]),
            new("psiko_edukasi_keterangan", "Psiko Edukasi Keterangan", Maks: 30),
            new("edukasi_bahasa", "Edukasi Bahasa", Maks: 30),
            new("edukasi_baca_tulis", "Edukasi Baca Tulis", Pilihan: ["Baik", "Kurang", "Tidak Bisa"]),
            new("edukasi_penerjemah", "Edukasi Penerjemah", Pilihan: ["Tidak", "Ya"]),
            new("edukasi_penerjemah_keterangan", "Edukasi Penerjemah Keterangan", Maks: 30),
            new("edukasi_terdapat_hambatan", "Edukasi Terdapat Hambatan", Pilihan: ["Tidak", "Ya"]),
            new("edukasi_hambatan_belajar", "Edukasi Hambatan Belajar", Pilihan: ["-", "Gangguan Pendengaran", "Gangguan Penglihatan", "Gangguan Kognitif", "Gangguan Fisik", "Gangguan Emosi", "Keterbatasan Bahasa", "Keterbatasan Budaya", "Keterbatasan Spiritual", "Agama", "Lainnya"]),
            new("edukasi_hambatan_belajar_keterangan", "Edukasi Hambatan Belajar Keterangan", Maks: 30),
            new("edukasi_hambatan_bicara", "Edukasi Hambatan Bicara", Pilihan: ["Normal", "Gangguan Bicara"]),
            new("edukasi_bahasa_isyarat", "Edukasi Bahasa Isyarat", Pilihan: ["Tidak", "Ya"]),
            new("edukasi_cara_belajar", "Edukasi Cara Belajar", Pilihan: ["Audio", "Lisan", "Visual", "Demonstrasi", "Tulisan"]),
            new("edukasi_menerima_informasi", "Edukasi Menerima Informasi", Pilihan: ["Ya", "Tidak"]),
            new("edukasi_menerima_informasi_keterangan", "Edukasi Menerima Informasi Keterangan", Maks: 30),
            new("edukasi_nutrisi", "Edukasi Nutrisi", Pilihan: ["Ya", "Tidak"]),
            new("edukasi_penyakit", "Edukasi Penyakit", Pilihan: ["Ya", "Tidak"]),
            new("edukasi_pengobatan", "Edukasi Pengobatan", Pilihan: ["Ya", "Tidak"]),
            new("edukasi_perawatan", "Edukasi Perawatan", Pilihan: ["Ya", "Tidak"]),
            new("skrining_gizi1", "1. Penurunan Berat Badan Tanpa Diinginkan (6 Bulan)", Pilihan: ["Tidak", "Ya"], Bagian: "XI. Skrining Gizi"),
            new("nilai_gizi1", "Nilai Gizi 1", Maks: 1, Otomatis: true),
            new("skrining_gizi2", "2. Asupan Makan Berkurang Karena Nafsu Makan Menurun", Pilihan: ["Tidak", "Ya"]),
            new("nilai_gizi2", "Nilai Gizi 2", Maks: 1, Otomatis: true),
            new("skrining_gizi3", "Gizi3", Pilihan: ["Tidak", "Ya"]),
            new("nilai_gizi3", "Nilai Gizi3", Maks: 1, Otomatis: true),
            new("skrining_gizi4", "Gizi4", Pilihan: ["Tidak", "Ya"]),
            new("nilai_gizi4", "Nilai Gizi4", Maks: 1, Otomatis: true),
            new("total_nilai", "Total Nilai Gizi", Maks: 2, Otomatis: true),
            new("keterangan_skrining_gizi", "Keterangan Skrining Gizi", Maks: 50),
            new("penilaian_humptydumpty_skala1", "1. Umur", Pilihan: ["0 - 3 Tahun", "3 - 7 Tahun", "7 - 13 Tahun", "> 13 Tahun"], Bagian: "X. Risiko Jatuh (Humpty Dumpty)"),
            new("penilaian_humptydumpty_nilai1", "Nilai Humpty Dumpty 1", Otomatis: true),
            new("penilaian_humptydumpty_skala2", "2. Jenis Kelamin", Pilihan: ["Laki-laki", "Perempuan"]),
            new("penilaian_humptydumpty_nilai2", "Nilai Humpty Dumpty 2", Otomatis: true),
            new("penilaian_humptydumpty_skala3", "3. Diagnosis", Pilihan: ["Kelainan Neurologi", "Perubahan Dalam Oksigen(Masalah Saluran Nafas, Dehidrasi, Anemia, Anoreksia / Sakit Kepala, Dll)", "Kelainan Psikis / Perilaku", "Diagnosa Lain"]),
            new("penilaian_humptydumpty_nilai3", "Nilai Humpty Dumpty 3", Otomatis: true),
            new("penilaian_humptydumpty_skala4", "4. Gangguan Kognitif", Pilihan: ["Tidak Sadar Terhadap Keterbatasan", "Lupa Keterbatasan", "Mengetahui Kemampuan Diri"]),
            new("penilaian_humptydumpty_nilai4", "Nilai Humpty Dumpty 4", Otomatis: true),
            new("penilaian_humptydumpty_skala5", "5. Faktor Lingkungan", Pilihan: ["Riwayat Jatuh Dari Tempat Tidur Saat Bayi/Anak", "Pasien Menggunakan Alat Bantu/Box/Mebel", "Pasien Berada Di Tempat Tidur", "Di Luar Ruang Rawat"]),
            new("penilaian_humptydumpty_nilai5", "Nilai Humpty Dumpty 5", Otomatis: true),
            new("penilaian_humptydumpty_skala6", "6. Pembedahan/Sedasi/Anestesi", Pilihan: ["Dalam 24 Jam", "Dalam 48 Jam", "> 48 Jam"]),
            new("penilaian_humptydumpty_nilai6", "Nilai Humpty Dumpty 6", Otomatis: true),
            new("penilaian_humptydumpty_skala7", "7. Penggunaan Medikamentosa", Pilihan: ["Bermacam-macam Obat Yang Digunakan : Obat Sedative (Kecuali Pasien ICU Yang Menggunakan sedasi dan paralisis), Hipnotik, Barbiturat, Fenoti-Azin, Antidepresan, Laksans/Diuretika,Narkotik", "Salah Satu Dari Pengobatan Di Atas", "Pengobatan Lain"]),
            new("penilaian_humptydumpty_nilai7", "Nilai Humpty Dumpty 7", Otomatis: true),
            new("penilaian_humptydumpty_totalnilai", "Total Nilai Humpty Dumpty", Otomatis: true),
            new("hasil_skrining_penilaian_humptydumpty", "Hasil Skrining Humpty Dumpty", Maks: 50, Otomatis: true),
            new("nyeri_wajah", "Nyeri Wajah", Pilihan: ["Tersenyum/tidak ada ekspresi khusus", "Terkadang meringis/menarik diri", "Sering menggetarkan dagu dan mengatupkan rahang"], Bagian: "IX. Penilaian Nyeri (FLACC)"),
            new("nyeri_nilai_wajah", "Nyeri Nilai Wajah", Maks: 1, Otomatis: true),
            new("nyeri_kaki", "Nyeri Kaki", Pilihan: ["Gerakan normal/relaksasi", "Tidak tenang/tegang", "Kaki dibuat menendang/menarik"]),
            new("nyeri_nilai_kaki", "Nyeri Nilai Kaki", Maks: 1, Otomatis: true),
            new("nyeri_aktifitas", "Nyeri Aktifitas", Pilihan: ["Tidur posisi normal, mudah bergerak", "Gerakan menggeliat/berguling, kaku", "Melengkungkan punggung/kaku menghentak"]),
            new("nyeri_nilai_aktifitas", "Nyeri Nilai Aktifitas", Maks: 1, Otomatis: true),
            new("nyeri_menangis", "Nyeri Menangis", Pilihan: ["Tidak menangis (mudah bergerak)", "Mengerang/merengek", "Menangis terus menerus, terisak, menjerit"]),
            new("nyeri_nilai_menangis", "Nyeri Nilai Menangis", Maks: 1, Otomatis: true),
            new("nyeri_bersuara", "Nyeri Bersuara", Pilihan: ["Bersuara normal/tenang", "Tenang bila dipeluk, digendong/diajak bicara", "Sulit untuk menenangkan"]),
            new("nyeri_nilai_bersuara", "Nyeri Nilai Bersuara", Maks: 1, Otomatis: true),
            new("nyeri_nilai_total", "Total Nilai Nyeri", Maks: 2, Otomatis: true),
            new("nyeri_kondisi", "Nyeri Kondisi", Pilihan: ["Tidak Ada Nyeri", "Nyeri Akut", "Nyeri Kronis"], Bagian: "IX. Penilaian Nyeri (lanjutan)"),
            new("nyeri_lokasi", "Nyeri Lokasi", Maks: 50),
            new("nyeri_durasi", "Nyeri Durasi", Maks: 25),
            new("nyeri_frekuensi", "Nyeri Frekuensi", Maks: 25),
            new("nyeri_hilang", "Nyeri Hilang", Pilihan: ["Minum Obat", "Istirahat", "Mendengar Music", "Berubah Posisi/Tidur", "Lain-lain"]),
            new("nyeri_hilang_keterangan", "Nyeri Hilang Keterangan", Maks: 40),
            new("nyeri_diberitahukan_pada_dokter", "Nyeri Diberitahukan Pada Dokter", Pilihan: ["Tidak", "Ya"]),
            new("nyeri_diberitahukan_pada_dokter_keterangan", "Nyeri Diberitahukan Pada Dokter Keterangan", Maks: 15),
            new("informasi_perencanaan_pulang", "Informasi Perencanaan Pulang", Pilihan: ["Ya", "Tidak"]),
            new("lama_ratarata", "Lama Ratarata", Maks: 3),
            new("perencanaan_pulang", "Perencanaan Pulang", Tanggal: true),
            new("kondisi_klinis_pulang", "Kondisi Klinis Pulang", Maks: 100),
            new("perawatan_lanjutan_dirumah", "Perawatan Lanjutan Dirumah", Maks: 300),
            new("cara_transportasi_pulang", "Cara Transportasi Pulang", Pilihan: ["Mandiri", "Dibantu Sebagian", "Dibantu Keseluruhan", "Menggunakan Rostul", "Menggunakan Brankar", "Berjalan"]),
            new("transportasi_digunakan", "Transportasi Digunakan", Pilihan: ["Kendaraan Pribadi", "Mobil Ambulance", "Kendaraan Umum"]),
            new("rencana", "Rencana Keperawatan Lainnya", Maks: 200),
        ])
    {
        KolomPemilikKhusus = "nip1",
        SatuPerKunjungan = true,
        Rincian =
        [
            new("penilaian_awal_keperawatan_ranap_bayi_masalah", "kode_masalah", "Masalah Keperawatan",
                "SELECT kode_masalah AS kode,nama_masalah AS nama FROM master_masalah_keperawatan ORDER BY kode_masalah",
                "btnMasterMasalahKeperawatan"),
            new("penilaian_awal_keperawatan_ranap_bayi_rencana", "kode_rencana", "Rencana Keperawatan",
                "SELECT kode_rencana AS kode,rencana_keperawatan AS nama,kode_masalah AS induk FROM master_rencana_keperawatan ORDER BY kode_rencana",
                "btnMasterRencanaKeperawatan", "penilaian_awal_keperawatan_ranap_bayi_masalah"),
        ],
        Hitung = isi =>
        {
            var total = 0;
            for (var i = 0; i < Humpty.Length; i++)
            {
                var pilihan = FormKlinisKatalog.Cari("btnPenilaianAwalKeperawatanRanapBayiAnak")!.Isian
                    .First(x => x.Kolom == $"penilaian_humptydumpty_skala{i + 1}").Pilihan!;
                var indeks = Array.IndexOf(pilihan.ToArray(), Ambil(isi, $"penilaian_humptydumpty_skala{i + 1}"));
                var nilai = indeks >= 0 && indeks < Humpty[i].Length ? Humpty[i][indeks] : 0;
                isi[$"penilaian_humptydumpty_nilai{i + 1}"] = nilai.ToString();
                total += nilai;
            }
            isi["penilaian_humptydumpty_totalnilai"] = total.ToString();
            isi["hasil_skrining_penilaian_humptydumpty"] = total >= 12 ? "Risiko Tinggi >=12" : "Risiko Rendah 7 - 11";

            var gizi = 0;
            for (var i = 1; i <= 4; i++)
            {
                var nilai = Ambil(isi, $"skrining_gizi{i}") == "Ya" ? 1 : 0;
                isi[$"nilai_gizi{i}"] = nilai.ToString();
                gizi += nilai;
            }
            isi["total_nilai"] = gizi.ToString();

            var nyeri = 0;
            foreach (var bagian in new[] { "wajah", "kaki", "aktifitas", "menangis", "bersuara" })
            {
                var pilihan = FormKlinisKatalog.Cari("btnPenilaianAwalKeperawatanRanapBayiAnak")!.Isian
                    .First(x => x.Kolom == $"nyeri_{bagian}").Pilihan!;
                var nilai = Math.Max(0, Array.IndexOf(pilihan.ToArray(), Ambil(isi, $"nyeri_{bagian}")));
                isi[$"nyeri_nilai_{bagian}"] = nilai.ToString();
                nyeri += nilai;
            }
            isi["nyeri_nilai_total"] = nyeri.ToString();
        },
    };
}
