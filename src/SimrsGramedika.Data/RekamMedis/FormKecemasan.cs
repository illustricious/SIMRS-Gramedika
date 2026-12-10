using System.Globalization;

namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Formulir rekam medis dengan pemetaan kolom dan hitungan sesuai handler Java Khanza.</summary>
internal static class FormKecemasan
{
    private static readonly string[] Skala = ["0", "1", "2", "3", "4"];

    private static readonly (string Bagian, string[] Kolom)[] BagianGejala =
    [
        ("1. Perasaan Ansietas (Cemas)", ["cemas", "firasat_buruk", "takut_pikiran_sendiri", "mudah_tersinggung"]),
        ("2. Ketegangan", ["merasa_tegang", "lesu", "tak_bisa_istirahat_tenang", "mudah_terkejut", "mudah_menangis", "gemetar", "gelisah"]),
        ("3. Ketakutan", ["takut_pada_gelap", "takut_pada_orangasing", "takut_pada_kerumunan_banyak_orang", "takut_pada_binatang_besar", "takut_pada_keramaian_lalu_lintas", "takut_ditinggal_sendiri"]),
        ("4. Gangguan Tidur", ["sulit_tidur", "terbangun_malam_hari", "tidur_tidak_nyeyak", "mimpi_buruk", "bangun_dengan_lesu", "banyak_mengalami_mimpi", "mimpi_menakutkan"]),
        ("5. Gangguan Kecerdasan", ["sulit_konsentrasi", "daya_ingat_buruk"]),
        ("6. Perasaan Depresi", ["hilangnya_minat", "berkurangnya_kesenangan_pada_hobi", "sedih", "bangun_dini_hari", "perasaan_berubah"]),
        ("7. Gejala Somatik (Otot)", ["sakit_nyeri_di_otot", "kaku", "kedutan_otot", "gigi_gemerutuk", "suara_tidak_stabil"]),
        ("8. Gejala Somatik (Sensorik)", ["tinnitus", "penglihatan_kabur", "muka_merah_gejala_somatic", "merasa_lemah", "perasaan_ditusuk"]),
        ("9. Gejala Kardiovaskular", ["takhikardia", "berdebar", "nyeri_di_dada", "denyut_nadi_mengeras", "perasaan_lesu", "detak_jantung_menghilang"]),
        ("10. Gejala Respiratori", ["merasa_tertekan", "perasaan_tercekik", "sering_menarik_napas", "napas_pendek", "bulu_berdiri"]),
        ("11. Gejala Pencernaan", ["sulit_menelan", "perut_melilit", "ganguan_pencernaan", "rasa_kembung", "nyeri_makan", "terbakar_perut", "sukar_bab", "muntah", "bab_lembek", "kehilangan_bb", "mual"]),
        ("12. Gejala Urogenital", ["sering_bak", "tidak_bisa_menahan_kencing", "menjadi_dingin", "manorrhagia", "amenorrhoea", "ejakulasi_praecocks", "ereksi_hilang", "impotensi"]),
        ("13. Gejala Otonom", ["mulut_kering", "muka_merah_gejala_otonom", "mudah_berkeringat", "bulu_berdiri_gejala_otonom", "sakit_kepala"]),
        ("14. Tingkah Laku Pada Wawancara", ["gelisah_wawancara", "napas_pendek_wawancara", "jari_gemetar", "kerut_kening", "muka_tegang", "tonus_meningkat", "tidak_tenang", "muka_merah_wawancara"]),
    ];

    private static string Label(string kolom) => kolom switch
    {
        "tidur_tidak_nyeyak" => "Tidur Tidak Nyenyak",
        "takut_pada_orangasing" => "Takut Pada Orang Asing",
        "banyak_mengalami_mimpi" => "Banyak Mengalami Mimpi-mimpi",
        "perasaan_berubah" => "Perasaan Berubah-ubah Sepanjang Hari",
        "sakit_nyeri_di_otot" => "Sakit & Nyeri di Otot-otot",
        "ganguan_pencernaan" => "Gangguan Pencernaan",
        "takhikardia" => "Takikardia",
        "manorrhagia" => "Menorrhagia",
        "perasaan_ditusuk" => "Perasaan Ditusuk-tusuk",
        "merasa_tertekan" => "Merasa Tertekan / Sempit di Dada",
        "perasaan_lesu" => "Perasaan Lesu / Lemas seperti akan Pingsan",
        "detak_jantung_menghilang" => "Detak Jantung Menghilang (Berhenti Sekejap)",
        "bulu_berdiri" => "Bulu-bulu Berdiri",
        "muka_merah_gejala_somatic" => "Muka Merah / Pucat",
        "muka_merah_gejala_otonom" => "Muka Merah",
        "bulu_berdiri_gejala_otonom" => "Bulu Bulu Berdiri",
        "napas_pendek" => "Napas Pendek / Sesak",
        "sering_menarik_napas" => "Sering Menarik Napas",
        "rasa_kembung" => "Rasa Penuh & Kembung",
        "nyeri_makan" => "Nyeri Sebelum & Sesudah Makan",
        "terbakar_perut" => "Perasaan Terbakar di Perut",
        "sukar_bab" => "Sukar Buang Air Besar",
        "bab_lembek" => "Buang Air Besar Lembek",
        "kehilangan_bb" => "Kehilangan Berat Badan",
        "sering_bak" => "Sering Buang Air Kecil",
        "tidak_bisa_menahan_kencing" => "Tidak Dapat Menahan Air Seni",
        "menjadi_dingin" => "Menjadi Dingin (Frigid)",
        "napas_pendek_wawancara" => "Napas Pendek & Cepat",
        "tonus_meningkat" => "Tonus Otot Meningkat",
        "gelisah_wawancara" => "Gelisah Saat Wawancara",
        _ => CultureInfo.GetCultureInfo("id-ID").TextInfo.ToTitleCase(kolom.Replace('_', ' ')),
    };

    private static readonly IsianKlinis[] Isian =
    [
        .. BagianGejala.SelectMany(k => k.Kolom.Select((kolom, i) => new IsianKlinis(
            kolom, Label(kolom), Pilihan: Skala, Bagian: i == 0 ? k.Bagian : null, Awal: "0"))),
        new("total_skor", "Total Skor Kecemasan", Otomatis: true),
        new("keterangan_skor", "Keterangan Skor", Maks: 40, Otomatis: true),
    ];

    public static readonly FormKlinis LevelKecemasanRanapAnak = new(
        "btnPenilaianLevelKecemasanRanapAnak", "Pengkajian Level Kecemasan Rawat Inap Anak",
        "penilaian_level_kecemasan_ranap_anak", "penilaian_level_kecemasan_ranap_anak", PemilikForm.Petugas, Isian)
    {
        Batas48Jam = false,
        CekWaktuRegistrasi = false,
        IkutKunciTanggal = false,
        Kelompok = FormKlinisKatalog.Risiko,
        Hitung = isi =>
        {
            var total = BagianGejala.SelectMany(k => k.Kolom)
                .Sum(k => isi.TryGetValue(k, out var teks) && int.TryParse(teks, out var nilai) ? nilai : 0);
            isi["total_skor"] = total.ToString(CultureInfo.InvariantCulture);
            isi["keterangan_skor"] = total < 14 ? "Tidak Mengalami Kecemasan"
                : total <= 20 ? "Kecemasan Ringan"
                : total <= 27 ? "Kecemasan Sedang"
                : total <= 41 ? "Kecemasan Berat"
                : "Kecemasan Sangat Berat";
        },
    };
}
