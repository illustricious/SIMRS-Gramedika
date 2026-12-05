namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Formulir rekam medis lain yang mengikuti pola satu tabel per kunjungan.</summary>
internal static class FormLainLain
{
    public static readonly FormKlinis PenilaianPasienKeracunan = new(
        "btnPenilaianPasienKeracunan", "Pengkajian Pasien Keracunan", "penilaian_pasien_keracunan",
        "penilaian_pasien_keracunan", PemilikForm.Dokter,
        [
            new("anamnesis", "Anamnesis", Pilihan: ["Autoanamnesis", "Alloanamnesis"]),
            new("hubungan", "Hubungan", 30, KosongSebagaiNull: false),
            new("tempat_kejadian", "Tempat Kejadian", Pilihan: ["Rumah", "Kantor", "Tempat Kerja", "Tempat Hiburan", "Lain-lain"]),
            new("keterangan_tempat_kejadian", "Keterangan Tempat Kejadian", 50, KosongSebagaiNull: false),
            new("keluhan", "Keluhan yang Dirasakan Saat Ini", 2000, Wajib: true, Bagian: "Riwayat Kesehatan"),
            new("riwayat_penyakit_sekarang", "Riwayat Penyakit Sekarang", 2000, Wajib: true),
            new("hamil", "Hamil", Pilihan: ["Ya", "Tidak"]),
            new("menyusui", "Menyusui", Pilihan: ["Ya", "Tidak"]),
            new("penyebab", "Perkiraan Penyebab Keracunan", Pilihan: ["NAPZA", "Obat", "Obat Tradisional", "Makanan/Minuman", "Suplemen Makanan/Vitamin", "Kosmetik", "Bahan Kimia", "Pestisida", "Gigitan Ular", "Binatang Selain Ular", "Tumbuhan Beracun", "Pencemar Lingkungan", "Gas", "Tidak Diketahui"]),
            new("nama_bahan", "Nama Bahan", 100, Wajib: true),
            new("jumlah_bahan", "Jumlah Bahan", 15, Wajib: true),
            new("tipe_pemaparan", "Tipe Pemaparan", Pilihan: ["Mulut", "Mata", "Gigitan", "Injeksi", "Inhalasi", "Sengatan", "Kulit", "Lain-lain"]),
            new("keterangan_tipe_pemaparan", "Keterangan Tipe Pemaparan", 50, KosongSebagaiNull: false),
            new("tipe_kejadian", "Tipe Kejadian", Pilihan: ["Tidak Disengaja", "Disengaja", "Tidak Diketahui"]),
            new("bau_bahan", "Bau Bahan", Pilihan: ["Tidak Ada", "Ada"]),
            new("keterangan_bau_bahan", "Keterangan Bau Bahan", 30, KosongSebagaiNull: false),
            new("pupil", "Pupil", Pilihan: ["Normal", "Isokor", "Unisokor", "Miosis", "Midriasis", "Lainnya"]),
            new("keterangan_pupil", "Keterangan Pupil", 30, KosongSebagaiNull: false),
            new("kesadaran", "Kesadaran", Pilihan: ["Compos Mentis", "Apatis", "Somnolen", "Sopor", "Koma"], Bagian: "Gambaran Klinis"),
            new("td", "Tensi (mmHg)", 8, KosongSebagaiNull: false),
            new("nadi", "Nadi (x/menit)", 5, KosongSebagaiNull: false),
            new("rr", "RR (x/menit)", 5, KosongSebagaiNull: false),
            new("suhu", "Suhu (°C)", 5, KosongSebagaiNull: false),
            new("spo", "SpO2 (%)", 5, KosongSebagaiNull: false),
            new("urine", "Urine (cc/jam)", 5, KosongSebagaiNull: false),
            new("pengobatan_sebelum_igd", "Pengobatan Sebelum ke IGD", 500, KosongSebagaiNull: false),
            new("diagnosis", "Diagnosa", 500, Wajib: true, Bagian: "Diagnosis dan Tatalaksana"),
            new("pemeriksaan_penunjang", "Pemeriksaan Penunjang", 500, KosongSebagaiNull: false),
            new("penatalaksanaan_diberikan", "Penatalaksanaan yang Diberikan", 500, KosongSebagaiNull: false),
            new("tindak_lanjut", "Tindak Lanjut", Pilihan: ["Rawat Jalan", "Rawat Inap", "Dirujuk", "Pulang APS", "Pulang Sembuh", "Meninggal"]),
        ])
    { SatuPerKunjungan = true, Batas48Jam = false, IkutKunciTanggal = false, CekWaktuRegistrasi = false, DaftarLengkap = true };

