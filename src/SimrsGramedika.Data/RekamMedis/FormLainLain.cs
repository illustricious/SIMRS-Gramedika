namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Formulir rekam medis lain yang mengikuti pola satu tabel per kunjungan.</summary>
internal static class FormLainLain
{
    private static readonly string[][] SkalaDehidrasi =
    [
        ["Baik", "Lesu/Haus", "Gelisah, Haus, Mengantuk, Hingga Syok"],
        ["Biasa", "Cekung", "Sangat Cekung"],
        ["Biasa", "Kering", "Sangat Kering"],
        ["< 30 x/menit", "30 - 40 x/menit", "> 40 x/menit"],
        ["Baik", "Kurang", "Jelek"],
        ["< 120 x/menit", "120 - 140 x/menit", "> 140 x/menit"],
    ];

    private static readonly string[] KontraIndikasiFibrinolitik =
    [
        "TB Sistolitik >180-200 mmHg Atau Diastolik >100-110 mmHg",
        "Perbedaan TD Sistolik Lengan Kanan Dan Kiri >15 mmHg",
        "Riwayat Penyakit System Saraf Pusat Struktural",
        "Riwayat Trauma Tertutup Signifikan Pada Kepala / Wajah Dalam 3 Minggu Terakhir",
        "Stroke Iskemik >3 Jam Atau <3 Bulan",
        "Trauma Mayor, Pembedahan (Termasuk Bedah Laser Mata), Perdarahan Gigi/Gusi Dalam 2-4 Minggu Terakhir",
        "Riwayat Perdarahan Intrakranial",
        "Perdarahan, Masalah Pembekuan/Penggunaan Antikoagulan",
        "Wanita Hamil",
        "Penyakit Sistemik Serius (Misalnya Kanker Tingkat Lanjut, Penyakit Hati, Atau Gagal Ginjal Berat)",
    ];

    private static readonly string[] RisikoTinggiFibrinolitik =
    [
        "HR > 100x/menit Dan TD Sistolik <100 mmhg",
        "Edema Paru (Rales)",
        "Tanda-tanda Syok (Dingin, Lembab)",
        "Kontradiksi Terapi Fibrinolitik",
        "Memerlukan RJP",
    ];

    private static IsianKlinis[] IsianChecklistFibrinolitik() =>
    [
        .. KontraIndikasiFibrinolitik.Select((label, index) => new IsianKlinis[]
        {
            new($"kontra_indikasi{index + 1}", label, Pilihan: ["Tidak", "Ya"], Bagian: index == 0 ? "I. Pasien Kontra Indikasi" : null),
            new($"keterangan_kontra_indikasi{index + 1}", $"Keterangan Kontraindikasi {index + 1}", 30),
        }).SelectMany(x => x),
        .. RisikoTinggiFibrinolitik.Select((label, index) => new IsianKlinis[]
        {
            new($"risiko_tinggi{index + 1}", label, Pilihan: ["Tidak", "Ya"], Bagian: index == 0 ? "II. Pasien Risiko Tinggi" : null),
            new($"keterangan_risiko_tinggi{index + 1}", $"Keterangan Risiko Tinggi {index + 1}", 30),
        }).SelectMany(x => x),
        new("kesimpulan", "Kesimpulan", 150, Bagian: "III. Kesimpulan"),
        new("persyaratan_ekg_pre_streptase", "EKG Pre Streptase", 80, Bagian: "IV. Persyaratan"),
        new("persyaratan_ekg_post_streptase", "EKG Post Streptase", 80),
        new("cek_troponin", "Cek Troponin", 80),
    ];

