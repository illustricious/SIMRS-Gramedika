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

    public static IReadOnlyList<FormKlinis> Semua => [PenilaianPasienTerminal, UjiFungsiKfr];
}