    public static readonly FormKlinis PenilaianTambahanGeriatri = new(
        "btnPenilaianTambahanGeriatri", "Pengkajian Tambahan Pasien Geriatri", "penilaian_tambahan_geriatri",
        "penilaian_tambahan_pasien_geriatri", PemilikForm.Pegawai,
        [
            new("asal_masuk", "Asal Masuk", Pilihan: ["IGD", "Kamar Bersalin", "Klinik"]),
            new("kondisi_masuk", "Kondisi Saat Masuk", Pilihan: ["Mandiri", "Kursi Roda", "Dipapah", "Tempat Tidur"]),
            new("keterangan_kondisi_masuk", "Keterangan Kondisi Masuk", 50, KosongSebagaiNull: false),
            new("anamnesis", "Anamnesis", Pilihan: ["Autoanamnesis", "Alloanamnesis"]),
            new("diagnosa_medis", "Diagnosa Medis", 100, Wajib: true),
            new("riwayat_immuno_telinga", "Infeksi Telinga Baru 8 Kali atau Lebih dalam Setahun", Pilihan: ["Ya", "Tidak"], Awal: "Tidak", Bagian: "Riwayat Immunokompromais"),
            new("riwayat_immuno_sinus", "Infeksi Berat Sinus 2 Kali atau Lebih dalam Setahun", Pilihan: ["Ya", "Tidak"], Awal: "Tidak"),
            new("riwayat_immuno_antibiotik", "Antibiotik Tanpa Dampak Selama 2 Bulan atau Lebih", Pilihan: ["Ya", "Tidak"], Awal: "Tidak"),
            new("riwayat_immuno_pneumonia", "Pneumonia 2 Kali atau Lebih dalam Setahun", Pilihan: ["Ya", "Tidak"], Awal: "Tidak"),
            new("riwayat_immuno_abses", "Abses Berulang pada Kulit atau Organ Lainnya", Pilihan: ["Ya", "Tidak"], Awal: "Tidak"),
            new("riwayat_immuno_sariawan", "Sariawan Menetap atau Luka pada Kulit", Pilihan: ["Ya", "Tidak"], Awal: "Tidak"),
            new("riwayat_immuno_memerlukan_antibiotik", "Memerlukan Antibiotik Intravena untuk Infeksi", Pilihan: ["Ya", "Tidak"], Awal: "Tidak"),
            new("riwayat_immuno_infeksi_dalam", "2 atau Lebih Infeksi Dalam (Misalnya Meningitis, Osteomielitis, Selulitis, Sepsis)", Pilihan: ["Ya", "Tidak"], Awal: "Tidak"),
            new("riwayat_immuno_immunodefisiensi_primer", "Riwayat Keluarga Immunodefisiensi Primer", Pilihan: ["Ya", "Tidak"], Awal: "Tidak"),
            new("riwayat_immuno_jenis_kangker", "Jenis Kanker (Misalnya Sarkoma Kaposi atau Limfoma Non-Hodgkin)", Pilihan: ["Ya", "Tidak"], Awal: "Tidak"),
            new("riwayat_immuno_infeksi_oportunistik", "Infeksi Oportunistik (Misalnya Pneumonia Pneumovystis Carinii atau Infeksi Jamur Berulang)", Pilihan: ["Ya", "Tidak"], Awal: "Tidak"),
            new("kualitas_hidup_perawatan_diri", "Perawatan Diri", Pilihan: ["Tidak Mempunyai Kesulitan Dalam Perawatan Diri Sendiri", "Mengalami Kesulitan Untuk Membasuh Badan, Mandi Atau Berpakaian", "Tidak Mampu Membasuh Badan, Mandi/Berpakaian Sendiri"], Bagian: "Kualitas Hidup"),
            new("kualitas_hidup_mobilitas", "Mobilitas", Pilihan: ["Tidak Mempunyai Masalah Untuk Berjalan", "Ada Masalah Untuk Berjalan", "Hanya Mampu Berbaring"]),
            new("kualitas_hidup_aktifitas_seharihari", "Aktivitas Sehari-hari", Pilihan: ["Tak Mempunyai Kesulitan Dalam Melaksanakan Kegiatan Sehari-hari", "Mempunyai Keterbatasan Dalam Melaksanakan Kegiatan Sehari-hari", "Tak Mampu Melaksanakan Kegiatan Sehari-hari"]),
            new("kualitas_hidup_rasa_nyeri", "Nyeri / Tidak Nyaman", Pilihan: ["Tidak Mempunyai Keluhan Rasa Nyeri Atau Rasa Tak Nyaman", "Suka Merasakan Agak Nyeri/Agak Kurang Nyaman", "Menderita Karena Keluhan Rasa Nyeri/Tidak Nyaman"]),
            new("skala_nyeri", "Skala Nyeri FPS-hv", Pilihan: ["0 - Tidak Nyeri", "2 - Dapat Ditoleransi(Aktifitas Tidak Tergangu)", "4 - Dapat Ditoleransi(Beberapa Aktifitas Sedikit Terganggu)", "5 - Tidak Dapat Ditoleransi(Masih Bisa Menggunakan Telp, Menonton TV/Membaca)", "6 - Tidak Dapat Ditoleransi(Tidak Bisa Menggunakan Telp, Menonton TV/Membaca)", "8 - Tidak Dapat Ditoleransi(Masih Bisa Berbicara Kerenya Nyeri)", "10 - Tidak Dapat Ditoleransi(Tidak Bisa Berbicara Kerenya Nyeri)"]),
            new("pola_aktifitas_tidur", "Istirahat / Tidur", Pilihan: ["TAK", "Insomnia", "Lainnya"], Bagian: "Pola Aktivitas dan Istirahat"),
            new("keterangan_pola_aktifitas_tidur", "Keterangan Tidur", 50, KosongSebagaiNull: false),
            new("pola_aktifitas_obat_tidur", "Penggunaan Obat Tidur", Pilihan: ["Tidak", "Ya"]),
            new("keterangan_pola_aktifitas_obat_tidur", "Keterangan Obat Tidur", 50, KosongSebagaiNull: false),
            new("pola_aktifitas_olahraga", "Olahraga", Pilihan: ["Tidak", "Ya"]),
            new("keterangan_pola_aktifitas_olahraga", "Keterangan Olahraga", 50, KosongSebagaiNull: false),
        ])
    { SatuPerKunjungan = true, Batas48Jam = false, IkutKunciTanggal = false, CekWaktuRegistrasi = false, DaftarLengkap = true };

    public static readonly FormKlinis PasienImunitasRendah = new(
        "btnPenilaianPasienImunitasRendah", "Pengkajian Pasien Imunitas Rendah", "penilaian_pasien_imunitas_rendah",
        "penilaian_pasien_imunitas_rendah", PemilikForm.Dokter,
        [
            new("anamnesis", "Anamnesis", Pilihan: ["Autoanamnesis", "Alloanamnesis"]),
            new("hubungan", "Hubungan", 30, KosongSebagaiNull: false),
            new("pasien_mengetahui_kondisi_penyakitnya", "Pasien Mengetahui Kondisi Penyakit", Pilihan: ["Ya", "Tidak"]),
            new("kebutuhan_ruang_perawatan", "Kebutuhan Ruang Perawatan", Pilihan: ["Isolasi", "Ruang Rawat Biasa", "ICU", "ICU Isolasi"]),
            new("riwayat_penyakit_keluhan", "Riwayat Penyakit / Keluhan Saat Ini", 1000, Wajib: true),
            new("riwayat_penyakit_keluarga", "Riwayat Penyakit Keluarga", 1000, Wajib: true),
            new("riwayat_alergi", "Riwayat Alergi", 100, KosongSebagaiNull: false),
            new("riwayat_vaksinasi", "Riwayat Vaksinasi", 100, KosongSebagaiNull: false),
            new("riwayat_pengobatan", "Riwayat Pengobatan", 1000, KosongSebagaiNull: false),
            new("diagnosa_utama", "Diagnosa Utama", 500, Wajib: true),
            new("diagnosa_tambahan", "Diagnosa Tambahan", 500, Wajib: true),
        ])
    { SatuPerKunjungan = true, Batas48Jam = false, IkutKunciTanggal = false, CekWaktuRegistrasi = false, DaftarLengkap = true };

