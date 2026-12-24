namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Form MCU rawat jalan Khanza, satu catatan per kunjungan.</summary>
public static class FormMcu
{
    public static readonly FormKlinis PenilaianMcu = new(
        "btnPenilaianMCU", "Penilaian Medical Check Up", "penilaian_mcu", "penilaian_mcu", PemilikForm.Dokter,
        [
            new("informasi", "Informasi", Pilihan: ["Autoanamnesis", "Alloanamnesis"], Bagian: "A. Anamnesa Singkat"),
            new("rps", "Riwayat Peyakit Sekarang", Maks: 2000),
            new("rpk", "Riwayat Penyakit Keluarga", Maks: 1000),
            new("rpd", "Riwayat Penyakit Dahulu", Maks: 1000),
            new("alergi", "Alergi Makan & Obat", Maks: 150),
            new("keadaan", "Keadaan Umum", Pilihan: ["Baik", "Tidak Baik"], Bagian: "B. Pemeriksaan Fisik"),
            new("kesadaran", "Kesadaran", Pilihan: ["Composmentis", "Apatis", "Somnolen"]),
            new("td", "T.D.", Maks: 8),
            new("nadi", "Nadi", Maks: 5),
            new("rr", "R.R.", Maks: 5),
            new("tb", "T.B.", Maks: 5),
            new("bb", "B.B.", Maks: 5),
            new("suhu", "Suhu", Maks: 5),
            new("bmi", "B.M.I.", Maks: 6, Otomatis: true),
            new("kasifikasi_bmi", "Klasifikasi B.M.I.", Otomatis: true, Wajib: true),
            new("lingkar_pinggang", "L.P.", Maks: 6),
            new("risiko_lingkar_pinggang", "Risiko Berdasar L.P.", Otomatis: true, Wajib: true),
            new("submandibula", "Submandibula", Pilihan: ["Tidak Membesar", "Membesar", "-"], Bagian: "Pemeriksaan Kelenjar"),
            new("axilla", "Axilla", Pilihan: ["Tidak Membesar", "Membesar", "-"]),
            new("supraklavikula", "Supraklavikula", Pilihan: ["Tidak Membesar", "Membesar", "-"]),
            new("leher", "Leher", Pilihan: ["Tidak Membesar", "Membesar", "-"]),
            new("inguinal", "Inguinal", Pilihan: ["Tidak Membesar", "Membesar", "-"]),
            new("oedema", "Oedema", Pilihan: ["Tidak Ada", "Ada", "-"], Bagian: "Kepala"),
            new("sinus_frontalis", "Frontalis", Pilihan: ["Tidak Ada", "Ada", "=", "-"]),
            new("sinus_maxilaris", "Maxilaris", Pilihan: ["Tidak Ada", "Ada", "-"]),
            new("rambut", "Rambut", Maks: 100),
            new("palpebra", "Palpebra", Pilihan: ["Normal", "Oedem", "Ptosis", "-"]),
            new("sklera", "Sklera", Pilihan: ["Normal", "Ikterik", "-"]),
            new("cornea", "Cornea", Pilihan: ["Normal", "Tidak Normal", "-"]),
            new("buta_warna", "Buta Warna", Pilihan: ["Normal", "Buta Warna Partial", "Buta Warna Total", "-"]),
            new("konjungtiva", "Konjungtiva", Pilihan: ["Normal", "Anemis", "Hiperemis", "-"]),
            new("lensa", "Lensa", Pilihan: ["Jernih", "Keruh", "Kacamata", "-"]),
            new("pupil", "Pupil", Pilihan: ["Isokor", "Anisokor", "-"]),
            new("menggunakan_kacamata", "Kacamata", Pilihan: ["Tidak", "Ya", "-"]),
            new("visus", "Visus", Maks: 50),
            new("luas_lapang_pandang", "Lapang Pandang", Pilihan: ["Normal", "Tidak Normal", "-"]),
            new("keterangan_luas_lapang_pandang", "Keterangan Luas Lapang Pandang", Maks: 50),
            new("lubang_telinga", "Lubang Telinga", Pilihan: ["Normal", "Tidak Normal", "Lapang", "Sempit", "Serumen Prop", "-"], Bagian: "Telinga"),
            new("daun_telinga", "Daun Telinga", Pilihan: ["Normal", "Tidak Normal", "-"]),
            new("selaput_pendengaran", "Selaput Pendengaran", Pilihan: ["Intak", "Tidak Intak", "-"]),
            new("proc_mastoideus", "Proc.Mastoideus", Pilihan: ["Normal", "Tidak Normal", "-"]),
            new("septum_nasi", "Septum Nasi", Pilihan: ["Normal", "Deviasi", "-"], Bagian: "Hidung"),
            new("lubang_hidung", "Lubang Hidung", Pilihan: ["Lapang", "Rhinore", "Epistaksis", "-"]),
            new("sinus", "Sinus", Pilihan: ["Normal", "Tidak Normal", "-"]),
            new("bibir", "Bibir", Pilihan: ["Lembab", "Kering", "-"], Bagian: "Mulut"),
            new("gusi", "Gusi", Pilihan: ["Normal", "Tidak Normal", "-"]),
            new("gigi", "Gigi", Pilihan: ["Normal", "Tidak Normal", "-"]),
            new("caries", "Caries", Pilihan: ["Tidak Ada", "Ada", "-"]),
            new("lidah", "Lidah", Pilihan: ["Bersih", "Kotor", "Tremor", "-"]),
            new("faring", "Faring", Pilihan: ["Normal", "Hiperemis", "-"]),
            new("tonsil", "Tonsil", Pilihan: ["T1-T1", "T2-T2", "T3-T3", "T4-T4", "T0-T0", "-"]),
            new("kelenjar_limfe", "Kelenjar Limfe", Pilihan: ["Tidak Membesar", "Membesar", "-"], Bagian: "Leher"),
            new("kelenjar_gondok", "Kelenjar Gondok", Pilihan: ["Tidak Membesar", "Membesar", "-"]),
            new("gerakan_dada", "Gerakan Dada", Pilihan: ["Simetris", "Tidak Simetris", "-"], Bagian: "Dada"),
            new("vocal_femitus", "Vocal Fremitus", Pilihan: ["Sama", "Tidak Sama", "-"]),
            new("perkusi_dada", "Perkusi Dada", Pilihan: ["Sonor", "Pekak", "-"]),
            new("bunyi_napas", "Bunyi Napas", Pilihan: ["Vesikuler", "Bronkhial", "Trakeal", "-"]),
            new("bunyi_tambahan", "Bunyi Tambahan", Pilihan: ["Tidak Ada", "Wheezing", "Ronchi", "-"]),
            new("ictus_cordis", "Ictus Cordis", Pilihan: ["Tidak Terlihat", "Terlihat", "Teraba", "Tidak Teraba", "-"]),
            new("bunyi_jantung", "Bunyi Jantung", Pilihan: ["Reguler", "Irreguler", "Gallop", "Lain-lain", "-"]),
            new("batas", "Batas", Pilihan: ["Normal", "Melebar", "-"]),
            new("mamae", "Mamae", Pilihan: ["Normal", "Tidak Normal", "-"]),
            new("keterangan_mamae", "Keterangan Mamae", Maks: 100),
            new("inspeksi", "Inspeksi", Pilihan: ["Datar", "Cembung", "-"], Bagian: "Abdomen"),
            new("palpasi", "Palpasi", Pilihan: ["Supel", "Tegang (Defans Muscular)", "Nyeri Tekan Epigastrium", "Nyeri Tekan Suprapubik", "Nyeri Tekan Right Lower Quadrant", "Nyeri Tekan Left Lower Quadrant", "-"]),
            new("hepar", "Hepar", Pilihan: ["Tidak Membesar", "Membesar", "-"]),
            new("perkusi_abdomen", "Perkusi Abdomen", Pilihan: ["Timpani", "Hipertimpani", "Dull", "-"]),
            new("auskultasi", "Auskultasi", Pilihan: ["Normal", "Bising Usus Meningkat", "Bising Usus Menurun", "-"]),
            new("limpa", "Limpa", Pilihan: ["Tidak Membesar", "Membesar", "-"]),
            new("costovertebral", "Costovertebral", Pilihan: ["Tidak Ada", "Ada Di Kiri", "Ada Di Kanan", "-"], Bagian: "Punggung"),
            new("scoliosis", "Scoliosis", Pilihan: ["Tidak Ada", "Ada", "-"]),
            new("kondisi_kulit", "Kondisi Kulit", Pilihan: ["Normal", "Tato", "Penyakit Kulit", "-"], Bagian: "Kulit"),
            new("penyakit_kulit", "Penyakit Kulit", Maks: 100),
            new("ekstrimitas_atas", "Extrimitas Atas", Pilihan: ["Normal", "Tidak Normal", "-"], Bagian: "Anggota Gerak"),
            new("ekstrimitas_atas_ket", "Keterangan Extrimitas Atas", Maks: 50),
            new("ekstrimitas_bawah", "Extrimitas Bawah", Pilihan: ["Normal", "Tidak Normal", "-"]),
            new("ekstrimitas_bawah_ket", "Keterangan Extrimitas Bawah", Maks: 50),
            new("area_genitalia", "Area Genitalia", Pilihan: ["Tidak Ada Kelainan", "Ada Kelainan", "-"], Bagian: "Area Genitalia"),
            new("keterangan_area_genitalia", "Keterangan Area Genitalia", Maks: 100),
            new("anus_perianal", "Anus & Perianal", Pilihan: ["Normal", "Tidak Normal", "-"]),
            new("keterangan_anus_perianal", "Keterangan Anus & Perianal", Maks: 100),
            new("laborat", "Pemeriksaan Laboratorium", Maks: 1000, Bagian: "C. Pemeriksaan Laboratorium & Penunjang"),
            new("radiologi", "Rontgen Thorax", Maks: 1000),
            new("ekg", "EKG", Maks: 1000),
            new("spirometri", "Spirometri", Maks: 1000),
            new("audiometri", "Audiometri", Maks: 1000),
            new("treadmill", "Treadmill", Maks: 1000),
            new("romberg_test", "Romberg Test", Maks: 1000),
            new("back_strength", "Back Strength", Maks: 1000),
            new("abi_tangan_kanan", "ABI Tangan Kanan", Maks: 1000),
            new("abi_tangan_kiri", "ABI Tangan Kiri", Maks: 1000),
            new("abi_kaki_kanan", "ABI Kaki Kanan", Maks: 1000),
            new("abi_kaki_kiri", "ABI Kaki Kiri", Maks: 1000),
            new("lainlain", "Lain-lain", Maks: 1000),
            new("merokok", "Merokok", Maks: 100, Bagian: "L. Lain-lain & Riwayat Merokok/Alkohol"),
            new("alkohol", "Alkohol", Maks: 100),
            new("kesimpulan", "Kesimpulan", Maks: 1000, Wajib: true, Bagian: "N. Kesimpulan"),
            new("anjuran", "Anjuran", Maks: 1000, Wajib: true, Bagian: "O. Anjuran")
        ])
    {
        SatuPerKunjungan = true,
        Periksa = isi => isi.GetValueOrDefault("kasifikasi_bmi", "").Length == 0
            ? "Berat badan dan tinggi badan diperlukan untuk menghitung BMI."
            : isi.GetValueOrDefault("risiko_lingkar_pinggang", "").Length == 0
                ? "Lingkar pinggang diperlukan untuk menghitung risikonya."
                : null,
        Hitung = isi =>
        {
            static string Nilai(IDictionary<string, string> sumber, string kolom) =>
                sumber.TryGetValue(kolom, out var nilai) ? nilai : "";
            static bool Angka(string? teks, out double nilai) => double.TryParse(teks,
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.GetCultureInfo("id-ID"), out nilai);

            isi["bmi"] = "";
            isi["kasifikasi_bmi"] = "";
            isi["risiko_lingkar_pinggang"] = "";
            if (!Angka(Nilai(isi, "bb"), out var bb) ||
                !Angka(Nilai(isi, "tb"), out var tb) ||
                !double.IsFinite(bb) || !double.IsFinite(tb) || bb <= 0 || tb <= 0) return;

            var bmi = Math.Round(bb / Math.Pow(tb / 100d, 2), 1, MidpointRounding.AwayFromZero);
            var bmiTeks = bmi.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            // Kolom BMI Khanza varchar(6); hasil yang tidak muat tidak boleh disimpan terpotong.
            if (!double.IsFinite(bmi) || bmiTeks.Length > 6) return;
            isi["bmi"] = bmiTeks;
            var klasifikasi = bmi switch
            {
                < 18.5 => "Berat Badan Kurang",
                <= 22.9 => "Berat Badan Normal",
                <= 24.9 => "Kelebihan Berat Badan",
                <= 29.9 => "Obesitas I",
                _ => "Obesitas II"
            };
            isi["kasifikasi_bmi"] = klasifikasi;
            if (!Angka(Nilai(isi, "lingkar_pinggang"), out var lp) || !double.IsFinite(lp)) return;
            var jk = Nilai(isi, FormKlinis.KunciJk);
            var ambang = jk switch { "L" => 90d, "P" => 80d, _ => 0d };
            if (ambang == 0) return;
            var tinggiRisiko = lp >= ambang;
            isi["risiko_lingkar_pinggang"] = klasifikasi switch
            {
                "Berat Badan Kurang" => tinggiRisiko ? "Cukup" : "Rendah",
                "Berat Badan Normal" => tinggiRisiko ? "Meningkat" : "Cukup",
                "Kelebihan Berat Badan" => tinggiRisiko ? "Moderat" : "Meningkat",
                "Obesitas I" => tinggiRisiko ? "Berat" : "Moderat",
                _ => tinggiRisiko ? "Sangat" : "Berat"
            };
        }
    };
}
