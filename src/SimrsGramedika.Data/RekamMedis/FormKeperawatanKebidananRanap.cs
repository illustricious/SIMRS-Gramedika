namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Pengkajian awal keperawatan kebidanan rawat inap (<c>RMPenilaianAwalKeperawatanKebidananRanap.java</c>), dengan skala jatuh Morse dan skrining gizi. Riwayat persalinan (per pasien) belum.</summary>
public static class FormKeperawatanKebidananRanap
{
    private static readonly int[][] Jatuh = [[0, 25], [0, 15], [0, 15, 30], [0, 20], [0, 10, 20], [0, 15]];
    private static readonly string[][] PilihanJatuh =
    [
        ["Tidak", "Ya"], ["Tidak", "Ya"], ["Tidak Ada/Kursi Roda/Perawat/Tirah Baring", "Tongkat/Alat Penopang", "Berpegangan Pada Perabot"],
        ["Tidak", "Ya"], ["Normal/Tirah Baring/Imobilisasi", "Lemah", "Terganggu"], ["Sadar Akan Kemampuan Diri Sendiri", "Sering Lupa Akan Keterbatasan Yang Dimiliki"],
    ];
    private static readonly string[] PilihanGizi1 =
        ["Tidak ada penurunan berat badan", "Tidak yakin/ tidak tahu/ terasa baju lebih longgar", "Ya 1-5 kg", "Ya 6-10 kg", "Ya 11-15 kg", "Ya > 15 kg"];
    private static readonly int[] NilaiGizi1 = [0, 2, 1, 2, 3, 4];

    private static string Ambil(IDictionary<string, string> isi, string kolom) => isi.TryGetValue(kolom, out var v) ? v : "";