    private static IsianKlinis[] IsianChecklistKesiapanAnestesi()
    {
        var isian = new List<IsianKlinis>
        {
            new("kd_dokter", "Dokter Anestesi", 20, Wajib: true, Bagian: "Identitas dan Tindakan",
                LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("tindakan", "Tindakan", 100, Wajib: true),
            new("teknik_anestesi", "Teknik Anestesi", 30, Wajib: true),
        };

        void Tambah(string kolom, string label, string? bagian)
        {
            isian.Add(new(kolom, label, Pilihan: ["Ya", "Tidak"], Wajib: true, Awal: "Tidak", Bagian: bagian));
        }

        (string Kolom, string Label)[][] kelompok =
        [
            [
                ("listrik1", "Syringe pump terhubung dengan sumber listrik, indikator (+)?"),
                ("listrik2", "Layar pemantauan terhubung dengan sumber listrik, indikator (+)?"),
                ("listrik3", "Mesin anestesi terhubung dengan sumber listrik, indikator (+) menyala?"),
                ("listrik4", "Defibrilator terhubung dengan sumber listrik, indikator (+)?"),
            ],
            [
                ("gasmedis1", "Selang oksigen terhubung antara sumber gas dengan mesin anestesi?"),
                ("gasmedis2", "Flow meter O2 di mesin anestesi berfungsi dan aliran gas keluar terasa?"),
                ("gasmedis3", "Compressed air terhubung antara sumber gas dengan mesin anestesi?"),
                ("gasmedis4", "Flow meter Air di mesin anestesi berfungsi dan aliran gas keluar terasa?"),
                ("gasmedis5", "N2O terhubung antara sumber gas dengan mesin anestesi?"),
                ("gasmedis6", "Flow meter N2O di mesin anestesi berfungsi dan aliran gas keluar terasa?"),
            ],
            [
                ("mesinanes1", "Power ON?"),
                ("mesinanes2", "Self calibration: DONE?"),
                ("mesinanes3", "Tidak ada kebocoran sirkuit napas?"),
                ("mesinanes4", "Zat volatil terisi?"),
                ("mesinanes5", "Absorber CO2 dalam kondisi baik?"),
            ],
            [
                ("jalannapas1", "Sungkup muka tersedia dalam ukuran yang benar?"),
                ("jalannapas2", "Oropharyngeal airway (Guedel) tersedia dalam ukuran yang benar?"),
                ("jalannapas3", "Batang laringoskop berisi baterai?"),
                ("jalannapas4", "Bilah laringoskop tersedia dalam ukuran yang benar?"),
                ("jalannapas5", "Gagang dan bilah laringoskop berfungsi baik?"),
                ("jalannapas6", "ETT atau LMA tersedia dalam ukuran yang benar dan tidak bocor?"),
                ("jalannapas7", "Stilet (introducer) tersedia?"),
                ("jalannapas8", "Semprit untuk mengembangkan cuff tersedia?"),
                ("jalannapas9", "Forceps Magill tersedia?"),
            ],
            [
                ("lainlain1", "Stetoskop tersedia?"),
                ("lainlain2", "Suction berfungsi baik?"),
                ("lainlain3", "Selang suction terhubung, kateter suction sesuai ukuran?"),
                ("lainlain4", "Plester untuk fiksasi tersedia?"),
                ("lainlain5", "Blanket roll/hemotherm/radiant heater terhubung dan berfungsi baik?"),
                ("lainlain6", "Blanket roll dilapisi alas?"),
                ("lainlain7", "Lidocaine spray/jelly tersedia?"),
                ("lainlain8", "Defibrillator jelly tersedia?"),
            ],
            [
                ("obatobat1", "Epinefrin tersedia?"),
                ("obatobat2", "Atropin tersedia?"),
                ("obatobat3", "Antibiotika tersedia?"),
                ("obatobat4", "Pelumpuh otot tersedia?"),
                ("obatobat5", "Sedatif (midazolam/propofol/etomidat/ketamin/tiopental) tersedia?"),
                ("obatobat6", "Opiat/opioid tersedia?"),
            ],
        ];
        string[] judul = ["I. Listrik", "II. Gas Medis", "III. Mesin Anestesi", "IV. Manajemen Jalan Napas", "V. Lain-lain", "VI. Obat-obat"];
        for (var i = 0; i < kelompok.Length; i++)
        {
            var awalBagian = true;
            foreach (var (kolom, label) in kelompok[i])
            {
                Tambah(kolom, label, awalBagian ? judul[i] : null);
                awalBagian = false;
            }
        }

        isian.Add(new("keterangan_lainnya", "Keterangan Lainnya", 1000, Bagian: "VII. Keterangan Lainnya"));
        return [.. isian];
    }

    private static IsianKlinis[] IsianCatatanAnestesiSedasi()
    {
        var isian = new List<IsianKlinis>
        {
            new("kd_dokter_bedah", "Dokter Bedah", 20, Wajib: true, Bagian: "Tim dan Diagnosis",
                LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("nip_perawat_anestesi", "Petugas Anestesi", 20, Wajib: true,
                LookupSql: "SELECT nip AS kode,nama FROM petugas ORDER BY nama"),
            new("nip_perawat_ok", "Petugas Kamar Operasi", 20, Wajib: true,
                LookupSql: "SELECT nip AS kode,nama FROM petugas ORDER BY nama"),
            new("diagnosa_pre_bedah", "Diagnosis Pra Bedah", 50, Wajib: true),
            new("tindakan_jenis_pembedahan", "Tindakan / Jenis Pembedahan", 50, Wajib: true),
            new("diagnosa_pasca_bedah", "Diagnosis Pasca Bedah", 50, Wajib: true),
            new("pre_induksi_jam", "Jam Pre Induksi", 10, Bagian: "Pemeriksaan Pre Induksi"),
            new("pre_induksi_td", "Tensi", 8), new("pre_induksi_nadi", "Nadi", 5),
            new("pre_induksi_rr", "Pernapasan", 5), new("pre_induksi_suhu", "Suhu", 5),
            new("pre_induksi_o2", "Saturasi O2", 5), new("pre_induksi_tb", "Tinggi Badan", 5),
            new("pre_induksi_bb", "Berat Badan", 5),
            new("pre_induksi_kesadaran", "Kesadaran", Pilihan: ["Compos Mentis", "Somnolence", "Sopor", "Coma", "Alert", "Confusion", "Voice", "Pain", "Unresponsive", "Apatis", "Delirium"]),
            new("pre_induksi_rhesus", "Rhesus", Pilihan: ["+", "-"]),
            new("pre_induksi_hb", "Hemoglobin", 5), new("pre_induksi_ht", "Hematokrit", 5),
            new("pre_induksi_leko", "Leukosit", 5), new("pre_induksi_trombo", "Trombosit", 5),
            new("pre_induksi_btct", "BT / CT", 5), new("pre_induksi_gds", "Gula Darah Sewaktu", 5),
            new("pre_induksi_lainlain", "Pemeriksaan Lain", 30),
        };

        void Enum(string kolom, string label, string? bagian, params string[] pilihan) =>
            isian.Add(new(kolom, label, Pilihan: pilihan, Bagian: bagian));
        void Teks(string kolom, string label, int maks, string? bagian = null) =>
            isian.Add(new(kolom, label, maks, Bagian: bagian));

        Enum("teknik_alat_hiopotensi", "Hiopotensi", "Teknik dan Alat", "Tidak", "Ya");
        Enum("teknik_alat_tci", "TCI", null, "Tidak", "Ya");
        Enum("teknik_alat_cpb", "CPB", null, "Tidak", "Ya");
        Enum("teknik_alat_ventilasi", "Ventilasi", null, "Tidak", "Ya");
        Enum("teknik_alat_broncoskopy", "Bronkoskopi", null, "Tidak", "Ya");
        Enum("teknik_alat_glidescopi", "Glidescope", null, "Tidak", "Ya");
        Enum("teknik_alat_usg", "USG", null, "Tidak", "Ya");
        Enum("teknik_alat_stimulator_saraf", "Stimulator Saraf", null, "Tidak", "Ya");
        Teks("teknik_alat_lainlain", "Alat Lain", 100);
        Enum("monitoring_ekg", "EKG", "Monitoring", "Tidak", "Ya");
        Teks("monitoring_ekg_keterangan", "Keterangan EKG", 50);
        Enum("monitoring_arteri", "Arteri", null, "Tidak", "Ya");
        Teks("monitoring_arteri_keterangan", "Keterangan Arteri", 50);
        Enum("monitoring_cvp", "CVP", null, "Tidak", "Ya");
        Teks("monitoring_cvp_keterangan", "Keterangan CVP", 50);
        foreach (var (kolom, label) in new[] {
            ("monitoring_etco", "EtCO2"), ("monitoring_stetoskop", "Stetoskop"), ("monitoring_nibp", "NIBP"),
            ("monitoring_ngt", "NGT"), ("monitoring_bis", "BIS"), ("monitoring_cath_a_pulmo", "Cath A Pulmo"),
            ("monitoring_spo2", "SpO2"), ("monitoring_kateter", "Kateter Urine"), ("monitoring_temp", "Temperatur") })
            Enum(kolom, label, null, "Tidak", "Ya");
        Teks("monitoring_lainlain", "Monitoring Lain", 100);
        Enum("status_fisik_asa", "Status Fisik ASA", "Status Fisik", "1", "2", "3", "4", "5", "E");
        isian.Add(new("status_fisik_alergi", "Alergi", Pilihan: ["Tidak", "Ya"], Wajib: true, Awal: "Tidak", Bagian: "Status Fisik"));
        Teks("status_fisik_alergi_keterangan", "Keterangan Alergi", 50);
        Teks("status_fisik_penyulit_sedasi", "Penyulit Pra Anestesi / Sedasi", 150, "Perencanaan Anestesi");
        Enum("perencanaan_lanjut", "Lanjut Tindakan", null, "Ya", "Tidak");
        Enum("perencanaan_lanjut_sedasi", "Sedasi", null, "Tidak", "Sedang", "Dalam", "Lain-lain");
        Teks("perencanaan_lanjut_sedasi_keterangan", "Keterangan Sedasi", 30);
        Enum("perencanaan_lanjut_spinal", "Spinal", null, "Tidak", "Ya");
        Enum("perencanaan_lanjut_anestesi_umum", "Anestesi Umum", null, "Tidak", "Ya");
        Teks("perencanaan_lanjut_anestesi_umum_keterangan", "Keterangan Anestesi Umum", 30);
        Enum("perencanaan_lanjut_blok_perifer", "Blok Perifer", null, "Tidak", "Ya");
        Teks("perencanaan_lanjut_blok_perifer_keterangan", "Keterangan Blok Perifer", 30);
        Enum("perencanaan_lanjut_epidural", "Epidural", null, "Tidak", "Ya");
        Enum("perencanaan_batal", "Batal Tindakan", "Keputusan", "Tidak", "Ya");
        Teks("perencanaan_batal_alasan", "Alasan / Keterangan Batal Tindakan", 150);
        return [.. isian];
    }

    private static IsianKlinis[] IsianSignInSebelumAnestesi() =>
    [
        new("sncn", "SN/CN", 25, Wajib: true, Bagian: "Identitas Pasien dan Tindakan"),
        new("tindakan", "Tindakan", 50, Wajib: true),
        new("kd_dokter_bedah", "Dokter Bedah", 20, Wajib: true,
            LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
        new("kd_dokter_anestesi", "Dokter Anestesi", 20, Wajib: true,
            LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
        new("identitas", "Identitas pasien dikonfirmasi", Pilihan: ["Ya", "Tidak"], Bagian: "Sign-In"),
        new("penandaan_area_operasi", "Penandaan Area Operasi", Pilihan: ["Ada", "Tidak Ada", "Tidak Diperlukan"]),
        new("alergi", "Alergi", 30),
        new("resiko_aspirasi", "Risiko Aspirasi", Pilihan: ["Ada", "Tidak Ada"]),
        new("resiko_aspirasi_rencana_antisipasi", "Rencana Antisipasi Risiko Aspirasi", 50),
        new("resiko_kehilangan_darah", "Risiko Kehilangan Darah", Pilihan: ["Tidak Ada", "Ada"]),
        new("resiko_kehilangan_darah_line", "Jalur IV Line", 30),
        new("resiko_kehilangan_darah_rencana_antisipasi", "Rencana Antisipasi Kehilangan Darah", 50),
        new("kesiapan_alat_obat_anestesi", "Kesiapan Alat dan Obat Anestesi", Pilihan: ["Lengkap", "Pulsa Oximetri", "Tidak Lengkap"]),
        new("kesiapan_alat_obat_anestesi_rencana_antisipasi", "Rencana Antisipasi Kesiapan Alat", 50),
    ];

    private static readonly string[][] SkalaAldrette =
    [
        ["Tidak Sanggup Menggerakan Satupun Anggota Gerak", "Sanggup Gerak 2 Anggota Tubuh", "Sanggup Gerak 4 Anggota Tubuh"],
        ["Apnea Atau Napas Tidak Adekuat", "Sesak Atau Pernapasan Sedikit Terbatas", "Sanggup Bernafas Dalam Serta Disuruh Batuk"],
        ["± 50% Tekanan Darah Pra Anestesi", "± 20% - 50% Tekanan Darah Pra Anestesi", "± 20% Tekanan Darah Pra Anestesi"],
        ["Tidak Ada Respon", "Respon Terhadap Panggilan", "Sadar Penuh"],
        ["Cianosis", "Pucat", "Kemerahan / Normal"],
    ];

    private static IsianKlinis[] IsianAldrette()
    {
        string[] kriteria = ["Aktivitas", "Respirasi", "Tekanan Darah", "Kesadaran", "Warna Kulit"];
        var isian = new List<IsianKlinis>();
        for (var i = 0; i < SkalaAldrette.Length; i++)
        {
            var n = i + 1;
            isian.Add(new($"penilaian_skala{n}", kriteria[i], Pilihan: SkalaAldrette[i], Wajib: true, Bagian: i == 0 ? "Kriteria Aldrette" : null));
            isian.Add(new($"penilaian_nilai{n}", $"Nilai {n}", Pilihan: ["0", "1", "2"], Wajib: true, Otomatis: true));
        }
        isian.Add(new("penilaian_totalnilai", "Total Nilai", Otomatis: true));
        isian.Add(new("keluar", "Keputusan Keluar", 200, Bagian: "Keputusan dan Instruksi"));
        isian.Add(new("instruksi", "Instruksi", 250));
        isian.Add(new("kd_dokter", "Dokter", 20, Wajib: true,
            LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"));
        return [.. isian];
    }

    private static readonly string[][] SkalaSteward =
    [
        ["Belum Respon", "Bangun Jika Dipanggil", "Sadar Penuh"],
        ["Perlu Bantuan Bernafas", "Berusaha Bernafas", "Batuk / Menangis"],
        ["Tidak Bergerak", "Gerakan Tanpa Tujuan", "Gerakan Beraturan"],
    ];

    private static IsianKlinis[] IsianSteward() =>
    [
        new("penilaian_skala1", "Kesadaran", Pilihan: SkalaSteward[0], Wajib: true, Bagian: "Kriteria Steward"),
        new("penilaian_nilai1", "Nilai Kesadaran", Pilihan: ["0", "1", "2"], Wajib: true, Otomatis: true),
        new("penilaian_skala2", "Respirasi", Pilihan: SkalaSteward[1], Wajib: true),
        new("penilaian_nilai2", "Nilai Respirasi", Pilihan: ["0", "1", "2"], Wajib: true, Otomatis: true),
        new("penilaian_skala3", "Aktivitas Motorik", Pilihan: SkalaSteward[2], Wajib: true),
        new("penilaian_nilai3", "Nilai Aktivitas Motorik", Pilihan: ["0", "1", "2"], Wajib: true, Otomatis: true),
        new("penilaian_totalnilai", "Total Nilai", Otomatis: true),
        new("keluar", "Keputusan Keluar", 200, Bagian: "Keputusan dan Instruksi"),
        new("instruksi", "Instruksi", 200),
        new("kd_dokter", "Dokter", 20, Wajib: true,
            LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
    ];

    private static readonly string[] SkalaBromage =
    [
        "Gerakan Penuh Dari Tungkai", "Tidak Mampu Extensi Tungkai",
        "Tidak Mampu Flexi Lutut", "Tidak Mampu Flexi Pergelangan Kaki",
    ];

    private static IsianKlinis[] IsianBromage() =>
    [
        new("penilaian_skala1", "Skala Bromage", Pilihan: SkalaBromage, Wajib: true,
            Bagian: "Penilaian Bromage", Awal: "Tidak Mampu Flexi Pergelangan Kaki"),
        new("penilaian_nilai1", "Nilai", Pilihan: ["0", "1", "2", "3"], Wajib: true, Otomatis: true),
        new("keluar", "Keputusan Keluar", 200, Bagian: "Keputusan dan Instruksi"),
        new("instruksi", "Instruksi", 200),
        new("kd_dokter", "Dokter", 20, Wajib: true,
            LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
    ];

    private static FormKlinis BuatPenilaianRisikoTambahan(string tile, string judul, string tabel, string izin,
        (string Kolom, string Skor, string Label)[] statik, (string Kolom, string Skor, string Label)[] dinamis)
    {
        var isian = new List<IsianKlinis>();
        void TambahFaktor((string Kolom, string Skor, string Label)[] faktor, string bagian, int poinYa)
        {
            for (var i = 0; i < faktor.Length; i++)
            {
                var item = faktor[i];
                isian.Add(new(item.Kolom, item.Label, Pilihan: ["Tidak", "Ya", "Tidak Tahu"],
                    Bagian: i == 0 ? bagian : null));
                isian.Add(new(item.Skor, $"Skor {item.Label}", poinYa.ToString().Length, Otomatis: true));
            }
        }

        TambahFaktor(statik, "I. Faktor Statik", 1);
        isian.Add(new("statik_skortotal", "Jumlah Skor Statik", 3, Otomatis: true));
        TambahFaktor(dinamis, "II. Faktor Dinamis", 2);
        isian.Add(new("dinamis_skortotal", "Jumlah Skor Dinamis", 3, Otomatis: true));
        isian.Add(new("faktor_faktor_pencegahan", "Faktor-faktor Pencegahan", 500, Bagian: "III. Faktor Pencegahan"));
        isian.Add(new("total_skor", "Total Skor Risiko", 3, Otomatis: true, Bagian: "IV. Hasil Penilaian"));
        isian.Add(new("level_skor", "Level Risiko", 20, Otomatis: true));

        return new(tile, judul, tabel, izin, PemilikForm.Petugas, [.. isian])
        {
            SatuPerKunjungan = true,
            DaftarLengkap = true,
            Batas48Jam = false,
            IkutKunciTanggal = false,
            CekWaktuRegistrasi = false,
            Hitung = isi =>
            {
                foreach (var item in statik)
                    isi[item.Skor] = isi[item.Kolom] == "Ya" ? "1" : "0";
                foreach (var item in dinamis)
                    isi[item.Skor] = isi[item.Kolom] == "Ya" ? "2" : "0";
                var totalStatik = statik.Sum(item => int.Parse(isi[item.Skor]));
                var totalDinamis = dinamis.Sum(item => int.Parse(isi[item.Skor]));
                var total = totalStatik + totalDinamis;
                isi["statik_skortotal"] = totalStatik.ToString();
                isi["dinamis_skortotal"] = totalDinamis.ToString();
                isi["total_skor"] = total.ToString();
                isi["level_skor"] = total < 7 ? "Rendah(<7)" : total <= 14 ? "Sedang(7-14)" : "Tinggi(>14)";
            },
        };
    }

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

    public static readonly FormKlinis PenilaianDerajatDehidrasi = new(
        "btnPenilaianDerajatDehidrasi", "Pengkajian Derajat Dehidrasi", "penilaian_dehidrasi",
        "penilaian_derajat_dehidrasi", PemilikForm.Dokter,
        [
            new("penilaian1", "Keadaan Umum", Pilihan: SkalaDehidrasi[0], Bagian: "Item Pengkajian"),
            new("penilaian_nilai1", "Nilai Keadaan Umum", 1, Otomatis: true),
            new("penilaian2", "Mata", Pilihan: SkalaDehidrasi[1]),
            new("penilaian_nilai2", "Nilai Mata", 1, Otomatis: true),
            new("penilaian3", "Mulut", Pilihan: SkalaDehidrasi[2]),
            new("penilaian_nilai3", "Nilai Mulut", 1, Otomatis: true),
            new("penilaian4", "Pernafasan", Pilihan: SkalaDehidrasi[3]),
            new("penilaian_nilai4", "Nilai Pernafasan", 1, Otomatis: true),
            new("penilaian5", "Tugor", Pilihan: SkalaDehidrasi[4]),
            new("penilaian_nilai5", "Nilai Tugor", 1, Otomatis: true),
            new("penilaian6", "Nadi", Pilihan: SkalaDehidrasi[5]),
            new("penilaian_nilai6", "Nilai Nadi", 1, Otomatis: true),
            new("penilaian_totalnilai", "Total Nilai", 2, Otomatis: true),
            new("hasil_penilaian", "Hasil Pengkajian", 200),
        ])
    {
        DaftarLengkap = true,
        Hitung = isi =>
        {
            var nilai = new int[6];
            for (var i = 0; i < nilai.Length; i++)
            {
                var pilihan = isi[$"penilaian{i + 1}"];
                nilai[i] = Array.IndexOf(SkalaDehidrasi[i], pilihan) + 1;
                isi[$"penilaian_nilai{i + 1}"] = nilai[i].ToString();
            }

            var total = nilai.Sum();
            isi["penilaian_totalnilai"] = total.ToString();
        },
        Usul = isi =>
        {
            var total = int.TryParse(isi.GetValueOrDefault("penilaian_totalnilai"), out var nilai) ? nilai : 6;
            var interpretasi = total >= 13
                ? "Interpretasi : Dehidrasi Berat"
                : total >= 7
                    ? "Interpretasi : Dehidrasi Ringan-Sedang"
                    : "Interpretasi : Tanpa Dehidrasi";
            return new Dictionary<string, string> { ["hasil_penilaian"] = interpretasi };
        },
    };

    public static readonly FormKlinis PenilaianGrace = new(
        "btnPenilaianGRACEScore", "Penilaian GRACE Score", "penilaian_grace_scor",
        "penilaian_grace_scor", PemilikForm.Dokter,
        [
            new("usia", "Umur (tahun)", 3, Otomatis: true, Bagian: "I. Penilaian"),
            new("skor_usia", "Skor Umur", 3, Otomatis: true),
            new("denyut_jantung", "Heart Rate (bpm)", 3, Wajib: true),
            new("skor_denyut_jantung", "Skor Heart Rate", 3, Otomatis: true),
            new("sistolik", "SBP (mmHg)", 4, Wajib: true),
            new("skor_sistolik", "Skor SBP", 3, Otomatis: true),
            new("kreatinin", "Creatinine (mg/dl)", 5, Wajib: true),
            new("skor_kreatinin", "Skor Creatinine", 3, Otomatis: true),
            new("killip", "Killip Class", Pilihan: [
                "I : Tidak Ada Ronkhi Di Paru", "II : Ronkhi Di Setengah Bawah Paru",
                "III : Ronkhi Hingga Setengah Atas Paru Disertai Edema Paru", "IV : Syok Kardiogenik (TD < 90 mmHg)"], Bagian: "II. Interpretasi"),
            new("skor_killip", "Skor Killip", 3, Otomatis: true),
            new("deviasi_st", "ST Deviation", Pilihan: ["Tidak Ada Deviasi Signifikan", "ST Elevasi Atau ST Depresi > 1 mm"]),
            new("skor_deviasi_st", "Skor ST Deviation", 3, Otomatis: true),
            new("troponin", "Elevated Troponin", Pilihan: ["Tidak", "Ya"]),
            new("skor_troponin", "Skor Troponin", 3, Otomatis: true),
            new("henti_jantung", "Cardiac Arrest At Admission", Pilihan: ["Tidak", "Ya"]),
            new("skor_henti_jantung", "Skor Henti Jantung", 3, Otomatis: true),
            new("skor", "Total Skor", 3, Otomatis: true),
            new("kategori", "Kategori Risiko", 20, Otomatis: true),
            new("keterangan", "Keterangan", 255, KosongSebagaiNull: false),
        ])
    {
        SatuPerKunjungan = true,
        DaftarLengkap = true,
        Hitung = isi =>
        {
            var usia = Angka(isi, "usia");
            if (isi["usia"].Length == 0 && isi.TryGetValue(FormKlinis.KunciUmur, out var umurText) &&
                int.TryParse(umurText, out var umur))
            {
                usia = umur;
                isi["usia"] = umur.ToString();
            }

            var denyut = Angka(isi, "denyut_jantung");
            var sistolik = Angka(isi, "sistolik");
            var kreatinin = Desimal(isi, "kreatinin");
            var skorUsia = usia < 40 ? 0 : usia < 50 ? 18 : usia < 60 ? 36 : usia < 70 ? 55 : usia < 80 ? 73 : 91;
            var skorDenyut = denyut < 70 ? 0 : denyut < 90 ? 7 : denyut < 110 ? 13 : denyut < 150 ? 23 : denyut < 200 ? 36 : 46;
            var skorSistolik = sistolik < 80 ? 63 : sistolik < 100 ? 58 : sistolik < 120 ? 47 : sistolik < 140 ? 37 : sistolik < 160 ? 26 : sistolik < 200 ? 11 : 0;
            var skorKreatinin = kreatinin < 0.4m ? 2 : kreatinin < 0.8m ? 5 : kreatinin < 1.2m ? 8 : kreatinin < 1.6m ? 11 : kreatinin < 2.0m ? 14 : kreatinin < 4.0m ? 23 : 31;
            var skorKillip = Array.IndexOf(new[] {
                "I : Tidak Ada Ronkhi Di Paru", "II : Ronkhi Di Setengah Bawah Paru",
                "III : Ronkhi Hingga Setengah Atas Paru Disertai Edema Paru", "IV : Syok Kardiogenik (TD < 90 mmHg)" }, isi["killip"]) switch
                { 1 => 21, 2 => 43, 3 => 64, _ => 0 };
            var skorSt = isi["deviasi_st"] == "ST Elevasi Atau ST Depresi > 1 mm" ? 30 : 0;
            var skorTroponin = isi["troponin"] == "Ya" ? 15 : 0;
            var skorHenti = isi["henti_jantung"] == "Ya" ? 43 : 0;
            var total = skorUsia + skorDenyut + skorSistolik + skorKreatinin + skorKillip + skorSt + skorTroponin + skorHenti;
            isi["skor_usia"] = skorUsia.ToString();
            isi["skor_denyut_jantung"] = skorDenyut.ToString();
            isi["skor_sistolik"] = skorSistolik.ToString();
            isi["skor_kreatinin"] = skorKreatinin.ToString();
            isi["skor_killip"] = skorKillip.ToString();
            isi["skor_deviasi_st"] = skorSt.ToString();
            isi["skor_troponin"] = skorTroponin.ToString();
            isi["skor_henti_jantung"] = skorHenti.ToString();
            isi["skor"] = total.ToString();
            isi["kategori"] = total < 109 ? "Low Risk" : total <= 140 ? "Intermediate Risk" : "High Risk";
        },
        Periksa = isi =>
        {
            if (!int.TryParse(isi["denyut_jantung"], out var denyut) || denyut < 0 || denyut > 65535 ||
                !int.TryParse(isi["sistolik"], out var sistolik) || sistolik < 0 || sistolik > 65535)
                return "Heart Rate dan SBP harus berupa bilangan bulat positif.";
            if (!decimal.TryParse(isi["kreatinin"], System.Globalization.NumberStyles.AllowDecimalPoint,
                    System.Globalization.CultureInfo.InvariantCulture, out var kreatinin) || kreatinin < 0 || kreatinin > 99.99m)
                return "Creatinine harus berupa angka desimal antara 0 dan 99,99.";
            return null;
        },
    };

    public static readonly FormKlinis PenilaianBishop = new(
        "btnPenilaianBISHOPScore", "Penilaian BISHOP Score", "penilaian_bishop_scor",
        "penilaian_bishop_scor", PemilikForm.Dokter,
        [
            new("pembukaan", "Pembukaan (Dilatasi)", Pilihan: ["0 cm (Tertutup)", "1-2 cm", "3-4 cm", ">= 5 cm"], Bagian: "I. Penilaian"),
            new("skor_pembukaan", "Skor Pembukaan", 1, Otomatis: true),
            new("pendataran", "Pendataran (Effacement)", Pilihan: ["0-30 %", "40-50 %", "60-70 %", ">= 80 %"]),
            new("skor_pendataran", "Skor Pendataran", 1, Otomatis: true),
            new("station", "Station", Pilihan: ["-3", "-2", "-1 Atau 0", "+1 Atau +2"]),
            new("skor_station", "Skor Station", 1, Otomatis: true),
            new("konsistensi", "Konsistensi Serviks", Pilihan: ["Keras", "Sedang", "Lunak"]),
            new("skor_konsistensi", "Skor Konsistensi", 1, Otomatis: true),
            new("posisi", "Posisi Serviks", Pilihan: ["Posterior", "Tengah", "Anterior"]),
            new("skor_posisi", "Skor Posisi", 1, Otomatis: true),
            new("skor", "Total Skor Bishop", 2, Otomatis: true, Bagian: "II. Kategori dan Keterangan"),
            new("kategori", "Kategori Serviks", 20, Otomatis: true),
            new("keterangan", "Keterangan Dokter", 255, KosongSebagaiNull: false),
        ])
    {
        SatuPerKunjungan = true,
        DaftarLengkap = true,
        Hitung = isi =>
        {
            var skorPembukaan = Math.Max(0, Array.IndexOf(new[] { "0 cm (Tertutup)", "1-2 cm", "3-4 cm", ">= 5 cm" }, isi["pembukaan"]));
            var skorPendataran = Math.Max(0, Array.IndexOf(new[] { "0-30 %", "40-50 %", "60-70 %", ">= 80 %" }, isi["pendataran"]));
            var skorStation = Math.Max(0, Array.IndexOf(new[] { "-3", "-2", "-1 Atau 0", "+1 Atau +2" }, isi["station"]));
            var skorKonsistensi = Math.Max(0, Array.IndexOf(new[] { "Keras", "Sedang", "Lunak" }, isi["konsistensi"]));
            var skorPosisi = Math.Max(0, Array.IndexOf(new[] { "Posterior", "Tengah", "Anterior" }, isi["posisi"]));
            var total = skorPembukaan + skorPendataran + skorStation + skorKonsistensi + skorPosisi;
            isi["skor_pembukaan"] = skorPembukaan.ToString();
            isi["skor_pendataran"] = skorPendataran.ToString();
            isi["skor_station"] = skorStation.ToString();
            isi["skor_konsistensi"] = skorKonsistensi.ToString();
            isi["skor_posisi"] = skorPosisi.ToString();
            isi["skor"] = total.ToString();
            isi["kategori"] = total < 6 ? "Belum Matang" : total < 8 ? "Menengah" : "Matang";
        },
    };

    public static readonly FormKlinis PenilaianKorbanKekerasan = new(
        "btnPenilaianKorbanKekerasan", "Pengkajian Korban Kekerasan", "penilaian_korban_kekerasan",
        "penilaian_korban_kekerasan", PemilikForm.Pegawai,
        [
            new("informasi", "Anamnesis", Pilihan: ["Autoanamnesis", "Alloanamnesis"], Bagian: "I. Identitas dan Kondisi Sosial"),
            new("hubungan_dengan_pasien", "Hubungan dengan Pasien", 30),
            new("jumlah_saudara", "Jumlah Saudara", 2),
            new("kondisi_keluaga", "Kondisi Keluarga Inti", Pilihan: ["Bahagia", "Broken Home"]),
            new("hubungan_orang_terdekat", "Hubungan dengan Orang Terdekat", Pilihan: ["Tidak Ada Masalah", "Ada Masalah"]),
            new("kekerasan_yang_dialami", "Jenis Kekerasan / Penganiayaan yang Dialami", 350, Wajib: true, Bagian: "II. Riwayat Kekerasan"),
            new("tempat_kejadian", "Tempat Kejadian Kekerasan", 40, Wajib: true),
            new("lama_kekerasan", "Lama Mengalami Kekerasan / Penganiayaan", 2, Wajib: true),
            new("periode_kekerasan", "Periode", Pilihan: ["Hari", "Bulan", "Tahun"]),
            new("seberapa_sering_mengalami", "Seberapa Sering Mengalami", 150, Wajib: true),
            new("pemicu_kekerasan", "Waktu Tertentu / Pemicu Kekerasan", 150, Wajib: true),
            new("yang_melakukan_kekerasan", "Yang Melakukan Kekerasan", 50, Wajib: true),
            new("dampak_kekerasan", "Dampak pada Korban", 200, Wajib: true),
            new("tanda_tanda_didapatkan", "Tanda-tanda yang Didapatkan", 350, Wajib: true),
            new("memerlukan_pendampingan", "Memerlukan Pendampingan", Pilihan: ["Ya", "Tidak"]),
            new("riwayat_kelainan", "Riwayat Kelainan / Gangguan Jiwa", 50, Bagian: "III. Pemeriksaan Fisik"),
            new("pemeriksaan_kepala", "Kepala", 50),
            new("pemeriksaan_thoraks", "Thoraks", 50),
            new("pemeriksaan_leher", "Leher", 50),
            new("pemeriksaan_abdomen", "Abdomen", 50),
            new("pemeriksaan_genitalia", "Genitalia", 50),
            new("pemeriksaan_ekstrimitas_atas", "Ekstremitas Atas", 50),
            new("pemeriksaan_ekstrimitas_bawah", "Ekstremitas Bawah", 50, KosongSebagaiNull: false),
            new("pemeriksaan_anus", "Anus", 50),
        ])
    {
        SatuPerKunjungan = true,
        DaftarLengkap = true,
        Batas48Jam = false,
        IkutKunciTanggal = false,
        CekWaktuRegistrasi = false,
        KolomPemilikKhusus = "nip",
        Periksa = isi => !sbyte.TryParse(isi["lama_kekerasan"], System.Globalization.NumberStyles.AllowLeadingSign,
            System.Globalization.CultureInfo.InvariantCulture, out _)
                ? "Lama mengalami kekerasan harus berupa bilangan bulat yang muat di kolom tinyint dan maksimal dua karakter."
                : null,
    };

    public static readonly FormKlinis PenilaianFisioterapi = new(
        "btnFisioterapi", "Awal Fisioterapi", "penilaian_fisioterapi",
        "penilaian_fisioterapi", PemilikForm.Pegawai,
        [
            new("informasi", "Informasi didapat dari", Pilihan: ["Autoanamnesis", "Alloanamnesis"], Bagian: "I. Riwayat Kesehatan"),
            new("keluhan_utama", "Keluhan Utama", 150, Wajib: true),
            new("rps", "Riwayat Penyakit Sekarang", 100, Wajib: true),
            new("rpd", "Riwayat Penyakit Dahulu & Penyerta", 100),
            new("td", "Tekanan Darah (mmHg)", 8, WajibUbah: true, Bagian: "II. Pemeriksaan Fisik"),
            new("hr", "Denyut Jantung (x/menit)", 5, WajibUbah: true),
            new("rr", "Frekuensi Napas (x/menit)", 5, WajibUbah: true),
            new("suhu", "Suhu (°C)", 5, WajibUbah: true),
            new("nyeri_tekan", "Nyeri Tekan", 5, WajibUbah: true),
            new("nyeri_gerak", "Nyeri Gerak", 5, WajibUbah: true),
            new("nyeri_diam", "Nyeri Diam", 5, WajibUbah: true),
            new("palpasi", "Palpasi", 50),
            new("luas_gerak_sendi", "Luas Gerak Sendi", 50),
            new("kekuatan_otot", "Kekuatan Otot (MMT)", 50),
            new("statis", "Inspeksi Statis", 50, Bagian: "Inspeksi"),
            new("dinamis", "Inspeksi Dinamis", 50),
            new("kognitif", "Kognitif", 50),
            new("auskultasi", "Auskultasi", 50),
            new("alat_bantu", "Alat Bantu", Pilihan: ["Tidak", "Ya"], Bagian: "III. Kemampuan Fungsional"),
            new("ket_bantu", "Keterangan Alat Bantu", 50),
            new("prothesa", "Prothesa", Pilihan: ["Tidak", "Ya"]),
            new("ket_pro", "Keterangan Prothesa", 50),
            new("deformitas", "Deformitas", Pilihan: ["Tidak", "Ya"]),
            new("ket_deformitas", "Keterangan Deformitas", 50),
            new("resikojatuh", "Risiko Jatuh", Pilihan: ["Tidak", "Ya"]),
            new("ket_resikojatuh", "Keterangan Risiko Jatuh", 50),
            new("adl", "Aktivitas Kehidupan Sehari-hari (ADL)", Pilihan: ["Mandiri", "Dibantu"]),
            new("lainlain_fungsional", "Fungsional Lain", 70),
            new("ket_fisik", "Keterangan Fisik", 2000),
            new("pemeriksaan_musculoskeletal", "Pemeriksaan Musculoskeletal", 200, Bagian: "IV. Pemeriksaan Sistemik Khusus"),
            new("pemeriksaan_neuromuscular", "Pemeriksaan Neuromuscular", 200),
            new("pemeriksaan_cardiopulmonal", "Pemeriksaan Cardiopulmonal", 200),
            new("pemeriksaan_integument", "Pemeriksaan Integument", 200),
            new("pengukuran_musculoskeletal", "Pengukuran Musculoskeletal", 200, Bagian: "V. Pengukuran Khusus"),
            new("pengukuran_neuromuscular", "Pengukuran Neuromuscular", 200),
            new("pengukuran_cardiopulmonal", "Pengukuran Cardiopulmonal", 200),
            new("pengukuran_integument", "Pengukuran Integument", 200),
            new("penunjang", "Pemeriksaan Penunjang", 500, Bagian: "VI. Pemeriksaan Penunjang"),
            new("diagnosis_fisio", "Diagnosis Fisioterapi", 100, Bagian: "VII. Diagnosis Fisioterapi"),
            new("rencana_terapi", "Rencana Intervensi Fisioterapi", 200, Bagian: "VIII. Rencana Intervensi Fisioterapi"),
        ])
    {
        SatuPerKunjungan = true,
        DaftarLengkap = true,
        Batas48Jam = false,
        IkutKunciTanggal = false,
        CekWaktuRegistrasi = false,
        KolomPemilikKhusus = "nip",
    };

    public static readonly FormKlinis PenilaianTambahanBunuhDiri = BuatPenilaianRisikoTambahan(
        "btnPenilaianTambahanBunuhDiri", "Pengkajian Tambahan Risiko Bunuh Diri", "penilaian_tambahan_bunuh_diri",
        "penilaian_tambahan_bunuh_diri",
        [
            ("statik_hidup_sendiri", "statik_skorhidup_sendiri", "Tinggal Hidup Sendiri"),
            ("statik_upaya_suicide", "statik_skorupaya_suicide", "Riwayat Upaya Suicide"),
            ("statik_keluarga_suicide", "statik_skorkeluarga_suicide", "Riwayat Keluarga Suicide"),
            ("statik_diagnosa_gangguan_jiwa", "statik_skordiagnosa_gangguan_jiwa", "Diagnosis Gangguan Jiwa"),
            ("statik_disabilitas_berat", "statik_skordisabilitas_berat", "Penyakit / Disabilitas Berat"),
            ("statik_berpisah", "statik_skorberpisah", "Berpisah / Duda / Cerai"),
            ("statik_kehilangan_kerja", "statik_skorkehilangan_kerja", "Kehilangan Pekerjaan / Tidak Bekerja"),
        ],
        [
            ("dinamis_ide_bunuh_diri", "dinamis_skoride_bunuh_diri", "Mengungkapkan Ide Bunuh Diri"),
            ("dinamis_maksud_suicide", "dinamis_skormaksud_suicide", "Memiliki Rencana atau Maksud Suicide"),
            ("dinamis_stress_berat", "dinamis_skorstress_berat", "Mengungkapkan Stres Berat"),
            ("dinamis_keputusasaan", "dinamis_skorkeputusasaan", "Keputusasaan"),
            ("dinamis_kejadian_signifikan", "dinamis_skorkejadian_signifikan", "Kejadian Signifikan Akhir-akhir Ini"),
            ("dinamis_kehilangan_kontrol", "dinamis_skorkehilangan_kontrol", "Berkurang / Kehilangan Kontrol Diri"),
            ("dinamis_penggunaan_napza", "dinamis_skorpenggunaan_napza", "Penggunaan NAPZA"),
        ]);

    public static readonly FormKlinis PenilaianTambahanMelarikanDiri = BuatPenilaianRisikoTambahan(
        "btnPenilaianTambahanMelarikanDiri", "Pengkajian Tambahan Risiko Melarikan Diri", "penilaian_tambahan_beresiko_melarikan_diri",
        "penilaian_tambahan_beresiko_melarikan_diri",
        [
            ("statik_riwayat_melarikan_diri", "statik_skorriwayat_melarikan_diri", "Riwayat Melarikan Diri"),
            ("statik_riwayat_penolakan_pengobatan", "statik_skorriwayat_penolakan_pengobatan", "Riwayat Penolakan Pengobatan"),
            ("statik_usia_dibawah_35", "statik_skorusia_dibawah_35", "Usia di Bawah 35 Tahun"),
            ("statik_laki_laki", "statik_skorlaki_laki", "Laki-laki"),
            ("statik_diagnosis_skizofrenia", "statik_skordiagnosis_skizofrenia", "Diagnosis Skizofrenia"),
            ("statik_belum_menikah", "statik_skorbelum_menikah", "Belum Menikah"),
            ("statik_riwayat_penggunaan_napza", "statik_skoriwayat_penggunaan_napza", "Riwayat Penggunaan NAPZA"),
            ("statik_diagnosis_gangguan_kepribadian", "statik_skordiagnosis_gangguan_kepribadian", "Diagnosis Gangguan Kepribadian"),
            ("statik_riwayat_kriminal", "statik_skorriwayat_kriminal", "Riwayat Kriminal"),
        ],
        [
            ("dinamis_anti_treatment", "dinamis_skoranti_treatment", "Anti Treatment / Insight Jelek"),
            ("dinamis_penggunaan_napza", "dinamis_skorpenggunaan_napza", "Penggunaan NAPZA"),
            ("dinamis_kebosanan", "dinamis_skorkebosanan", "Kebosanan"),
            ("dinamis_perintah_halusinasi", "dinamis_skorperintah_halusinasi", "Perintah Halusinasi Melarikan Diri"),
            ("dinamis_hilangnya_kontrol_diri", "dinamis_skorhilangnya_kontrol_diri", "Berkurang / Kehilangan Kontrol Diri"),
            ("dinamis_seksual_tidak_wajar", "dinamis_skorseksual_tidak_wajar", "Perilaku Seksual Tidak Wajar"),
            ("dinamis_kemarahan_frustasi", "dinamis_skorkemarahan_frustasi", "Kemarahan / Frustasi"),
            ("dinamis_ketakutan_perawatan", "dinamis_skorketakutan_perawatan", "Ketakutan Perawatan"),
        ]);

    public static readonly FormKlinis PenilaianTambahanPerilakuKekerasan = BuatPenilaianRisikoTambahan(
        "btnPenilaianTambahanPerilakuKekerasan", "Pengkajian Tambahan Risiko Perilaku Kekerasan", "penilaian_tambahan_perilaku_kekerasan",
        "penilaian_tambahan_perilaku_kekerasan",
        [
            ("statik_insiden_kekerasan_baru_ini", "statik_skorinsiden_kekerasan_baru_ini", "Insiden Kekerasan Baru-baru Ini"),
            ("statik_riwayat_penggunaan_senjata", "statik_skorriwayat_penggunaan_senjata", "Riwayat Penggunaan Senjata"),
            ("statik_laki_laki", "statik_skorlaki_laki", "Laki-laki"),
            ("statik_usia_dibawah_35", "statik_skorusia_dibawah_35", "Usia di Bawah 35 Tahun"),
            ("statik_riwayat_kriminal", "statik_skorriwayat_kriminal", "Riwayat Kriminal"),
            ("statik_ide_kekerasan", "statik_skoride_kekerasan", "Ide Kekerasan"),
            ("statik_kekerasan_anak_anak", "statik_skorkekerasan_anak_anak", "Riwayat Kekerasan Masa Kanak-kanak"),
            ("statik_peran_dalam_hidup", "statik_skorperan_dalam_hidup", "Kurangnya Peran dalam Hidup"),
            ("statik_penggunaan_napza", "statik_skorpenggunaan_napza", "Riwayat Penggunaan NAPZA"),
        ],
        [
            ("dinamis_ide_melukai_orang_lain", "dinamis_skoride_melukai_orang_lain", "Mengekspresikan Ide Melukai Orang Lain"),
            ("dinamis_akses_kekerasan", "dinamis_skorakses_kekerasan", "Akses Melakukan Tindakan Kekerasan"),
            ("dinamis_ide_paranoid", "dinamis_skoride_paranoid", "Ide Paranoid atau Lainnya"),
            ("dinamis_perintah_halusinasi", "dinamis_skorperintah_halusinasi", "Perintah Halusinasi untuk Kekerasan"),
            ("dinamis_frustasi_agitasi", "dinamis_skorfrustasi_agitasi", "Frustasi / Agitasi"),
            ("dinamis_kesenangan_kekerasan", "dinamis_skorkesenangan_kekerasan", "Kesenangan Ide / Tindakan Kekerasan"),
            ("dinamis_seksual_tidak_wajar", "dinamis_skorseksual_tidak_wajar", "Perilaku Seksual Tidak Wajar"),
            ("dinamis_hilangnya_kontrol_diri", "dinamis_skorhilangnya_kontrol_diri", "Berkurang / Hilangnya Kontrol Diri"),
            ("dinamis_pengguaan_napza", "dinamis_skorpengguaan_napza", "Penggunaan NAPZA"),
        ]);

    public static readonly FormKlinis ChecklistPemberianFibrinolitik = new(
        "btnChecklistPemberianFibrinolitik", "Check List Pemberian Fibrinolitik", "checklist_pemberian_fibrinolitik",
        "checklist_pemberian_fibrinolitik", PemilikForm.Petugas, IsianChecklistFibrinolitik())
    {
        SatuPerKunjungan = true,
        DaftarLengkap = true,
        Usul = isi =>
        {
            var aman = Enumerable.Range(1, 10).All(i => isi[$"kontra_indikasi{i}"] == "Tidak") &&
                Enumerable.Range(1, 5).All(i => isi[$"risiko_tinggi{i}"] == "Tidak");
            return new Dictionary<string, string>
            {
                ["kesimpulan"] = aman
                    ? "Aman untuk diberikan streptokinase."
                    : "Tidak aman untuk diberikan streptokinase."
            };
        },
    };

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

    public static readonly FormKlinis AsuhanGizi = new(
        "btnAsuhanGizi", "Asuhan Gizi", "asuhan_gizi", "asuhan_gizi", PemilikForm.Petugas,
        [
            new("antropometri_bb", "Berat Badan (kg)", 5, Wajib: true, Bagian: "Antropometri"),
            new("antropometri_tb", "Tinggi Badan (cm)", 5, Wajib: true),
            new("antropometri_imt", "IMT (kg/m²)", 5, Wajib: true, Otomatis: true),
            new("antropometri_lla", "Lingkar Lengan Atas (cm)", 5, Wajib: true),
            new("antropometri_tl", "Tinggi Lutut (cm)", 5, Wajib: true),
            new("antropometri_ulna", "Panjang ULNA (cm)", 5, Wajib: true),
            new("antropometri_bbideal", "Berat Badan Ideal (kg)", 5, Wajib: true),
            new("antropometri_bbperu", "BB/U (%)", 5, Wajib: true),
            new("antropometri_tbperu", "TB/U (%)", 5, Wajib: true),
            new("antropometri_bbpertb", "BB/TB (%)", 5, Wajib: true),
            new("antropometri_llaperu", "LiLA/U (%)", 5, Wajib: true),
            new("biokimia", "Biokimia", 1000, Wajib: true, Bagian: "Pemeriksaan dan Riwayat Gizi"),
            new("fisik_klinis", "Fisik/Klinis", 2000, Wajib: true),
            new("alergi_telur", "Alergi Telur", Pilihan: ["Tidak", "Ya"], Awal: "Tidak"),
            new("alergi_susu_sapi", "Alergi Susu Sapi", Pilihan: ["Tidak", "Ya"], Awal: "Tidak"),
            new("alergi_kacang", "Alergi Kacang", Pilihan: ["Tidak", "Ya"], Awal: "Tidak"),
            new("alergi_gluten", "Alergi Gluten", Pilihan: ["Tidak", "Ya"], Awal: "Tidak"),
            new("alergi_udang", "Alergi Udang", Pilihan: ["Tidak", "Ya"], Awal: "Tidak"),
            new("alergi_ikan", "Alergi Ikan", Pilihan: ["Tidak", "Ya"], Awal: "Tidak"),
            new("alergi_hazelnut", "Alergi Hazelnut/Almond", Pilihan: ["Tidak", "Ya"], Awal: "Tidak"),
            new("pola_makan", "Pola Makan", 2000, Wajib: true, Bagian: "Riwayat Gizi"),
            new("riwayat_personal", "Riwayat Personal", 1000, Wajib: true),
            new("diagnosis", "Diagnosis Gizi", 2000, Wajib: true, Bagian: "Rencana Asuhan Gizi"),
            new("intervensi_gizi", "Intervensi Gizi", 2000, Wajib: true),
            new("monitoring_evaluasi", "Monitoring & Evaluasi", 1000, Wajib: true),
        ])
    {
        TanggalSaja = true,
        DaftarLengkap = true,
        Batas48Jam = false,
        IkutKunciTanggal = true,
        CekWaktuRegistrasi = false,
        Hitung = isi =>
        {
            var bb = Desimal(isi, "antropometri_bb");
            var tb = Desimal(isi, "antropometri_tb");
            if (isi["antropometri_bb"].Length > 0 && isi["antropometri_tb"].Length > 0)
            {
                isi["antropometri_imt"] = tb == 0 ? "" : Math.Round(bb / (tb / 100m * (tb / 100m)), 1, MidpointRounding.AwayFromZero)
                    .ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                if (isi.TryGetValue(FormKlinis.KunciSatuanUmur, out var satuan) && satuan == "Bl")
                {
                    var umur = isi.TryGetValue(FormKlinis.KunciUmur, out var teksUmur) && int.TryParse(teksUmur, out var bulan) ? bulan : 0;
                    isi["antropometri_bbperu"] = umur == 0 ? "" : Math.Round(bb / umur, 1, MidpointRounding.AwayFromZero)
                        .ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                    isi["antropometri_tbperu"] = umur == 0 ? "" : Math.Round(tb / umur, 1, MidpointRounding.AwayFromZero)
                        .ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                }
            }
        },
    };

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

    public static readonly FormKlinis Hemodialisa = new(
        "btnHemodialisa", "Hemodialisa", "hemodialisa", "hemodialisa", PemilikForm.Dokter,
        [
            new("lama", "Durasi Instruksi (jam)", 5, Wajib: true, Bagian: "Instruksi Hemodialisa"),
            new("akses", "Akses", 30, Wajib: true),
            new("dialist", "Dialist", 30, Wajib: true),
            new("transfusi", "Transfusi", 5, Wajib: true),
            new("penarikan", "Penarikan Cairan (mL)", 5, Wajib: true),
            new("qb", "QB", 5, Wajib: true),
            new("qd", "QD", 5, Wajib: true),
            new("ureum", "Ureum", 10, Wajib: true, Bagian: "Hasil Laboratorium"),
            new("hb", "Hemoglobin", 10, Wajib: true),
            new("hbsag", "HBsAg", 10, Wajib: true),
            new("creatinin", "Kreatinin", 10, Wajib: true),
            new("hiv", "HIV", 10, Wajib: true),
            new("hcv", "HCV", 10, Wajib: true),
            new("lain", "Lain-lain", 200, Wajib: true, Bagian: "Catatan dan Diagnosis"),
            new("kd_penyakit", "Diagnosis (ICD-10)", 15, Wajib: true,
                LookupSql: "SELECT kd_penyakit AS kode,nm_penyakit AS nama FROM penyakit ORDER BY kd_penyakit"),
        ]) { DaftarLengkap = true };

    public static readonly FormKlinis ChecklistKesiapanAnestesi = new(
        "btnChecklistKesiapanAnestesi", "Check List Kesiapan Anestesi", "checklist_kesiapan_anestesi",
        "checklist_kesiapan_anestesi", PemilikForm.Petugas, IsianChecklistKesiapanAnestesi())
    { DaftarLengkap = true };

    public static readonly FormKlinis SkorAldrettePascaAnestesi = new(
        "btnSkorAldrettePascaAnestesi", "Skor Aldrette Pasca Anestesi", "skor_aldrette_pasca_anestesi",
        "skor_aldrette_pasca_anestesi", PemilikForm.Petugas, IsianAldrette())
    {
        DaftarLengkap = true,
        Kelompok = FormKlinisKatalog.Operasi,
        Hitung = isi =>
        {
            var total = 0;
            for (var i = 0; i < SkalaAldrette.Length; i++)
            {
                var n = i + 1;
                var nilai = Array.IndexOf(SkalaAldrette[i], isi[$"penilaian_skala{n}"]);
                nilai = Math.Max(0, nilai);
                isi[$"penilaian_nilai{n}"] = nilai.ToString();
                total += nilai;
            }
            isi["penilaian_totalnilai"] = total.ToString();
        },
        Keterangan = isi => int.TryParse(isi.GetValueOrDefault("penilaian_totalnilai"), out var total)
            ? total >= 8
                ? "Pasien Bisa Dipindahkan Ke Ruangan Perawatan Bila Skor Minimal 8"
                : "Pasien Tidak Dapat Dipindahkan Ke Ruangan Perawatan, Karena Kondisi Yang Lemah"
            : "",
    };

    public static readonly FormKlinis SkorStewardPascaAnestesi = new(
        "btnSkorStewardPascaAnestesi", "Skor Steward Pasca Anestesi", "skor_steward_pasca_anestesi",
        "skor_steward_pasca_anestesi", PemilikForm.Petugas, IsianSteward())
    {
        DaftarLengkap = true,
        Kelompok = FormKlinisKatalog.Operasi,
        Hitung = isi =>
        {
            var total = 0;
            for (var i = 0; i < SkalaSteward.Length; i++)
            {
                var n = i + 1;
                var nilai = Array.IndexOf(SkalaSteward[i], isi[$"penilaian_skala{n}"]);
                nilai = Math.Max(0, nilai);
                isi[$"penilaian_nilai{n}"] = nilai.ToString();
                total += nilai;
            }
            isi["penilaian_totalnilai"] = total.ToString();
        },
        Keterangan = isi => int.TryParse(isi.GetValueOrDefault("penilaian_totalnilai"), out var total)
            ? total >= 5
                ? "Pasien Bisa Dipindahkan Ke Ruangan Perawatan Bila Skor >= 5"
                : "Pasien Tidak Dapat Dipindahkan Ke Ruangan Perawatan, Karena Kondisi Yang Lemah"
            : "",
    };

    public static readonly FormKlinis SkorBromagePascaAnestesi = new(
        "btnSkorBromagePascaAnestesi", "Skor Bromage Pasca Anestesi", "skor_bromage_pasca_anestesi",
        "skor_bromage_pasca_anestesi", PemilikForm.Petugas, IsianBromage())
    {
        DaftarLengkap = true,
        Kelompok = FormKlinisKatalog.Operasi,
        Hitung = isi =>
        {
            var nilai = Array.IndexOf(SkalaBromage, isi["penilaian_skala1"]);
            isi["penilaian_nilai1"] = Math.Max(0, nilai).ToString();
        },
        Keterangan = isi => int.TryParse(isi.GetValueOrDefault("penilaian_nilai1"), out var nilai)
            ? nilai <= 2
                ? "Pasien Bisa Dipindahkan Dari Ruang Pemulihan Bila Nilai <= 2"
                : "Pasien Tidak Dapat Dipindahkan Ke Ruangan Perawatan, Karena Kondisi Yang Lemah"
            : "",
    };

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

    public static readonly FormKlinis PenilaianPreAnestesi = new(
        "btnPenilaianPreAnastesi", "Pengkajian Pre Anestesi", "penilaian_pre_anestesi",
        "penilaian_pre_anestesi", PemilikForm.Dokter,
        [
            new("tanggal_operasi", "Tanggal Operasi", 19, Bagian: "Rencana Operasi", TanggalJam: true),
            new("diagnosa", "Diagnosis", 100, Wajib: true),
            new("rencana_tindakan", "Rencana Tindakan", 100, Wajib: true),
            new("tb", "Tinggi Badan (cm)", 5, Bagian: "Tanda Vital"),
            new("bb", "Berat Badan (kg)", 5),
            new("td", "Tekanan Darah (mmHg)", 8),
            new("io2", "FiO2", 5),
            new("nadi", "Nadi (x/menit)", 5),
            new("pernapasan", "Pernapasan (x/menit)", 5),
            new("suhu", "Suhu (°C)", 5),
            new("fisik_cardiovasculer", "Kardiovaskular", 100, Bagian: "Pemeriksaan Fisik"),
            new("fisik_paru", "Paru", 100),
            new("fisik_abdomen", "Abdomen", 100),
            new("fisik_extrimitas", "Ekstremitas", 100),
            new("fisik_endokrin", "Endokrin", 100),
            new("fisik_ginjal", "Ginjal", 100),
            new("fisik_obatobatan", "Obat-obatan", 100),
            new("fisik_laborat", "Laboratorium", 100),
            new("fisik_penunjang", "Pemeriksaan Penunjang", 100),
            new("riwayat_penyakit_alergiobat", "Alergi Obat", 50, Bagian: "Riwayat Penyakit"),
            new("riwayat_penyakit_alergilainnya", "Alergi Lainnya", 50),
            new("riwayat_penyakit_terapi", "Terapi yang Sedang Dijalani", 100),
            new("riwayat_kebiasaan_merokok", "Merokok", Pilihan: ["Tidak", "Ya"], Bagian: "Riwayat Kebiasaan"),
            new("riwayat_kebiasaan_ket_merokok", "Jumlah Rokok", 5),
            new("riwayat_kebiasaan_alkohol", "Konsumsi Alkohol", Pilihan: ["Tidak", "Ya"]),
            new("riwayat_kebiasaan_ket_alkohol", "Jumlah Alkohol", 5),
            new("riwayat_kebiasaan_obat", "Konsumsi Obat", Pilihan: ["-", "Obat Obatan", "Vitamin", "Jamu Jamuan"]),
            new("riwayat_kebiasaan_ket_obat", "Keterangan Obat", 100),
            new("riwayat_medis_cardiovasculer", "Riwayat Kardiovaskular", 100, Bagian: "Riwayat Medis"),
            new("riwayat_medis_respiratory", "Riwayat Respirasi", 100),
            new("riwayat_medis_endocrine", "Riwayat Endokrin", 100),
            new("riwayat_medis_lainnya", "Riwayat Medis Lainnya", 100),
            new("asa", "Klasifikasi ASA", Pilihan: ["1", "2", "3", "4", "5", "E", "2E", "3E", "4E", "5E"]),
            new("puasa", "Mulai Puasa", 19, Bagian: "Rencana Anestesi", TanggalJam: true),
            new("rencana_anestesi", "Rencana Anestesi", Pilihan: ["GA", "RA Spinal", "RA Epidural", "RA Combined", "Blok Syaraf"]),
            new("rencana_perawatan", "Rencana Perawatan", 40),
            new("catatan_khusus", "Catatan Khusus", 100),
        ])
    {
        Kelompok = FormKlinisKatalog.Operasi,
        KolomCekWaktuRegistrasi = ["tanggal_operasi"],
        KolomBatas48Jam = ["tanggal_operasi"],
    };

    public static readonly FormKlinis CatatanAnestesiSedasi = new(
        "btnCatatanAnastesiSedasi", "Catatan Anestesi-Sedasi", "catatan_anestesi_sedasi",
        "catatan_anestesi_sedasi", PemilikForm.Dokter, IsianCatatanAnestesiSedasi())
    {
        KolomPemilikKhusus = "kd_dokter_anestesi",
        DaftarLengkap = true,
        Kelompok = FormKlinisKatalog.Operasi,
    };

    public static readonly FormKlinis SignInSebelumAnestesi = new(
        "btnSignInSebelumAnestesi", "Sign-In Sebelum Anestesi", "signin_sebelum_anestesi",
        "signin_sebelum_anestesi", PemilikForm.Petugas, IsianSignInSebelumAnestesi())
    {
        KolomPemilikKhusus = "nip_perawat_ok",
        KolomPemilikKedua = "kd_dokter_anestesi",
        JenisPemilikKedua = PemilikForm.Dokter,
        Batas48Jam = false,
        CekWaktuRegistrasi = false,
        IkutKunciTanggal = false,
        Kelompok = FormKlinisKatalog.Operasi,
    };

    public static readonly FormKlinis TimeOutSebelumInsisi = new(
        "btnTimeOutSebelumInsisi", "Time-Out Sebelum Insisi", "timeout_sebelum_insisi",
        "timeout_sebelum_insisi", PemilikForm.Petugas,
        [
            new("sncn", "SN/CN", 25, Wajib: true, Bagian: "Identitas dan Tim Operasi"),
            new("tindakan", "Tindakan", 50, Wajib: true),
            new("kd_dokter_bedah", "Dokter Bedah", 20, Wajib: true,
                LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("kd_dokter_anestesi", "Dokter Anestesi", 20, Wajib: true,
                LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("verbal_identitas", "Konfirmasi Verbal Identitas", Pilihan: ["Ya", "Tidak"], Bagian: "Verifikasi Operasi"),
            new("verbal_tindakan", "Konfirmasi Verbal Tindakan", Pilihan: ["Ya", "Tidak"]),
            new("verbal_area_insisi", "Konfirmasi Verbal Area Insisi", Pilihan: ["Ya", "Tidak"]),
            new("penandaan_area_operasi", "Penandaan Area Operasi", Pilihan: ["Ada", "Tidak Ada", "Tidak Diperlukan"]),
            new("lama_operasi", "Perkiraan Lama Operasi", 10),
            new("penayangan_radiologi", "Penayangan Radiologi", Pilihan: ["Ditayangkan", "Benar", "Tidak Diperlukan"], Bagian: "Pemeriksaan Penunjang"),
            new("penayangan_ctscan", "Penayangan CT Scan", Pilihan: ["Ditayangkan", "Benar", "Tidak Diperlukan"]),
            new("penayangan_mri", "Penayangan MRI", Pilihan: ["Ditayangkan", "Benar", "Tidak Diperlukan"]),
            new("antibiotik_profilaks", "Pemberian Antibiotik Profilaksis", Pilihan: ["Ya", "Tidak"], Bagian: "Persiapan dan Antisipasi"),
            new("nama_antibiotik", "Nama Antibiotik", 50),
            new("jam_pemberian", "Jam Pemberian Antibiotik", 10),
            new("antisipasi_kehilangan_darah", "Antisipasi Kehilangan Darah", 50),
            new("hal_khusus", "Ada Hal Khusus", Pilihan: ["Ada", "Tidak Ada"]),
            new("hal_khusus_diperhatikan", "Hal Khusus yang Perlu Diperhatikan", 100),
            new("tanggal_steril", "Tanggal Sterilisasi", Tanggal: true),
            new("petujuk_sterilisasi", "Petunjuk Sterilisasi", Pilihan: ["Ya", "Tidak"]),
            new("verifikasi_preoperatif", "Verifikasi Preoperatif", Pilihan: ["Ya", "Tidak"]),
        ])
    {
        KolomPemilikKhusus = "nip_perawat_ok",
        KolomPemilikKedua = "kd_dokter_anestesi",
        JenisPemilikKedua = PemilikForm.Dokter,
        Batas48Jam = false,
        CekWaktuRegistrasi = false,
        IkutKunciTanggal = false,
        Kelompok = FormKlinisKatalog.Operasi,
    };

    public static readonly FormKlinis SignOutSebelumMenutupLuka = new(
        "btnSignOutSebelumMenutupLuka", "Sign-Out Sebelum Menutup Luka", "signout_sebelum_menutup_luka",
        "signout_sebelum_menutup_luka", PemilikForm.Petugas,
        [
            new("sncn", "SN/CN", 25, Wajib: true, Bagian: "Identitas dan Tim Operasi"),
            new("tindakan", "Tindakan", 50, Wajib: true),
            new("kd_dokter_bedah", "Dokter Bedah", 20, Wajib: true,
                LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("kd_dokter_anestesi", "Dokter Anestesi", 20, Wajib: true,
                LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("verbal_tindakan", "Konfirmasi Verbal Tindakan", Pilihan: ["Ya", "Tidak"], Bagian: "Verifikasi Penutupan Luka"),
            new("verbal_kelengkapan_kasa", "Konfirmasi Verbal Kelengkapan Kasa", Pilihan: ["Ya", "Tidak"]),
            new("verbal_instrumen", "Konfirmasi Verbal Instrumen", Pilihan: ["Ya", "Tidak"]),
            new("verbal_alat_tajam", "Konfirmasi Verbal Alat Tajam", Pilihan: ["Ya", "Tidak"]),
            new("kelengkapan_specimen_label", "Kelengkapan Label Spesimen", Pilihan: ["Lengkap", "Tidak Lengkap", "Tidak Ada Pemeriksaan Spesimen"]),
            new("kelengkapan_specimen_formulir", "Kelengkapan Formulir Spesimen", Pilihan: ["Lengkap", "Tidak Lengkap", "Tidak Ada Pemeriksaan Spesimen"]),
            new("peninjauan_kegiatan_dokter_bedah", "Peninjauan oleh Dokter Bedah", Pilihan: ["Ya", "Tidak"], Bagian: "Peninjauan dan Pemulihan"),
            new("peninjauan_kegiatan_dokter_anestesi", "Peninjauan oleh Dokter Anestesi", Pilihan: ["Ya", "Tidak"]),
            new("peninjauan_kegiatan_perawat_kamar_ok", "Peninjauan oleh Perawat Kamar OK", Pilihan: ["Ya", "Tidak"]),
            new("perhatian_utama_fase_pemulihan", "Perhatian Utama Fase Pemulihan", 100),
        ])
    {
        KolomPemilikKhusus = "nip_perawat_ok",
        KolomPemilikKedua = "kd_dokter_anestesi",
        JenisPemilikKedua = PemilikForm.Dokter,
        KolomPemilikKetiga = "kd_dokter_bedah",
        Batas48Jam = false,
        CekWaktuRegistrasi = false,
        IkutKunciTanggal = false,
        Kelompok = FormKlinisKatalog.Operasi,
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

    public static readonly FormKlinis ChecklistPostOperasi = new(
        "btnChecklistPostOperasi", "Check List Post Operasi", "checklist_post_operasi",
        "checklist_post_operasi", PemilikForm.Petugas,
        [
            new("sncn", "SN/CN", 25, Wajib: true),
            new("tindakan", "Tindakan", 50, Wajib: true),
            new("kd_dokter_bedah", "Dokter Bedah", 20, Wajib: true, LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("kd_dokter_anestesi", "Dokter Anestesi", 20, Wajib: true, LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("keadaan_umum", "Keadaan Umum", Pilihan: ["Sadar", "Tidur", "Terintubasi"]),
            new("pemeriksaan_penunjang_rontgen", "Rontgen", Pilihan: ["Ada", "Tidak Ada"], Bagian: "Pemeriksaan Penunjang"),
            new("keterangan_pemeriksaan_penunjang_rontgen", "Keterangan Rontgen", 20),
            new("pemeriksaan_penunjang_ekg", "EKG", Pilihan: ["Ada", "Tidak Ada"]),
            new("keterangan_pemeriksaan_penunjang_ekg", "Keterangan EKG", 20),
            new("pemeriksaan_penunjang_usg", "USG", Pilihan: ["Ada", "Tidak Ada"]),
            new("keterangan_pemeriksaan_penunjang_usg", "Keterangan USG", 20),
            new("pemeriksaan_penunjang_ctscan", "CT Scan", Pilihan: ["Ada", "Tidak Ada"]),
            new("keterangan_pemeriksaan_penunjang_ctscan", "Keterangan CT Scan", 20),
            new("pemeriksaan_penunjang_mri", "MRI", Pilihan: ["Ada", "Tidak Ada"]),
            new("keterangan_pemeriksaan_penunjang_mri", "Keterangan MRI", 20),
            new("jenis_cairan_infus", "Jenis Cairan Infus", 40),
            new("kateter_urine", "Kateter Urine", Pilihan: ["Ada", "Tidak Ada"]),
            new("tanggal_pemasangan_kateter", "Pemasangan Kateter (yyyy-MM-dd HH:mm:ss)", 19, TanggalJam: true),
            new("warna_kateter", "Warna Kateter", Pilihan: ["Jernih", "Keruh", "-"]),
            new("jumlah_kateter", "Jumlah Kateter", 4),
            new("area_luka_operasi", "Area Luka Operasi", 120),
            new("drain", "Drain", Pilihan: ["Ada", "Tidak Ada"]),
            new("jumlah_drain", "Jumlah Drain", 2),
            new("letak_drain", "Letak Drain", 40),
            new("warna_drain", "Warna Drain", 30),
            new("jaringan_pa", "Jaringan PA", Pilihan: ["Ada", "Tidak Ada"]),
            new("nip_perawat_anestesi", "Perawat Anestesi", 20, Wajib: true, LookupSql: "SELECT nip AS kode,nama FROM petugas ORDER BY nama", Bagian: "Petugas"),
        ])
    {
        KolomPemilikKhusus = "nip_perawat_ok", KolomPemilikKedua = "nip_perawat_anestesi", Kelompok = FormKlinisKatalog.Operasi, DaftarLengkap = true,
        Periksa = isi => isi.GetValueOrDefault("kateter_urine") == "Ada" && string.IsNullOrWhiteSpace(isi.GetValueOrDefault("tanggal_pemasangan_kateter"))
            ? "Isi tanggal dan jam pemasangan kateter." : null,
    };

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

    public static readonly FormKlinis DokumentasiTindakanEswl = new(
        "btnDokumentasiTindakanESWL", "Dokumentasi Tindakan ESWL", "hasil_tindakan_eswl",
        "hasil_tindakan_eswl", PemilikForm.Dokter,
        [
            new("selesai", "Waktu Selesai", 19, Wajib: true, TanggalJam: true),
            new("nip", "Asisten / Perawat", 20, Wajib: true,
                LookupSql: "SELECT nip AS kode,nama FROM petugas ORDER BY nama"),
            new("diagnosa", "Diagnosis", 50, Wajib: true),
            new("tindakan", "Tindakan", 50, Wajib: true),
            new("obat_analgesik", "Obat Analgesik / Anestesi", 150, Bagian: "Obat"),
            new("obat_lain", "Obat Lain", 150),
            new("uraian_tindakan", "Uraian Tindakan", 300, Wajib: true, Bagian: "Dokumentasi ESWL"),
            new("uraian_tindakan_focus", "Fokus", 50),
            new("uraian_tindakan_rate", "Rate", 50),
            new("uraian_tindakan_power", "Power", 50),
            new("uraian_tindakan_shock", "Shock", 50),
            new("diintegrasi", "Diintegrasi", 50),
            new("kekurangan", "Kekurangan", 50),
            new("anjungan", "Anjungan", 50),
        ])
    {
        KolomTanggal = "mulai",
        Batas48Jam = false,
        KolomBatas48Jam = ["selesai"],
        IkutKunciTanggal = false,
        Kelompok = FormKlinisKatalog.Observasi,
    };

    public static readonly FormKlinis CatatanPersalinan = new(
        "btnCatatanPersalinan", "Catatan Persalinan", "catatan_persalinan",
        "catatan_persalinan", PemilikForm.Petugas,
        [
            new("selesai", "Waktu Selesai Persalinan", 19, Wajib: true, Bagian: "Persalinan", TanggalJam: true),
            new("kd_dokter", "Dokter Penanggung Jawab", 20, Wajib: true,
                LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
            new("catatan", "Catatan Persalinan", 2000, Wajib: true),
            new("waktu_persalinan_kala_1", "Waktu Kala I", 5),
            new("waktu_persalinan_kala_2", "Waktu Kala II", 5),
            new("waktu_persalinan_kala_3", "Waktu Kala III", 5),
            new("waktu_persalinan_jumlah", "Jumlah Waktu Persalinan", 5),
            new("perineum", "Perineum", Pilihan: ["Utuh", "Rupture", "Episiotomi"], Bagian: "Perineum dan Jahitan"),
            new("jahitan_luar_1", "Jahitan Luar 1", 5),
            new("jahitan_luar_2", "Jahitan Luar 2", 5),
            new("jahitan_dalam_1", "Jahitan Dalam 1", 5),
            new("jahitan_dalam_2", "Jahitan Dalam 2", 5),
            new("anak", "Jenis Kelamin Bayi", Pilihan: ["Laki-laki", "Perempuan"], Bagian: "Bayi dan Plasenta"),
            new("status_lahir", "Status Lahir", Pilihan: ["Hidup", "Mati"]),
            new("apgar_score", "Skor Apgar", 20),
            new("bb", "Berat Badan Bayi", 5),
            new("pb", "Panjang Badan Bayi", 5),
            new("kelainan", "Kelainan", 100),
            new("ketuban", "Ketuban", 20),
            new("placenta", "Plasenta", 20),
            new("ukuran", "Ukuran Plasenta", 5),
            new("tali_pusat", "Panjang Tali Pusat", 5),
            new("insertio", "Insersio Tali Pusat", 20),
            new("darah_keluar_kala_1", "Darah Keluar Kala I", 5, Bagian: "Perdarahan dan Kondisi Ibu"),
            new("darah_keluar_kala_2", "Darah Keluar Kala II", 5),
            new("darah_keluar_kala_3", "Darah Keluar Kala III", 5),
            new("darah_keluar_kala_4", "Darah Keluar Kala IV", 5),
            new("darah_keluar_jumlah", "Jumlah Darah Keluar", 5),
            new("kondisi_umum", "Kondisi Umum", 100),
            new("td", "Tekanan Darah", 8),
            new("nadi", "Nadi", 5),
            new("rr", "Frekuensi Napas", 5),
            new("suhu", "Suhu", 5),
            new("kontraksi_uterus", "Kontraksi Uterus", 100),
            new("ppv", "Perdarahan per Vaginam", 100),
            new("pengobatan", "Pengobatan", 600, Wajib: true),
        ])
    {
        KolomTanggal = "mulai",
        SatuPerKunjungan = true,
        IkutKunciTanggal = false,
        Kelompok = FormKlinisKatalog.Observasi,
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

    private const string DaftarPetugas = "SELECT nip AS kode,nama AS nama FROM petugas ORDER BY nama";

    public static readonly FormKlinis LaporanReaksiTransfusi = new(
        "btnLaporanReaksiTranfusi", "Laporan Reaksi Transfusi", "laporan_reaksi_transfusi",
        "laporan_reaksi_transfusi", PemilikForm.Petugas,
        [
            new("diagnosis_klinis", "Diagnosis Klinis", 255),
            new("indikasi_transfusi", "Indikasi Transfusi", 255),
            new("komponen_darah", "Komponen Darah", Pilihan: ["WB", "PRC", "WRC", "TC", "WE", "Lainnya"]),
            new("komponen_lainnya", "Komponen Darah Lainnya", 50),
            new("volume_cc", "Volume (cc)", 4),
            new("nokantong", "No. Kantong", 25),
            new("jenis_reaksi", "Jenis Reaksi Transfusi", 500, Wajib: true),
            new("penanganan", "Penanganan Setelah Reaksi", 500, Wajib: true),
            new("kd_dokter", "Dokter Penanggung Jawab", 20, Wajib: true,
                LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter"),
        ])
    {
        Periksa = isi => isi["komponen_darah"] == "Lainnya" && isi["komponen_lainnya"].Length == 0
                ? "Komponen Darah Lainnya wajib diisi."
                : isi["volume_cc"].Any(c => !char.IsAsciiDigit(c)) ? "Volume hanya boleh angka." : null,
        Kelompok = FormKlinisKatalog.Pengkajian,
    };

    private static readonly string[] KeadaanUmum = ["Compos Mentis", "Gelisah", "Delirium", "Koma"];

    public static readonly FormKlinis TransferPasienAntarRuang = new(
        "btnTransferPasienAntarRuang", "Transfer Pasien Antar Ruang", "transfer_pasien_antar_ruang",
        "transfer_pasien_antar_ruang", PemilikForm.Petugas,
        [
            new("nip_menerima", "Petugas Yang Menerima", 20, Wajib: true, Bagian: "Pemindahan", LookupSql: DaftarPetugas),
            new("tanggal_pindah", "Tanggal Pindah", TanggalJam: true),
            new("asal_ruang", "Asal Ruang", 30, Wajib: true),
            new("ruang_selanjutnya", "Ruang Selanjutnya", 30, Wajib: true),
            new("diagnosa_utama", "Diagnosa Utama", 50, Wajib: true),
            new("diagnosa_sekunder", "Diagnosa Sekunder", 100),
            new("indikasi_pindah_ruang", "Indikasi Pindah Ruang", Pilihan:
            [
                "Kondisi Pasien Stabil", "Kondisi Pasien Tidak Ada Perubahan", "Kondisi Pasien Memburuk", "Fasilitas Kurang Memadai",
                "Fasilitas Butuh Lebih Baik", "Tenaga Membutuhkan Yang Lebih Ahli", "Tenaga Kurang", "Lain-lain",
            ]),
            new("keterangan_indikasi_pindah_ruang", "Keterangan Indikasi", 50),
            new("prosedur_yang_sudah_dilakukan", "Prosedur Yang Sudah Dilakukan", 800, Wajib: true),
            new("obat_yang_telah_diberikan", "Obat Yang Telah Diberikan", 800, Wajib: true),
            new("pemeriksaan_penunjang_yang_dilakukan", "Pemeriksaan Penunjang", 500),
            new("metode_pemindahan_pasien", "Metode Pemindahan", Pilihan: ["Kursi Roda", "Tempat Tidur", "Brankar", "Jalan Sendiri", "-"]),
            new("peralatan_yang_menyertai", "Peralatan Yang Menyertai",
                Pilihan: ["Oksigen Portable", "Infus", "NGT", "Syringe Pump", "Suction", "Kateter Urin", "Tidak Ada"]),
            new("keterangan_peralatan_yang_menyertai", "Keterangan Peralatan", 50),
            new("pasien_keluarga_menyetujui", "Pasien/Keluarga Menyetujui", Pilihan: ["Ya", "Tidak"], Bagian: "Persetujuan"),
            new("nama_menyetujui", "Nama Yang Menyetujui", 50),
            new("hubungan_menyetujui", "Hubungan", Pilihan:
            [
                "Kakak", "Adik", "Saudara", "Keluarga", "Kakek", "Nenek", "Orang Tua", "Suami", "Istri", "Penanggung Jawab",
                "Menantu", "Ipar", "Mertua", "-",
            ]),
            new("keluhan_utama_sebelum_transfer", "Keluhan Utama", 200, Wajib: true, Bagian: "Sebelum Transfer"),
            new("keadaan_umum_sebelum_transfer", "Keadaan Umum", Pilihan: KeadaanUmum),
            new("td_sebelum_transfer", "TD (mmHg)", 7, Wajib: true),
            new("nadi_sebelum_transfer", "Nadi (x/menit)", 5, Wajib: true),
            new("rr_sebelum_transfer", "RR (x/menit)", 5, Wajib: true),
            new("suhu_sebelum_transfer", "Suhu (C)", 5, Wajib: true),
            new("keluhan_utama_sesudah_transfer", "Keluhan Utama", 200, Wajib: true, Bagian: "Sesudah Transfer"),
            new("keadaan_umum_sesudah_transfer", "Keadaan Umum", Pilihan: KeadaanUmum),
            new("td_sesudah_transfer", "TD (mmHg)", 7, Wajib: true),
            new("nadi_sesudah_transfer", "Nadi (x/menit)", 5, Wajib: true),
            new("rr_sesudah_transfer", "RR (x/menit)", 5, Wajib: true),
            new("suhu_sesudah_transfer", "Suhu (C)", 5, Wajib: true),
        ])
    {
        KolomTanggal = "tanggal_masuk",
        KolomPemilikKhusus = "nip_menyerahkan",
        KolomPemilikKedua = "nip_menerima",
        HarusSalahSatuPemilik = true,
        Batas48Jam = false,
        CekWaktuRegistrasi = false,
        IkutKunciTanggal = false,
    };

    public static readonly FormKlinis PelaksanaanInformasiEdukasi = new(
        "btnPelaksanaanInformasiEdukasi", "Pelaksanaan Informasi & Edukasi", "pelaksanaan_informasi_edukasi",
        "pelaksanaan_informasi_edukasi", PemilikForm.Petugas,
        [
            new("materi_edukasi", "Materi Edukasi", 1000), new("keterangan", "Keterangan", 50),
            new("diberikan_pada", "Edukasi Diberikan Kepada", Pilihan: ["Pasien", "Keluarga", "Lain-lain"]),
            new("keterangan_diberikan_pada", "Keterangan Diberikan Kepada", 40, KosongSebagaiNull: false),
            new("lama_edukasi", "Lama Edukasi", 10),
            new("metode_edukasi", "Metode", Pilihan: ["Ceramah", "Diskusi", "Demonstrasi"]),
            new("hasil_verifikasi", "Hasil Edukasi", Pilihan: ["Sudah Mengerti", "Re-Edukasi", "Re-Demonstrasi"]),
            new("status", "Status", Pilihan: ["Awal", "Ulang"]),
        ])
    { KolomPemilikKhusus = "nik" };

    public static readonly FormKlinis PengkajianRestrain = new(
        "btnPengkajianRestrain", "Pengkajian Restrain", "pengkajian_restrain", "pengkajian_restrain", PemilikForm.Petugas,
        [
            new("gcs", "GCS", 5, Bagian: "Observasi"), new("refleka_cahaya_ka", "Refleks Cahaya Kanan", 3), new("refleka_cahaya_ki", "Refleks Cahaya Kiri", 3),
            new("ukuran_pupil_ka", "Ukuran Pupil Kanan", 3), new("ukuran_pupil_ki", "Ukuran Pupil Kiri", 3),
            new("td", "TD (mmHg)", 8), new("suhu", "Suhu (°C)", 5), new("rr", "RR (x/menit)", 5), new("nadi", "Nadi (x/menit)", 5),
            new("hasil_observasi", "Hasil Observasi", Pilihan: ["Pasien Gelisah/Delirium Dan Berontak", "Pasien Tidak Kooperatif",
                "Ketidakmampuan Dalam Mengikuti Perintah Untuk Tidak Meninggalkan Tempat Tidur"], Bagian: "Pertimbangan Restrain"),
            new("pertimbangan_klinis", "Pertimbangan Klinis", Pilihan: ["Membahayakan Diri Sendiri", "Membahayakan Orang Lain"]),
            new("restrain_non_farmakologi", "Restrain Non Farmakologi", Pilihan: ["Restrain Pergelangan Tangan", "Restrain Pergelangan Kaki", "Restrain Badan", "Lain-lain"]),
            new("restrain_non_farmakologi_keterangan", "Keterangan Non Farmakologi", 50),
            new("restrain_farmakologi", "Restrain Farmakologi", 200),
            new("sudah_dijelaskan_keluarga", "Sudah Dijelaskan ke Keluarga", Pilihan: ["Sudah", "Belum"], Bagian: "Persetujuan"),
            new("keluarga_yang_menyetujui", "Keluarga yang Menyetujui", 100),
        ])
    { SatuPerKunjungan = true };

    private static IsianKlinis[] PasanganTidakYa(string kolom, string label, string? bagian = null) =>
    [
        new(kolom, label, Pilihan: ["Tidak", "Ya"], Bagian: bagian),
        new("keterangan_" + kolom, "Keterangan " + label, 100, KosongSebagaiNull: false),
    ];

    public static readonly FormKlinis PerencanaanPemulangan = new(
        "btnPerencanaanPemulangan", "Perencanaan Pemulangan", "perencanaan_pemulangan", "perencanaan_pemulangan", PemilikForm.Petugas,
        [
            new("alasan_masuk", "Alasan Masuk / Dirawat", 150, Wajib: true, Bagian: "Rencana Pulang"),
            new("diagnosa_medis", "Diagnosa Medis", 50, Wajib: true),
            .. PasanganTidakYa("pengaruh_ri_pasien_dan_keluarga", "Pengaruh Rawat Inap pada Pasien/Keluarga", "Pengaruh Rawat Inap"),
            .. PasanganTidakYa("pengaruh_ri_pekerjaan_sekolah", "Pengaruh pada Pekerjaan/Sekolah"),
            .. PasanganTidakYa("pengaruh_ri_keuangan", "Pengaruh pada Keuangan"),
            .. PasanganTidakYa("antisipasi_masalah_saat_pulang", "Antisipasi Masalah Saat Pulang"),
            new("bantuan_diperlukan_dalam", "Bantuan Diperlukan Dalam", Pilihan: ["Menyiapkan Makanan", "Edukasi Kesehatan", "Makan", "Mandi", "Diet",
                "Berpakaian", "Menyiapkan Obat", "Transportasi", "Minum Obat"], Bagian: "Kebutuhan Setelah Pulang"),
            new("keterangan_bantuan_diperlukan_dalam", "Keterangan Bantuan", 100, KosongSebagaiNull: false),
            new("adakah_yang_membantu_keperluan", "Adakah yang Membantu Keperluan", Pilihan: ["Tidak", "Ada"]),
            new("keterangan_adakah_yang_membantu_keperluan", "Keterangan yang Membantu", 100, KosongSebagaiNull: false),
            .. PasanganTidakYa("pasien_tinggal_sendiri", "Pasien Tinggal Sendiri"),
            .. PasanganTidakYa("pasien_menggunakan_peralatan_medis", "Menggunakan Peralatan Medis"),
            .. PasanganTidakYa("pasien_memerlukan_alat_bantu", "Memerlukan Alat Bantu"),
            .. PasanganTidakYa("memerlukan_perawatan_khusus", "Memerlukan Perawatan Khusus"),
            .. PasanganTidakYa("bermasalah_memenuhi_kebutuhan", "Bermasalah Memenuhi Kebutuhan"),
            .. PasanganTidakYa("memiliki_nyeri_kronis", "Memiliki Nyeri Kronis"),
            .. PasanganTidakYa("memerlukan_edukasi_kesehatan", "Memerlukan Edukasi Kesehatan"),
            .. PasanganTidakYa("memerlukan_keterampilkan_khusus", "Memerlukan Keterampilan Khusus"),
            new("nama_pasien_keluarga", "Pasien/Keluarga", 50, Wajib: true, Bagian: "Penandatangan"),
        ])
    {
        KolomTanggal = "rencana_pulang",
        TanggalSaja = true,
        SatuPerKunjungan = true,
        Batas48Jam = false,
        CekWaktuRegistrasi = false,
        IkutKunciTanggal = false,
    };

    public static IReadOnlyList<FormKlinis> Semua =>
        [LaporanReaksiTransfusi, TransferPasienAntarRuang, PenilaianPasienTerminal, UjiFungsiKfr, PenatalaksanaanTerapiOkupasi, Hemodialisa, ChecklistKesiapanAnestesi, CatatanAnestesiSedasi,
        SignInSebelumAnestesi, TimeOutSebelumInsisi, SignOutSebelumMenutupLuka, SkorAldrettePascaAnestesi,
            SkorStewardPascaAnestesi, SkorBromagePascaAnestesi, PenilaianTerapiWicara,
            PenilaianPsikologi, PenilaianPsikologiKlinis, PenilaianPreInduksi, PenilaianPreAnestesi, PenilaianPreOperasi, ChecklistPreOperasi, ChecklistPostOperasi,
            CatatanMpp, EvaluasiAwalMpp, PengkajianPaskaOperasi, EdukasiPasienKeluargaRalan, PenilaianUlangNyeri, CatatanAdimeGizi, AsuhanGizi,
            PasienImunitasRendah, PasienPenyakitMenular, PenilaianTambahanGeriatri, PenilaianPasienKeracunan,
            PenilaianDerajatDehidrasi, PenilaianGrace, PenilaianBishop, PenilaianKorbanKekerasan, PenilaianFisioterapi,
            PenilaianTambahanBunuhDiri, PenilaianTambahanMelarikanDiri, PenilaianTambahanPerilakuKekerasan,
            ChecklistPemberianFibrinolitik,
            PelaksanaanInformasiEdukasi, PengkajianRestrain, PerencanaanPemulangan,
            LaporanTindakan, LayananKfr, DokumentasiTindakanEswl, CatatanPersalinan, AdmisiSkoringTolac, HasilPersalinanTolac];

    private static int Angka(IDictionary<string, string> isi, string kolom) =>
        isi.TryGetValue(kolom, out var teks) && int.TryParse(teks, out var nilai) ? nilai : 0;

    private static decimal Desimal(IDictionary<string, string> isi, string kolom) =>
        isi.TryGetValue(kolom, out var teks) && decimal.TryParse(teks, System.Globalization.NumberStyles.AllowDecimalPoint,
            System.Globalization.CultureInfo.InvariantCulture, out var nilai) ? nilai : 0m;
}