    public static readonly FormKlinis PasienPenyakitMenular = new(
        "btnPenilaianPasienPenyakitMenular", "Pengkajian Pasien Penyakit Menular", "penilaian_pasien_penyakit_menular",
        "penilaian_pasien_penyakit_menular", PemilikForm.Dokter,
        [
            new("anamnesis", "Anamnesis", Pilihan: ["Autoanamnesis", "Alloanamnesis"]),
            new("hubungan", "Hubungan", 30, KosongSebagaiNull: false),
            new("pasien_mengetahui_kondisi_penyakitnya", "Pasien Mengetahui Kondisi Penyakit", Pilihan: ["Ya", "Tidak"]),
            new("penyakit_sama_serumah", "Penyakit Sama Serumah", Pilihan: ["Ya", "Tidak"]),
            new("riwayat_kontak", "Riwayat Kontak", Pilihan: ["Bekerja Di Daerah KLB", "Merawat Pasien Penyakit Infeksi", "Berkunjung Ke Daerah Endemik Dalam 2 Minggu Terakhir", "Bekerja Di Laboratorium", "Kontak Langsung", "Lain-lain"]),
            new("keterangan_riwayat_kontak", "Keterangan Riwayat Kontak", 70, KosongSebagaiNull: false),
            new("transmisi_penularan_penyakit", "Transmisi Penularan", Pilihan: ["Airborne", "Droplet", "Kontak Langsung", "Cairan Tubuh Lainnya", "Lain-lain"]),
            new("keterangan_transmisi_penularan_penyakit", "Keterangan Transmisi", 70, KosongSebagaiNull: false),
            new("kebutuhan_ruang_rawat", "Kebutuhan Ruang Rawat", Pilihan: ["Isolasi", "Ruang Biasa", "ICU", "ICU Isolasi"]),
            new("keluhan_yang_dirasakan_saat_ini", "Keluhan Saat Ini", 1000, Wajib: true),
            new("riwayat_penyakit_keluarga", "Riwayat Penyakit Keluarga", 1000, Wajib: true),
            new("riwayat_alergi", "Riwayat Alergi", 100, KosongSebagaiNull: false),
            new("riwayat_vaksinasi", "Riwayat Vaksinasi", 100, KosongSebagaiNull: false),
            new("riwayat_pengobatan", "Riwayat Pengobatan", 1000, KosongSebagaiNull: false),
            new("diagnosa_utama", "Diagnosa Utama", 500, Wajib: true),
            new("diagnosa_tambahan", "Diagnosa Tambahan", 500, Wajib: true),
        ])
    { SatuPerKunjungan = true, Batas48Jam = false, IkutKunciTanggal = false, CekWaktuRegistrasi = false, DaftarLengkap = true };

    public static readonly FormKlinis CatatanAdimeGizi = new(
        "btnCatatanADIMEGizi", "Catatan ADIME Gizi", "catatan_adime_gizi",
        "catatan_adime_gizi", PemilikForm.Petugas,
        [
            new("asesmen", "Asesmen", 1000, Wajib: true),
            new("diagnosis", "Diagnosis", 1000, KosongSebagaiNull: false),
            new("intervensi", "Intervensi", 1000, KosongSebagaiNull: false),
            new("monitoring", "Monitoring", 1000, Wajib: true),
            new("evaluasi", "Evaluasi", 1000, KosongSebagaiNull: false),
            new("instruksi", "Instruksi", 1000, KosongSebagaiNull: false),
        ])
    { DaftarLengkap = true };