    public static readonly FormKlinis PenilaianAwal = new(
        "btnPenilaianAwalKeperawatanKebidananRanap", "Pengkajian Awal Keperawatan Kebidanan Rawat Inap",
        "penilaian_awal_keperawatan_kebidanan_ranap", "penilaian_awal_keperawatan_ranapkebidanan", PemilikForm.Petugas,
        [
            new("nip2", "Pengkaji 2", 20, Wajib: true, LookupSql: "SELECT nip AS kode,nama FROM petugas ORDER BY nama", Bagian: "Pengkaji dan DPJP"),
            new("kd_dokter", "DPJP", 20, Wajib: true, LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("informasi", "Informasi", Pilihan: ["Autoanamnesis", "Alloanamnesis"], Bagian: "I. Riwayat Kesehatan"),
            new("tiba_diruang_rawat", "Tiba di Ruang Rawat", Pilihan: ["Jalan Tanpa Bantuan", "Kursi Roda", "Brankar"]),
            new("cara_masuk", "Cara Masuk", Pilihan: ["Poli", "IGD", "VK", "OK", "Lain-lain"]),
            new("keluhan", "Keluhan Utama", Maks: 500, Wajib: true),
            new("rpk", "Riwayat Penyakit Keluarga", Maks: 100, Wajib: true),
            new("psk", "Penyakit Selama Kehamilan", Maks: 100, Wajib: true),
            new("rp", "Riwayat Pembedahan", Maks: 100, Wajib: true),
            new("alergi", "Alergi", Maks: 25),
            new("komplikasi_sebelumnya", "Komplikasi Sebelumnya", Pilihan: ["Tidak", "HAP", "HPP", "PEB/PER/Eklamsi", "Lain-lain"]),
            new("keterangan_komplikasi_sebelumnya", "Keterangan Komplikasi Sebelumnya", Maks: 30),
            new("riwayat_mens_umur", "Mens Umur", Maks: 10),
            new("riwayat_mens_lamanya", "Mens Lamanya", Maks: 10),
            new("riwayat_mens_banyaknya", "Mens Banyaknya", Maks: 10),
            new("riwayat_mens_siklus", "Mens Siklus", Maks: 10),
            new("riwayat_mens_ket_siklus", "Mens Ket Siklus", Pilihan: ["Teratur", "Tidak Teratur"]),
            new("riwayat_mens_dirasakan", "Mens Dirasakan", Pilihan: ["Tidak Ada Masalah", "Dismenorhea", "Spotting", "Menorhagia", "PMS"]),
            new("riwayat_perkawinan_status", "Perkawinan Status", Pilihan: ["Menikah", "Tidak / Belum Menikah"]),
            new("riwayat_perkawinan_ket_status", "Perkawinan Ket Status", Maks: 5),
            new("riwayat_perkawinan_usia1", "Perkawinan Usia1", Maks: 5),
            new("riwayat_perkawinan_ket_usia1", "Perkawinan Ket Usia1", Pilihan: ["-", "Masih Menikah", "Cerai", "Meninggal"]),
            new("riwayat_perkawinan_usia2", "Perkawinan Usia2", Maks: 5),
            new("riwayat_perkawinan_ket_usia2", "Perkawinan Ket Usia2", Pilihan: ["-", "Masih Menikah", "Cerai", "Meninggal"]),
            new("riwayat_perkawinan_usia3", "Perkawinan Usia3", Maks: 5),
            new("riwayat_perkawinan_ket_usia3", "Perkawinan Ket Usia3", Pilihan: ["-", "Masih Menikah", "Cerai", "Meninggal"]),
            new("riwayat_persalinan_g", "Persalinan G", Maks: 10),
            new("riwayat_persalinan_p", "Persalinan P", Maks: 10),
            new("riwayat_persalinan_a", "Persalinan A", Maks: 10),
            new("riwayat_persalinan_hidup", "Persalinan Hidup", Maks: 10),
            new("riwayat_hamil_hpht", "HPHT", Tanggal: true),
            new("riwayat_hamil_usiahamil", "Usia Hamil", Maks: 10),
            new("riwayat_hamil_tp", "Taksiran Persalinan (TP)", Tanggal: true),
            new("riwayat_hamil_imunisasi", "Hamil Imunisasi", Pilihan: ["Tidak Pernah", "T I", "TT II", "TT III", "TT IV"]),
            new("riwayat_hamil_anc", "ANC", Maks: 5),
            new("riwayat_hamil_ancke", "ANC ke", Maks: 5),
            new("riwayat_hamil_ket_ancke", "Keterangan ANC", Pilihan: ["Teratur", "Tidak Teratur"]),
            new("riwayat_hamil_keluhan_hamil_muda", "Hamil Keluhan Hamil Muda", Pilihan: ["Tidak Ada", "Mual", "Muntah", "Perdarahan", "Lain–lain"]),
            new("riwayat_hamil_keluhan_hamil_tua", "Hamil Keluhan Hamil Tua", Pilihan: ["Tidak Ada", "Mual", "Muntah", "Perdarahan", "Lain–lain"]),
            new("riwayat_kb", "Kb", Pilihan: ["Belum Pernah", "Suntik", "Pil", "AKDR", "MOW", "Implan", "Kondom", "Kalender", "MAL", "Coitus Interuptus"]),
            new("riwayat_kb_lamanya", "Kb Lamanya", Maks: 10),
            new("riwayat_kb_komplikasi", "Kb Komplikasi", Pilihan: ["Tidak Ada", "Ada"]),
            new("riwayat_kb_ket_komplikasi", "Kb Ket Komplikasi", Maks: 50),
            new("riwayat_kb_kapaberhenti", "Kb Kapaberhenti", Maks: 20),
            new("riwayat_kb_alasanberhenti", "Kb Alasanberhenti", Maks: 50),
            new("riwayat_genekologi", "Genekologi", Pilihan: ["Tidak Ada", "Infertilitas", "Infeksi Virus", "PMS", "Cervisitis Kronis", "Endometriosis", "Mioma", "Polip Cervix", "Kanker Kandungan", "Operasi Kandungan"]),
            new("riwayat_kebiasaan_obat", "Kebiasaan Obat", Pilihan: ["-", "Obat Obatan", "Vitamin", "Jamu Jamuan"]),
            new("riwayat_kebiasaan_ket_obat", "Kebiasaan Ket Obat", Maks: 100),
            new("riwayat_kebiasaan_merokok", "Kebiasaan Merokok", Pilihan: ["Tidak", "Ya"]),
            new("riwayat_kebiasaan_ket_merokok", "Kebiasaan Ket Merokok", Maks: 5),
            new("riwayat_kebiasaan_alkohol", "Kebiasaan Alkohol", Pilihan: ["Tidak", "Ya"]),
            new("riwayat_kebiasaan_ket_alkohol", "Kebiasaan Ket Alkohol", Maks: 5),
            new("riwayat_kebiasaan_narkoba", "Kebiasaan Narkoba", Pilihan: ["Tidak", "Ya"]),
            new("pemeriksaan_kebidanan_mental", "Kebidanan Mental", Maks: 40),
            new("pemeriksaan_kebidanan_keadaan_umum", "Kebidanan Keadaan Umum", Pilihan: ["Baik", "Sedang", "Buruk"]),
            new("pemeriksaan_kebidanan_gcs", "Kebidanan Gcs", Maks: 10),
            new("pemeriksaan_kebidanan_td", "Kebidanan Td", Maks: 8),
            new("pemeriksaan_kebidanan_nadi", "Kebidanan Nadi", Maks: 5),
            new("pemeriksaan_kebidanan_rr", "Kebidanan Rr", Maks: 5),
            new("pemeriksaan_kebidanan_suhu", "Kebidanan Suhu", Maks: 5),
            new("pemeriksaan_kebidanan_spo2", "Kebidanan Spo2", Maks: 5),
            new("pemeriksaan_kebidanan_bb", "Kebidanan Bb", Maks: 5),
            new("pemeriksaan_kebidanan_tb", "Kebidanan Tb", Maks: 5),
            new("pemeriksaan_kebidanan_lila", "Kebidanan Lila", Maks: 5),
            new("pemeriksaan_kebidanan_tfu", "Kebidanan Tfu", Maks: 10),
            new("pemeriksaan_kebidanan_tbj", "Kebidanan Tbj", Maks: 10),
            new("pemeriksaan_kebidanan_letak", "Kebidanan Letak", Maks: 10),
            new("pemeriksaan_kebidanan_presentasi", "Kebidanan Presentasi", Maks: 10),
            new("pemeriksaan_kebidanan_penurunan", "Kebidanan Penurunan", Maks: 10),
            new("pemeriksaan_kebidanan_his", "Kebidanan His", Maks: 10),
            new("pemeriksaan_kebidanan_kekuatan", "Kebidanan Kekuatan", Maks: 10),
            new("pemeriksaan_kebidanan_lamanya", "Kebidanan Lamanya", Maks: 5),
            new("pemeriksaan_kebidanan_djj", "Kebidanan Djj", Maks: 5),
            new("pemeriksaan_kebidanan_ket_djj", "Kebidanan Ket Djj", Pilihan: ["Teratur", "Tidak Teratur"]),
            new("pemeriksaan_kebidanan_portio", "Kebidanan Portio", Maks: 10),
            new("pemeriksaan_kebidanan_pembukaan", "Kebidanan Pembukaan", Maks: 5),
            new("pemeriksaan_kebidanan_ketuban", "Kebidanan Ketuban", Maks: 10),
            new("pemeriksaan_kebidanan_hodge", "Kebidanan Hodge", Maks: 10),
            new("pemeriksaan_kebidanan_panggul", "Kebidanan Panggul", Pilihan: ["Luas", "Sedang", "Sempit", "Tidak Dilakukan Pemeriksaan"]),
            new("pemeriksaan_kebidanan_inspekulo", "Kebidanan Inspekulo", Pilihan: ["Dilakukan", "Tidak"]),
            new("pemeriksaan_kebidanan_ket_inspekulo", "Kebidanan Ket Inspekulo", Maks: 50),
            new("pemeriksaan_kebidanan_lakmus", "Kebidanan Lakmus", Pilihan: ["Dilakukan", "Tidak"]),
            new("pemeriksaan_kebidanan_ket_lakmus", "Kebidanan Ket Lakmus", Maks: 50),
            new("pemeriksaan_kebidanan_ctg", "Kebidanan Ctg", Pilihan: ["Dilakukan", "Tidak"]),
            new("pemeriksaan_kebidanan_ket_ctg", "Kebidanan Ket Ctg", Maks: 50),
            new("pemeriksaan_umum_kepala", "Umum Kepala", Pilihan: ["Normocephale", "Hydrocephalus", "Lain-lain"]),
            new("pemeriksaan_umum_muka", "Umum Muka", Pilihan: ["Normal", "Pucat", "Oedem", "Lain-lain"]),
            new("pemeriksaan_umum_mata", "Umum Mata", Pilihan: ["Conjungtiva Merah Muda", "Conjungtiva Pucat", "Sklera Ikterik", "Pandangan Kabur", "Lain-lain"]),
            new("pemeriksaan_umum_hidung", "Umum Hidung", Pilihan: ["Normal", "Sekret", "Polip", "Lain-lain"]),
            new("pemeriksaan_umum_telinga", "Umum Telinga", Pilihan: ["Bersih", "Serumen", "Polip", "Lain-lain"]),
            new("pemeriksaan_umum_mulut", "Umum Mulut", Pilihan: ["Bersih", "Kotor", "Lain-lain"]),
            new("pemeriksaan_umum_leher", "Umum Leher", Pilihan: ["Normal", "Pembesaran KGB", "Pembesaran Kelenjar Tiroid", "Lain-lain"]),
            new("pemeriksaan_umum_dada", "Umum Dada", Pilihan: ["Mamae Simetris", "Mamae Asimetris", "Aerola Hiperpigmentasi", "Kolustrum (+)", "Tumor", "Puting Susu Menonjol"]),
            new("pemeriksaan_umum_perut", "Umum Perut", Pilihan: ["Luka Bekas Operasi", "Nyeri Tekan (Ya)", "Nyeri Tekan (Tidak)", "Lain-lain"]),
            new("pemeriksaan_umum_genitalia", "Umum Genitalia", Pilihan: ["Bersih", "Kotor", "Varises", "Oedem", "Hematoma", "Hemoroid", "Lain-lain"]),
            new("pemeriksaan_umum_ekstrimitas", "Umum Ekstrimitas", Pilihan: ["Normal", "Oedem", "Refleks Patella Ada", "Lain-lain"]),
            new("pengkajian_fungsi_kemampuan_aktifitas", "Kemampuan Aktifitas", Pilihan: ["Mandiri", "Bantuan minimal", "Bantuan Sebagian", "Ketergantungan Total"]),
            new("pengkajian_fungsi_berjalan", "Berjalan", Pilihan: ["TAK", "Penurunan Kekuatan/ROM", "Paralisis", "Sering Jatuh", "Deformitas", "Hilang keseimbangan", "Riwayat Patah Tulang", "Lain-lain"]),
            new("pengkajian_fungsi_ket_berjalan", "Ket Berjalan", Maks: 50),
            new("pengkajian_fungsi_aktivitas", "Aktivitas", Pilihan: ["Tirah Baring", "Duduk", "Berjalan"]),
            new("pengkajian_fungsi_ambulasi", "Ambulasi", Pilihan: ["Walker", "Tongkat", "Kursi Roda", "Tidak Menggunakan"]),
            new("pengkajian_fungsi_ekstrimitas_atas", "Ekstrimitas Atas", Pilihan: ["TAK", "Lemah", "Oedema", "Tidak Simetris", "Lain-lain"]),
            new("pengkajian_fungsi_ket_ekstrimitas_atas", "Ket Ekstrimitas Atas", Maks: 50),
            new("pengkajian_fungsi_ekstrimitas_bawah", "Ekstrimitas Bawah", Pilihan: ["TAK", "Varises", "Oedema", "Tidak Simetris", "Lain-lain"]),
            new("pengkajian_fungsi_ket_ekstrimitas_bawah", "Ket Ekstrimitas Bawah", Maks: 50),
            new("pengkajian_fungsi_kemampuan_menggenggam", "Kemampuan Menggenggam", Pilihan: ["Tidak Ada Kesulitan", "Terakhir", "Lain-lain"]),
            new("pengkajian_fungsi_ket_kemampuan_menggenggam", "Ket Kemampuan Menggenggam", Maks: 50),
            new("pengkajian_fungsi_koordinasi", "Koordinasi", Pilihan: ["Tidak Ada Kesulitan", "Ada Masalah"]),
            new("pengkajian_fungsi_ket_koordinasi", "Ket Koordinasi", Maks: 50),
            new("pengkajian_fungsi_gangguan_fungsi", "Gangguan Fungsi", Pilihan: ["Tidak (Tidak Perlu Co DPJP)", "Ya (Co DPJP)"]),
            new("riwayat_psiko_kondisipsiko", "Psiko Kondisipsiko", Pilihan: ["Tidak Ada Masalah", "Marah", "Takut", "Depresi", "Cepat Lelah", "Cemas", "Gelisah", "Sulit Tidur", "Lain-lain"]),
            new("riwayat_psiko_adakah_prilaku", "Psiko Adakah Prilaku", Pilihan: ["Tidak Ada Masalah", "Perilaku Kekerasan", "Gangguan Efek", "Gangguan Memori", "Halusinasi", "Kecenderungan Percobaan Bunuh Diri", "Lain-lain"]),
            new("riwayat_psiko_ket_adakah_prilaku", "Psiko Ket Adakah Prilaku", Maks: 50),
            new("riwayat_psiko_gangguan_jiwa", "Psiko Gangguan Jiwa", Pilihan: ["Tidak", "Ya"]),
            new("riwayat_psiko_hubungan_pasien", "Psiko Hubungan Pasien", Pilihan: ["Harmonis", "Kurang Harmonis", "Tidak Harmonis", "Konflik Besar"]),
            new("riwayat_psiko_tinggal_dengan", "Psiko Tinggal Dengan", Pilihan: ["Sendiri", "Orang Tua", "Suami/Istri", "Keluarga", "Lain-lain"]),
            new("riwayat_psiko_ket_tinggal_dengan", "Psiko Ket Tinggal Dengan", Maks: 50),
            new("riwayat_psiko_budaya", "Psiko Budaya", Pilihan: ["Tidak Ada", "Ada"]),
            new("riwayat_psiko_ket_budaya", "Psiko Ket Budaya", Maks: 50),
            new("riwayat_psiko_pend_pj", "Psiko Pend Pj", Pilihan: ["-", "TS", "TK", "SD", "SMP", "SMA", "SLTA/SEDERAJAT", "D1", "D2", "D3", "D4", "S1", "S2", "S3"]),
            new("riwayat_psiko_edukasi_pada", "Psiko Edukasi Pada", Pilihan: ["Pasien", "Keluarga"]),
            new("riwayat_psiko_ket_edukasi_pada", "Psiko Ket Edukasi Pada", Maks: 50),
            new("penilaian_nyeri", "Nyeri", Pilihan: ["Tidak Ada Nyeri", "Nyeri Akut", "Nyeri Kronis"]),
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
            new("penilaian_jatuh_skala1", "Jatuh Skala1", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuh_nilai1", "Jatuh Nilai1", Otomatis: true),
            new("penilaian_jatuh_skala2", "Jatuh Skala2", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuh_nilai2", "Jatuh Nilai2", Otomatis: true),
            new("penilaian_jatuh_skala3", "Jatuh Skala3", Pilihan: ["Tidak Ada/Kursi Roda/Perawat/Tirah Baring", "Tongkat/Alat Penopang", "Berpegangan Pada Perabot"]),
            new("penilaian_jatuh_nilai3", "Jatuh Nilai3", Otomatis: true),
            new("penilaian_jatuh_skala4", "Jatuh Skala4", Pilihan: ["Tidak", "Ya"]),
            new("penilaian_jatuh_nilai4", "Jatuh Nilai4", Otomatis: true),
            new("penilaian_jatuh_skala5", "Jatuh Skala5", Pilihan: ["Normal/Tirah Baring/Imobilisasi", "Lemah", "Terganggu"]),
            new("penilaian_jatuh_nilai5", "Jatuh Nilai5", Otomatis: true),
            new("penilaian_jatuh_skala6", "Jatuh Skala6", Pilihan: ["Sadar Akan Kemampuan Diri Sendiri", "Sering Lupa Akan Keterbatasan Yang Dimiliki"]),
            new("penilaian_jatuh_nilai6", "Jatuh Nilai6", Otomatis: true),
            new("penilaian_jatuh_totalnilai", "Jatuh Totalnilai", Otomatis: true),
            new("skrining_gizi1", "1. Penurunan Berat Badan Tanpa Diinginkan (6 Bulan)", Pilihan: ["Tidak ada penurunan berat badan", "Tidak yakin/ tidak tahu/ terasa baju lebih longgar", "Ya 1-5 kg", "Ya 6-10 kg", "Ya 11-15 kg", "Ya > 15 kg"]),
            new("nilai_gizi1", "Nilai Gizi 1", Otomatis: true, Bagian: "XI. Skrining Gizi"),
            new("skrining_gizi2", "2. Asupan Makan Berkurang Karena Nafsu Makan Menurun", Pilihan: ["Tidak", "Ya"]),
            new("nilai_gizi2", "Nilai Gizi 2", Otomatis: true),
            new("nilai_total_gizi", "Total Nilai Gizi", Otomatis: true),
            new("skrining_gizi_diagnosa_khusus", "Gizi Diagnosa Khusus", Pilihan: ["Tidak", "Ya"]),
            new("skrining_gizi_ket_diagnosa_khusus", "Gizi Ket Diagnosa Khusus", Maks: 50),
            new("skrining_gizi_diketahui_dietisen", "Gizi Diketahui Dietisen", Pilihan: ["Tidak", "Ya"]),
            new("skrining_gizi_jam_diketahui_dietisen", "Gizi Jam Diketahui Dietisen", Maks: 10),
            new("masalah", "Masalah Kebidanan", Maks: 1000, Wajib: true),
            new("rencana", "Rencana Kebidanan/Tindakan", Maks: 1000, Wajib: true),
        ])
    {
        KolomPemilikKhusus = "nip1",
        SatuPerKunjungan = true,
        Hitung = isi =>
        {
            var total = 0;
            for (var i = 0; i < Jatuh.Length; i++)
            {
                var indeks = Array.IndexOf(PilihanJatuh[i], Ambil(isi, $"penilaian_jatuh_skala{i + 1}"));
                var nilai = indeks >= 0 ? Jatuh[i][indeks] : 0;
                isi[$"penilaian_jatuh_nilai{i + 1}"] = nilai.ToString();
                total += nilai;
            }
            isi["penilaian_jatuh_totalnilai"] = total.ToString();

            var g1 = Array.IndexOf(PilihanGizi1, Ambil(isi, "skrining_gizi1"));
            var gizi1 = g1 >= 0 ? NilaiGizi1[g1] : 0;
            var gizi2 = Ambil(isi, "skrining_gizi2") == "Ya" ? 1 : 0;
            isi["nilai_gizi1"] = gizi1.ToString();
            isi["nilai_gizi2"] = gizi2.ToString();
            isi["nilai_total_gizi"] = (gizi1 + gizi2).ToString();
        },
        Keterangan = isi =>
        {
            var total = int.TryParse(isi.GetValueOrDefault("penilaian_jatuh_totalnilai"), out var t) ? t : 0;
            return total < 25 ? "Tingkat Resiko : Risiko Rendah (0-24), Tindakan : Intervensi pencegahan risiko jatuh standar"
                : total < 45 ? "Tingkat Resiko : Risiko Sedang (25-44), Tindakan : Intervensi pencegahan risiko jatuh standar"
                : "Tingkat Resiko : Risiko Tinggi (> 45), Tindakan : Intervensi pencegahan risiko jatuh standar dan Intervensi risiko jatuh tinggi";
        },
    };
}