    public static readonly FormKlinis PenilaianUlangNyeri = new(
        "btnPenilaianUlangNyeri", "Pengkajian Ulang Nyeri", "penilaian_ulang_nyeri",
        "penilaian_ulang_nyeri", PemilikForm.Petugas,
        [
            new("nyeri", "Jenis Nyeri", Pilihan: ["Tidak Ada Nyeri", "Nyeri Akut", "Nyeri Kronis"], Wajib: true, KosongSebagaiNull: false),
            new("provokes", "Faktor Pencetus", Pilihan: ["Proses Penyakit", "Benturan", "Lain-lain", "-"], Wajib: true, KosongSebagaiNull: false),
            new("ket_provokes", "Keterangan Pencetus", 40, Wajib: true, KosongSebagaiNull: false),
            new("quality", "Kualitas Nyeri", Pilihan: ["Seperti Tertusuk", "Berdenyut", "Teriris", "Tertindih", "Tertiban", "Lain-lain", "-"], Wajib: true, KosongSebagaiNull: false),
            new("ket_quality", "Keterangan Kualitas", 50, Wajib: true, KosongSebagaiNull: false),
            new("lokasi", "Lokasi Nyeri", 50, Wajib: true, KosongSebagaiNull: false),
            new("menyebar", "Nyeri Menyebar", Pilihan: ["Tidak", "Ya"], Wajib: true, KosongSebagaiNull: false),
            new("skala_nyeri", "Skala Nyeri", Pilihan: ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10"], Wajib: true, KosongSebagaiNull: false),
            new("durasi", "Waktu / Durasi", 25, Wajib: true, KosongSebagaiNull: false),
            new("nyeri_hilang", "Cara Mengurangi Nyeri", Pilihan: ["Istirahat", "Medengar Musik", "Minum Obat", "-"], Wajib: true, KosongSebagaiNull: false),
            new("ket_nyeri", "Keterangan", 40, Wajib: true, KosongSebagaiNull: false),
        ])
    {
        Batas48Jam = false,
        IkutKunciTanggal = false,
        CekWaktuRegistrasi = false,
        Kelompok = FormKlinisKatalog.Pengkajian,
        DaftarLengkap = true,
    };

    public static readonly FormKlinis EdukasiPasienKeluargaRalan = new(
        "btnEdukasiPasienKeluargaRJ", "Edukasi Pasien & Keluarga Rawat Jalan", "edukasi_pasien_keluarga_rj",
        "edukasi_pasien_keluarga_rj", PemilikForm.Petugas,
        [
            new("bicara", "Komunikasi Bicara", Pilihan: ["Normal", "Gangguan Bicara"]),
            new("keterangan_bicara", "Keterangan Bicara", 50),
            new("bahasa_sehari", "Bahasa Sehari-hari", 50),
            new("perlu_penerjemah", "Perlu Penerjemah", Pilihan: ["Ya", "Tidak"]),
            new("keterangan_penerjemah", "Keterangan Penerjemah", 50),
            new("bahasa_isyarat", "Bahasa Isyarat", Pilihan: ["Ya", "Tidak"]),
            new("cara_belajar", "Cara Belajar", Pilihan: ["Menulis", "Audio-Visual/Gambar", "Diskusi", "Simulasi"]),
            new("hambatan_belajar", "Hambatan Belajar", Pilihan: ["Tidak Ada", "Takut/Gelisah", "Tidak Tertarik", "Nyeri Tidak Nyaman", "Buta Huruf", "Gangguan Kognitif", "Lain-lain"]),
            new("keterangan_hambatan_belajar", "Keterangan Hambatan Belajar", 50),
            new("kemampuan_belajar", "Kemampuan Belajar", Pilihan: ["Mampu Menerima Informasi", "Tidak Mampu Menerima Informasi"]),
            new("keterangan_kemampuan_belajar", "Keterangan Kemampuan Belajar", 50),
            new("penyakitnya_merupakan", "Makna Penyakit Menurut Pasien", Pilihan: ["Ujian/Cobaan", "Kutukan", "Lain-lain"], Wajib: true, KosongSebagaiNull: false),
            new("keterangan_penyakitnya_merupakan", "Keterangan Makna Penyakit", 50, Wajib: true, KosongSebagaiNull: false),
            new("keputusan_memilih_layanan", "Pengambil Keputusan Memilih Layanan", Pilihan: ["Sendiri", "Keluarga", "Lain-lain"], Wajib: true, KosongSebagaiNull: false),
            new("keterangan_keputusan_memilih_layanan", "Keterangan Keputusan", 50, Wajib: true, KosongSebagaiNull: false),
            new("keyakinan_terhadap_terapi", "Keyakinan terhadap Terapi", Pilihan: ["Pasrah", "Yakin Sembuh Jika Kontrol Teratur", "Yakin Sembuh Jika Minum Obat Teratur", "Lain-lain"], Wajib: true, KosongSebagaiNull: false),
            new("keterangan_keyakinan_terhadap_terapi", "Keterangan Keyakinan", 50, Wajib: true, KosongSebagaiNull: false),
            new("aspek_keyakinan_dipertimbangkan", "Aspek Keyakinan Dipertimbangkan", Pilihan: ["Ada", "Tidak"], Wajib: true, KosongSebagaiNull: false),
            new("keterangan_aspek_keyakinan_dipertimbangkan", "Keterangan Aspek Keyakinan", 50, Wajib: true, KosongSebagaiNull: false),
            new("kesediaan_menerima_informasi", "Kesediaan Menerima Informasi", Pilihan: ["Ya", "Tidak"], Wajib: true, KosongSebagaiNull: false),
            new("topik_edukasi_penyakit", "Edukasi Penyakit", Pilihan: ["Ya", "Tidak"], Wajib: true, KosongSebagaiNull: false),
            new("topik_edukasi_rencana_tindakan", "Edukasi Rencana Tindakan", Pilihan: ["Ya", "Tidak"], Wajib: true, KosongSebagaiNull: false),
            new("topik_edukasi_pengobatan", "Edukasi Pengobatan", Pilihan: ["Ya", "Tidak"], Wajib: true, KosongSebagaiNull: false),
            new("topik_edukasi_hasil_layanan", "Edukasi Hasil Layanan", Pilihan: ["Ya", "Tidak"], Wajib: true, KosongSebagaiNull: false),
        ])
    {
        SatuPerKunjungan = true,
        Kelompok = FormKlinisKatalog.Pengkajian,
        DaftarLengkap = true,
        Usul = isi => string.IsNullOrWhiteSpace(isi.GetValueOrDefault(FormKlinis.KunciBahasa))
            ? new Dictionary<string, string>()
            : new Dictionary<string, string> { ["bahasa_sehari"] = isi[FormKlinis.KunciBahasa] },
    };

    public static readonly FormKlinis PengkajianPaskaOperasi = new(
        "btnCatatanPengkajianPaskaOperasi", "Catatan Pengkajian Paska Operasi", "catatan_pengkajian_paska_operasi",
        "catatan_pengkajian_paska_operasi", PemilikForm.Dokter,
        [new("rawat_paska_operasi", "Rawat Paska Operasi/Tindakan", 250, Wajib: true),
         new("cairan", "Cairan", 500), new("antibiotika", "Antibiotika", 500),
         new("analgetika", "Analgetika", 500), new("medikamentosa_lain", "Medikamentosa Lain", 500),
         new("diet", "Diet", 500), new("pemeriksaan_laborat", "Pemeriksaan Laboratorium", 500),
         new("tranfusi", "Transfusi", 250), new("lainlain", "Lain-lain", 500)]);
    public static readonly FormKlinis CatatanMpp = new(
        "btnSkriningMPPFormB", "Catatan Implementasi Manajer Pelayanan Pasien", "mpp_evaluasi_catatan",
        "mpp_skrining", PemilikForm.Pegawai,
        [new("masalah", "Masalah MPP", 500, Wajib: true),
         new("tinjut", "Tindak Lanjut MPP", 500, Wajib: true),
         new("evaluasi", "Evaluasi MPP", 500, Wajib: true)])
    {
        KolomTanggal = "tgl_implementasi", KolomPemilikKhusus = "nip",
        Batas48Jam = false, IkutKunciTanggal = false, CekWaktuRegistrasi = false,
    };
    public static readonly FormKlinis EvaluasiAwalMpp = new(
        "btnSkriningMPPFormA", "Evaluasi Awal Manajer Pelayanan Pasien", "mpp_evaluasi",
        "mpp_skrining", PemilikForm.Petugas,
        [new("kd_dokter", "Dokter DPJP", 20, Wajib: true, LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
         new("kd_konsulan", "Dokter Konsulan", 20, Wajib: true, LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
         new("diagnosis", "Diagnosis", 150, Wajib: true, Bagian: "Evaluasi Awal"),
         new("kelompok", "Kelompok Risiko", 150, Wajib: true),
         new("assesmen", "Asesmen", 250, Wajib: true),
         new("identifikasi", "Identifikasi", 250, Wajib: true),
         new("rencana", "Rencana", 2000, Wajib: true)])
    {
        Batas48Jam = false, IkutKunciTanggal = false, CekWaktuRegistrasi = false, DaftarLengkap = true,
    };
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

    public static readonly FormKlinis PenilaianPsikologi = new(
        "btnPenilaianPsikologi", "Pengkajian Psikologi", "penilaian_psikologi",
        "penilaian_psikologi", PemilikForm.Petugas,
        [
            new("anamnesis", "Anamnesis", Pilihan: ["Autoanamnesis", "Alloanamnesis"]),
            new("dikirim_dari", "Dikirim dari", Pilihan: ["Ruang Rawat", "Poliklinik", "Rehabilitasi", "After Care", "Dokter"]),
            new("tujuan_pemeriksaan", "Tujuan Pemeriksaan", Pilihan: ["Klinik", "Bimbingan", "Forensik"]),
            new("ket_anamnesis", "Keterangan Anamnesis", 2000),
            new("rupa", "Rupa", Pilihan: ["Tampan", "Buruk", "Menarik", "Memuakkan", "Biasa"], Bagian: "Observasi"),
            new("bentuk_tubuh", "Bentuk Tubuh",
                Pilihan: ["Sangat Tinggi", "Sangat Pendek", "Sangat Kurus", "Sangat Gemuk", "Tinggi", "Sedang", "Atletik", "Pendek", "Langsing", "Gemuk"]),
            new("tindakan", "Tindakan",
                Pilihan: ["Sopan", "Tidak Sopan", "Kurang Tahu Aturan", "Canggung", "Bebas", "Tegas", "Garang", "Percaya Diri", "Tertekan", "Ragu-Ragu", "Pasti", "Kaku", "Ceroboh", "Dingin", "Malu-Malu"]),
            new("pakaian", "Pakaian / Aksesoris",
                Pilihan: ["Rapi", "Serampangan", "Terpelihara", "Tidak Terpelihara", "Teratur", "Tidak Rapi", "Sederhana", "Biasa", "Bersih", "Kotor"]),
            new("ekspresi", "Ekspresi",
                Pilihan: ["Sangat Mudah", "Hati-Hati Dan Membatasi Diri", "Sukar Mencari Kata-Kata", "Mudah", "Terbuka"]),
            new("berbicara", "Berbicara", Pilihan: ["Tenang", "Acuh Tak Acuh", "Gugup", "Lancar", "Ribut Dengan Banyak Gerak dan Isyarat"]),
            new("penggunaan_kata", "Penggunaan Kata",
                Pilihan: ["Ramah", "Dibuat-Buat", "Dengan Tekanan Suara", "Terpengaruh Bahasa Daerah", "Disertai Dengan Istilah Bahasa Asing"]),
            new("ciri_menyolok", "Ciri yang Menyolok", 500, Wajib: true),
            new("hasil_psikotes", "Hasil Psikotes", 3000, Wajib: true, Bagian: "Hasil Pengkajian"),
            new("kepribadian", "Kepribadian dan Aspek-aspeknya", 500, Wajib: true),
            new("psikodinamika", "Psikodinamika", 5000, Wajib: true),
            new("kesimpulan_psikolog", "Kesimpulan Psikolog", 1000, Wajib: true),
        ]) { SatuPerKunjungan = true };

    public static readonly FormKlinis PenilaianPsikologiKlinis = new(
        "btnPenilaianPsikologiKlinis", "Pengkajian Psikologi Klinis", "penilaian_psikologi_klinis",
        "penilaian_psikologi_klinis", PemilikForm.Petugas,
        [
            new("anamnesis", "Anamnesis", Pilihan: ["Autoanamnesis", "Alloanamnesis"]),
            new("dikirim_dari", "Dikirim dari", Pilihan: ["Ruang Rawat", "Poliklinik", "Rehabilitasi", "After Care", "Dokter"]),
            new("tujuan_pemeriksaan", "Tujuan Pemeriksaan", Pilihan: ["Klinik", "Bimbingan", "Forensik"]),
            new("ket_anamnesis", "Keterangan Anamnesis", 200),
            new("keluhan_utama", "Keluhan Utama", 2000, Wajib: true, Bagian: "Keluhan dan Riwayat"),
            new("riwayat_penyakit", "Riwayat Penyakit", 1000, Wajib: true),
            new("riwayat_keluhan", "Riwayat Keluhan", 1000),
            new("permasalahan_saat_ini", "Permasalahan Saat Ini", Pilihan: ["Sangat Serius", "Serius", "Cukup Serius"]),
            new("permasalahan_alasan", "Alasan Permasalahan", 100),
            new("permasalahan_ekspektasi", "Ekspektasi", 100),
            new("riwayat_hidup_singkat", "Riwayat Hidup Singkat", 1000),
            new("kondisi_psikologis_penampilan", "Penampilan", 150, Bagian: "Kondisi Psikologis"),
            new("kondisi_psikologis_ekspresi_wajah", "Ekspresi Wajah", 150),
            new("kondisi_psikologis_suasana_hati", "Suasana Hati", 150),
            new("kondisi_psikologis_tingkah_laku", "Tingkah Laku", 150),
            new("kondisi_psikologis_fungsi_umum", "Fungsi Umum", 150),
            new("kondisi_psikologis_fungsi_intelektual", "Fungsi Intelektual", 150),
            new("kondisi_psikologis_pengalaman", "Pengalaman", 150),
            new("kondisi_psikologis_lainnya", "Lainnya", 150),
            new("kondisi_patologis_delusi", "Delusi", 150, Bagian: "Kondisi Patologis"),
            new("kondisi_patologis_proses_pikiran", "Proses Pikiran", 150),
            new("kondisi_patologis_halusinasi", "Halusinasi", 150),
            new("kondisi_patologis_afek", "Afek", 150),
            new("kondisi_patologis_insight", "Insight", 150),
            new("kondisi_patologis_kesadaran", "Kesadaran", 150),
            new("kondisi_patologis_orientasi", "Orientasi", 150),
            new("kondisi_patologis_atensi", "Atensi", 150),
            new("kondisi_patologis_kontrol_impuls", "Kontrol Impuls", 150),
            new("psikotes_tanggal_pelaksanaan", "Tanggal Pelaksanaan", Tanggal: true, Bagian: "Psikotes"),
            new("psikotes_nama_tes", "Nama Tes", 100),
            new("psikotes_hasil", "Hasil Tes", 200),
            new("dinamika_psikologis", "Dinamika Psikologis", 1000, Wajib: true, Bagian: "Hasil Pengkajian"),
            new("diagnosa_psikologis", "Diagnosa Psikologis", 1000, Wajib: true),
            new("manifestasi_fungsi_psikologis", "Manifestasi Fungsi Psikologis", 1000),
            new("rencana_intervensi", "Rencana Intervensi", 1000, Bagian: "Intervensi dan Evaluasi"),
            new("tahapan_intervensi1", "Tahap Intervensi 1", 100),
            new("target_terapi1", "Target Terapi 1", 100),
            new("tahapan_intervensi2", "Tahap Intervensi 2", 100),
            new("target_terapi2", "Target Terapi 2", 100),
            new("tahapan_intervensi3", "Tahap Intervensi 3", 100),
            new("target_terapi3", "Target Terapi 3", 100),
            new("tahapan_intervensi4", "Tahap Intervensi 4", 100),
            new("target_terapi4", "Target Terapi 4", 100),
            new("tahapan_intervensi5", "Tahap Intervensi 5", 100),
            new("target_terapi5", "Target Terapi 5", 100),
            new("tahapan_intervensi6", "Tahap Intervensi 6", 100),
            new("target_terapi6", "Target Terapi 6", 100),
            new("tahapan_intervensi7", "Tahap Intervensi 7", 100),
            new("target_terapi7", "Target Terapi 7", 100),
            new("evaluasi", "Evaluasi", 1000),
        ]) { SatuPerKunjungan = true };

    public static readonly FormKlinis PenilaianPreInduksi = new(
        "btnPenilaianPreInduksi", "Pengkajian Pre Induksi", "penilaian_pre_induksi",
        "penilaian_pre_induksi", PemilikForm.Dokter,
        [
            new("tensi", "Tekanan Darah (mmHg)", 8, Bagian: "Tanda Vital"),
            new("nadi", "Nadi (x/menit)", 5),
            new("rr", "RR (x/menit)", 5),
            new("suhu", "Suhu (°C)", 5),
            new("ekg", "EKG", 50),
            new("lain_lain", "Lain-lain", 50),
            new("asesmen", "Asesmen", Pilihan: ["Sesuai Asesmen Pre Sedasi/Anestesi", "Tidak Sesuai Asesmen Pre Sedasi/Anestesi"], Bagian: "Asesmen dan Persiapan"),
            new("perencanaan", "Perencanaan", 300, Wajib: true),
            new("infus_perifier", "Infus Perifer, Tempat dan Ukuran", 300, Wajib: true),
            new("cvc", "CVC", 70),
            new("posisi", "Posisi", Pilihan: ["Supine", "Lithotomi", "Lateral", "Prone", "Perlindungan Mata", "Kanan", "Kiri", "Lain-lain"]),
            new("premedikasi", "Premedikasi", Pilihan: ["Oral", "IM", "IV"]),
            new("premedikasi_keterangan", "Keterangan Premedikasi", 50),
            new("induksi", "Induksi", Pilihan: ["Intravena", "Inhalasi"]),
            new("induksi_keterangan", "Keterangan Induksi", 70),
            new("face_mask_no", "No. Face Mask", 20, Bagian: "Tatalaksana Jalan Napas"),
            new("nasopharing_no", "No. Nasopharing", 20),
            new("ett_no", "No. ETT", 20),
            new("ett_jenis", "Jenis ETT", 20),
            new("ett_viksasi", "Fiksasi ETT", 25),
            new("lma_no", "No. LMA", 20),
            new("lma_jenis", "Jenis LMA", 20),
            new("tracheostomi", "Trakeostomi", 60),
            new("bronchoscopi_fiberoptik", "Bronkoskopi Fiberoptik", 60),
            new("glidescopi", "Glideskopi", 60),
            new("lain_lain_tatalaksana", "Tatalaksana Lain-lain", 100),
            new("intubasi_sesudah_tidur", "Intubasi Sesudah Tidur", Pilihan: ["Ya", "Tidak"], Bagian: "Intubasi dan Ventilasi", Awal: "Tidak"),
            new("intubasi_oral", "Intubasi Oral", Pilihan: ["Ya", "Tidak"], Awal: "Tidak"),
            new("intubasi_tracheostomi", "Intubasi Trakeostomi", Pilihan: ["Ya", "Tidak"], Awal: "Tidak"),
            new("intubasi_keterangan", "Keterangan Intubasi", 200),
            new("sulit_ventilasi", "Sulit Ventilasi", 100),
            new("sulit_intubasi", "Sulit Intubasi", 100),
            new("ventilasi", "Ventilasi", 100),
            new("teknik_regional_jenis", "Jenis Teknik Regional", 100, Bagian: "Teknik Regional"),
            new("teknik_regional_lokasi", "Lokasi", 40),
            new("teknik_regional_jenis_jarum", "Jenis Jarum", 30),
            new("teknik_regional_kateter", "Kateter", Pilihan: ["Ya", "Tidak"], Awal: "Tidak"),
            new("teknik_regional_kateter_viksasi", "Fiksasi Kateter", 40),
            new("teknik_regional_obat_obatan", "Obat-obatan", 400, Wajib: true),
            new("teknik_regional_komplikasi", "Komplikasi", 200),
            new("teknik_regional_hasil", "Hasil", 100, Wajib: true),
        ])
    {
        Batas48Jam = false,
        IkutKunciTanggal = false,
        CekWaktuRegistrasi = false,
    };

    public static readonly FormKlinis PenilaianPreOperasi = new(
        "btnPenilaianPreOperasi", "Pengkajian Pre Operasi", "penilaian_pre_operasi",
        "penilaian_pre_operasi", PemilikForm.Dokter,
        [
            new("ringkasan_klinik", "Ringkasan Klinik", 500, Wajib: true),
            new("pemeriksaan_fisik", "Pemeriksaan Fisik", 500),
            new("pemeriksaan_diagnostik", "Pemeriksaan Diagnostik", 500),
            new("diagnosa_pre_operasi", "Diagnosa Pre Operasi", 500, Wajib: true),
            new("rencana_tindakan_bedah", "Rencana Tindakan Bedah", 500),
            new("hal_hal_yang_perludi_persiapkan", "Hal yang Perlu Dipersiapkan", 500),
            new("terapi_pre_operasi", "Terapi Pre Operasi", 500),
        ]);

    public static readonly FormKlinis ChecklistPreOperasi = new(
        "btnChecklistPreOperasi", "Check List Pre Operasi", "checklist_pre_operasi",
        "checklist_pre_operasi", PemilikForm.Petugas,
        [
            new("sncn", "SN/CN", 25, Wajib: true),
            new("tindakan", "Tindakan", 50, Wajib: true),
            new("kd_dokter_bedah", "Dokter Bedah", 20, Wajib: true, LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("kd_dokter_anestesi", "Dokter Anestesi", 20, Wajib: true, LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("identitas", "Identitas", Pilihan: ["Ya", "Tidak"], Bagian: "Persiapan"),
            new("surat_ijin_bedah", "Surat Izin Bedah", Pilihan: ["Ada", "Tidak Ada"]),
            new("surat_ijin_anestesi", "Surat Izin Anestesi", Pilihan: ["Ada", "Tidak Ada"]),
            new("surat_ijin_transfusi", "Surat Izin Transfusi", Pilihan: ["Ada", "Tidak Ada", "Tidak Diperlukan"]),
            new("penandaan_area_operasi", "Penandaan Area Operasi", Pilihan: ["Ada", "Tidak Ada", "Tidak Diperlukan"]),
            new("keadaan_umum", "Keadaan Umum", Pilihan: ["Baik", "Sedang", "Lemah"]),
            new("pemeriksaan_penunjang_rontgen", "Rontgen", Pilihan: ["Ada", "Tidak Ada", "Tidak Diperlukan"], Bagian: "Pemeriksaan Penunjang"),
            new("keterangan_pemeriksaan_penunjang_rontgen", "Keterangan Rontgen", 20),
            new("pemeriksaan_penunjang_ekg", "EKG", Pilihan: ["Ada", "Tidak Ada", "Tidak Diperlukan"]),
            new("keterangan_pemeriksaan_penunjang_ekg", "Keterangan EKG", 20),
            new("pemeriksaan_penunjang_usg", "USG", Pilihan: ["Ada", "Tidak Ada", "Tidak Diperlukan"]),
            new("keterangan_pemeriksaan_penunjang_usg", "Keterangan USG", 20),
            new("pemeriksaan_penunjang_ctscan", "CT Scan", Pilihan: ["Ada", "Tidak Ada", "Tidak Diperlukan"]),
            new("keterangan_pemeriksaan_penunjang_ctscan", "Keterangan CT Scan", 20),
            new("pemeriksaan_penunjang_mri", "MRI", Pilihan: ["Ada", "Tidak Ada", "Tidak Diperlukan"]),
            new("keterangan_pemeriksaan_penunjang_mri", "Keterangan MRI", 20),
            new("persiapan_darah", "Persiapan Darah", Pilihan: ["Ada", "Tidak Ada", "Tidak Diperlukan"]),
            new("keterangan_persiapan_darah", "Keterangan Persiapan Darah", 20),
            new("perlengkapan_khusus", "Perlengkapan Khusus", Pilihan: ["Ada", "Tidak Ada", "Tidak Diperlukan"]),
            new("nip_perawat_ok", "Perawat OK", 20, Wajib: true, LookupSql: "SELECT nip AS kode,nama FROM petugas ORDER BY nama", Bagian: "Petugas"),
        ])
    { KolomPemilikKhusus = "nip_petugas_ruangan", KolomPemilikKedua = "nip_perawat_ok" };

    public static readonly FormKlinis LaporanTindakan = new(
        "btnLaporanTindakan", "Laporan Tindakan Medis", "laporan_tindakan",
        "laporan_tindakan", PemilikForm.Dokter,
        [
            new("nip", "Petugas Pendamping", 20, Wajib: true,
                LookupSql: "SELECT nip AS kode,nama FROM petugas ORDER BY nama"),
            new("diagnosa_pra_tindakan", "Diagnosis Pra Tindakan", 50),
            new("diagnosa_pasca_tindakan", "Diagnosis Pasca Tindakan", 50),
            new("tindakan_medik", "Tindakan Medis", 300, Wajib: true),
            new("uraian", "Uraian Tindakan", 3000),
            new("hasil", "Hasil Tindakan", 1000),
            new("kesimpulan", "Kesimpulan", 500),
        ]) { DaftarLengkap = true };

    public static readonly FormKlinis LayananKfr = new(
        "btnLayananKedokteranFisikRehabilitasi", "Layanan Kedokteran Fisik & Rehabilitasi",
        "layanan_kedokteran_fisik_rehabilitasi", "layanan_kedokteran_fisik_rehabilitasi", PemilikForm.Dokter,
        [
            new("pendamping", "Pendamping", Pilihan: ["Tidak", "Suami", "Istri", "Anak", "Keluarga", "Lainnya"]),
            new("keterangan_pendamping", "Keterangan Pendamping", 30),
            new("anamnesa", "Anamnesis", 500, Wajib: true, Bagian: "Pemeriksaan"),
            new("pemeriksaan_fisik", "Pemeriksaan Fisik", 1500),
            new("diagnosa_medis", "Diagnosis Medis", 200),
            new("diagnosa_fungsi", "Diagnosis Fungsi", 200),
            new("tatalaksana", "Tata Laksana KFR", 2000, Bagian: "Rencana dan Evaluasi"),
            new("anjuran", "Anjuran", 500),
            new("evaluasi", "Evaluasi", 500),
            new("suspek_penyakit_kerja", "Suspek Penyakit Kerja", Pilihan: ["Tidak", "Ya"]),
            new("keterangan_suspek_penyakit_kerja", "Keterangan Suspek Penyakit Kerja", 70),
        ])
    {
        SatuPerKunjungan = true,
        DaftarLengkap = true,
        NilaiSaatTambah = ("status_program", "Belum Selesai"),
        PeringatanHapus = "Sesi Program KFR yang tertaut ke layanan ini juga akan dihapus.",
    };

    public static readonly FormKlinis AdmisiSkoringTolac = new(
        "btnAdmisiSkoringTOLAC", "Admisi & Skoring TOLAC", "admisi_skoring_tolac",
        "admisi_skoring_tolac", PemilikForm.Dokter,
        [
            new("his_frekuensi", "Frekuensi His", 2, Wajib: true, Bagian: "Pemeriksaan"),
            new("his_durasi_detik", "Durasi His (detik)", 5, Wajib: true),
            new("djj", "Denyut Jantung Janin", 5, Wajib: true),
            new("pembukaan_cm", "Pembukaan (cm)", 2, Wajib: true),
            new("pendataran_persen", "Pendataran (%)", 3, Wajib: true),
            new("penurunan_kepala", "Penurunan Kepala", 20, Wajib: true),
            new("pilihan_usia", "Usia Ibu", Pilihan: ["< 40 Tahun", ">= 40 Tahun"], Bagian: "Skor Flamm–Geiger"),
            new("skor_usia", "Skor Usia", 1, Otomatis: true),
            new("pilihan_riwayat_pervaginam", "Riwayat Persalinan Pervaginam", Pilihan: ["Sebelum & Sesudah SC", "Sesudah SC Saja", "Sebelum SC Saja", "Tidak Pernah"]),
            new("skor_riwayat_pervaginam", "Skor Riwayat Pervaginam", 1, Otomatis: true),
            new("pilihan_indikasi_sc", "Indikasi SC Sebelumnya", Pilihan: ["Bukan Kegagalan Kemajuan Persalinan", "Kegagalan Kemajuan Persalinan / CPD-distosia"]),
            new("skor_indikasi_sc", "Skor Indikasi SC", 1, Otomatis: true),
            new("pilihan_pendataran", "Pendataran Serviks", Pilihan: [">75%", "25–75%", "<25%"]),
            new("skor_pendataran", "Skor Pendataran", 1, Otomatis: true),
            new("pilihan_pembukaan", "Pembukaan Serviks", Pilihan: [">=4 cm", "<4 cm"]),
            new("skor_pembukaan", "Skor Pembukaan", 1, Otomatis: true),
            new("total_skor", "Total Skor", 2, Otomatis: true),
            new("peluang_vbac", "Peluang VBAC (%)", 6, Otomatis: true),
            new("keputusan", "Keputusan Dokter", Pilihan: ["Lanjut TOLAC", "Lakukan SC"], Bagian: "Keputusan"),
            new("keterangan", "Keterangan", 100),
        ])
    {
        SatuPerKunjungan = true,
        DaftarLengkap = true,
        Kelompok = FormKlinisKatalog.Observasi,
        Hitung = isi =>
        {
            var usia = isi["pilihan_usia"] == "< 40 Tahun" ? 2 : 0;
            var riwayat = isi["pilihan_riwayat_pervaginam"] switch
            {
                "Sebelum & Sesudah SC" => 4,
                "Sesudah SC Saja" => 2,
                "Sebelum SC Saja" => 1,
                _ => 0,
            };
            var indikasi = isi["pilihan_indikasi_sc"] == "Bukan Kegagalan Kemajuan Persalinan" ? 1 : 0;
            var pendataran = isi["pilihan_pendataran"] switch { ">75%" => 2, "25–75%" => 1, _ => 0 };
            var pembukaan = isi["pilihan_pembukaan"] == ">=4 cm" ? 1 : 0;
            var total = usia + riwayat + indikasi + pendataran + pembukaan;
            isi["skor_usia"] = usia.ToString();
            isi["skor_riwayat_pervaginam"] = riwayat.ToString();
            isi["skor_indikasi_sc"] = indikasi.ToString();
            isi["skor_pendataran"] = pendataran.ToString();
            isi["skor_pembukaan"] = pembukaan.ToString();
            isi["total_skor"] = total.ToString();
            isi["peluang_vbac"] = total switch
            {
                <= 2 => "42-49",
                3 => "59-60",
                4 => "64-67",
                5 => "77-79",
                6 => "88-89",
                7 => "93",
                _ => "95-99",
            };
        },
        Periksa = isi => new[] { "his_frekuensi", "his_durasi_detik", "djj", "pembukaan_cm", "pendataran_persen" }
            .Any(kolom => isi[kolom].Any(c => !char.IsDigit(c) && c is not ('.' or '-')))
                ? "Isian angka pada pemeriksaan hanya menerima digit, titik, dan tanda hubung."
                : null,
    };

    public static readonly FormKlinis HasilPersalinanTolac = new(
        "btnHasilPersalinanTOLAC", "Resume Hasil Persalinan TOLAC", "hasil_persalinan_tolac",
        "hasil_persalinan_tolac", PemilikForm.Dokter,
        [
            new("awitan_persalinan", "Awitan Persalinan", Pilihan: ["Spontan", "Induksi"], Bagian: "Persalinan"),
            new("augmentasi", "Augmentasi", Pilihan: ["Tidak", "Ya"]),
            new("ctg_kontinu", "CTG Kontinu", Pilihan: ["Ya", "Tidak"]),
            new("cara_persalinan", "Cara Persalinan", Pilihan: ["VBAC Berhasil", "Gagal TOLAC - SC Ulang"]),
            new("indikasi_gagal", "Indikasi Gagal TOLAC", 255),
            new("lama_kala2_menit", "Lama Kala II (menit)", 3),
            new("ruptur_uteri", "Ruptur Uteri", Pilihan: ["Tidak Ada", "Dehisensi", "Ruptur Komplit"], Bagian: "Luaran Maternal"),
            new("jumlah_perdarahan_ml", "Jumlah Perdarahan (mL)", 5),
            new("transfusi", "Transfusi", Pilihan: ["Tidak", "Ya"]),
            new("histerektomi", "Histerektomi", Pilihan: ["Tidak", "Ya"]),
            new("komplikasi_lain", "Komplikasi Lain", 255),
            new("luaran_perinatal", "Luaran Perinatal", Pilihan: ["Hidup", "Lahir Mati", "Meninggal Neonatal"], Bagian: "Luaran Perinatal"),
            new("bb_lahir_gram", "Berat Badan Lahir (gram)", 4),
            new("apgar_1", "APGAR 1 Menit", 2),
            new("apgar_5", "APGAR 5 Menit", 2),
            new("hie", "HIE", Pilihan: ["Tidak", "Ya"]),
            new("masuk_nicu", "Masuk NICU", Pilihan: ["Tidak", "Ya"]),
            new("keterangan", "Keterangan", 200),
        ])
    {
        SatuPerKunjungan = true,
        DaftarLengkap = true,
        Kelompok = FormKlinisKatalog.Observasi,
        Periksa = isi =>
        {
            if (isi["cara_persalinan"] == "Gagal TOLAC - SC Ulang" && isi["indikasi_gagal"].Length == 0)
                return "Indikasi Gagal TOLAC wajib diisi.";
            if (isi["luaran_perinatal"] == "Hidup" &&
                (isi["bb_lahir_gram"].Length == 0 || isi["apgar_1"].Length == 0 || isi["apgar_5"].Length == 0))
                return "Berat badan lahir, APGAR 1 menit, dan APGAR 5 menit wajib diisi untuk luaran Hidup.";
            foreach (var kolom in new[] { "lama_kala2_menit", "jumlah_perdarahan_ml", "bb_lahir_gram" })
                if (isi[kolom].Any(c => !char.IsAsciiDigit(c)))
                    return "Lama kala II, jumlah perdarahan, dan berat badan lahir hanya boleh berisi angka.";
            foreach (var kolom in new[] { "apgar_1", "apgar_5" })
                if (isi[kolom].Length > 0 && (isi[kolom].Any(c => !char.IsAsciiDigit(c)) ||
                    !int.TryParse(isi[kolom], out var skor) || skor > 10))
                    return "Nilai APGAR harus antara 0 dan 10.";
            return null;
        },
    };

    public static IReadOnlyList<FormKlinis> Semua =>
        [PenilaianPasienTerminal, UjiFungsiKfr, PenatalaksanaanTerapiOkupasi, PenilaianTerapiWicara,
            PenilaianPsikologi, PenilaianPsikologiKlinis, PenilaianPreInduksi, PenilaianPreOperasi, ChecklistPreOperasi,
            CatatanMpp, EvaluasiAwalMpp, PengkajianPaskaOperasi, EdukasiPasienKeluargaRalan, PenilaianUlangNyeri, CatatanAdimeGizi,
            PasienImunitasRendah, PasienPenyakitMenular, PenilaianTambahanGeriatri, PenilaianPasienKeracunan,
            LaporanTindakan, LayananKfr, AdmisiSkoringTolac, HasilPersalinanTolac];
}
