namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Pengkajian awal keperawatan gigi rawat jalan, mengikuti kolom, pilihan dan relasi Khanza.</summary>
public static class FormKeperawatanGigi
{
    public static readonly FormKlinis PenilaianAwal = new(
        "btnPenilaianAwalKeperawatanGigi", "Pengkajian Awal Keperawatan Gigi", "penilaian_awal_keperawatan_gigi",
        "penilaian_awal_keperawatan_gigi", PemilikForm.Petugas,
        [
            new("informasi", "Informasi", Pilihan: ["Autoanamnesis", "Alloanamnesis"], Bagian: "I. Informasi & Tanda Vital"),
            new("td", "TD", Maks: 8),
            new("nadi", "Nadi", Maks: 5),
            new("rr", "RR", Maks: 5),
            new("suhu", "Suhu", Maks: 5),
            new("bb", "BB", Maks: 5, Bagian: "II. Status Nutrisi"),
            new("tb", "TB", Maks: 5),
            new("bmi", "BMI", Maks: 10, Otomatis: true),
            new("keluhan_utama", "Keluhan Utama", Maks: 150, Wajib: true, Bagian: "III. Riwayat Kesehatan"),
            new("riwayat_penyakit", "Riwayat Penyakit", Pilihan: ["Tidak Ada", "Diabetes Melitus", "Hipertensi", "Penyakit Jantung", "HIV", "Hepatitis", "Haemophilia", "Lain-lain"]),
            new("ket_riwayat_penyakit", "Keterangan Riwayat Penyakit", Maks: 30),
            new("alergi", "Riwayat Alergi", Maks: 25),
            new("riwayat_perawatan_gigi", "Perawatan Gigi", Pilihan: ["Tidak", "Ya, Kapan"]),
            new("ket_riwayat_perawatan_gigi", "Keterangan Perawatan Gigi", Maks: 50),
            new("kebiasaan_sikat_gigi", "Kebiasaan Sikat Gigi", Pilihan: ["1x", "2x", "3x", "Mandi", "Setelah Makan", "Sebelum Tidur"]),
            new("kebiasaan_lain", "Kebiasaan Lain", Pilihan: ["Tidak ada", "Minum kopi/teh", "Minum alkohol", "Bruxism", "Menggigit pensil", "Mengunyah 1 sisi rahang", "Merokok", "Lain-lain"]),
            new("ket_kebiasaan_lain", "Keterangan Kebiasaan Lain", Maks: 30),
            new("obat_yang_diminum_saatini", "Obat Yang Diminum Saat Ini", Maks: 100),
            new("alat_bantu", "Alat Bantu", Pilihan: ["Tidak", "Ya"], Bagian: "IV. Fungsional"),
            new("ket_alat_bantu", "Keterangan Alat Bantu", Maks: 30),
            new("prothesa", "Prothesa", Pilihan: ["Tidak", "Ya"]),
            new("ket_pro", "Keterangan Prothesa", Maks: 50),
            new("status_psiko", "Status Psikologis", Pilihan: ["Tenang", "Takut", "Cemas", "Depresi", "Lain-lain"], Bagian: "V. Psiko-Sosial, Spiritual dan Budaya"),
            new("ket_psiko", "Keterangan Status Psikologis", Maks: 70),
            new("hub_keluarga", "Hubungan Keluarga", Pilihan: ["Baik", "Tidak Baik"]),
            new("tinggal_dengan", "Tinggal Dengan", Pilihan: ["Sendiri", "Orang Tua", "Suami / Istri", "Lainnya"]),
            new("ket_tinggal", "Keterangan Tinggal", Maks: 40),
            new("ekonomi", "Ekonomi", Pilihan: ["Baik", "Cukup", "Kurang"]),
            new("budaya", "Budaya", Pilihan: ["Tidak Ada", "Ada"]),
            new("ket_budaya", "Keterangan Budaya", Maks: 50),
            new("edukasi", "Edukasi Diberikan Kepada", Pilihan: ["Pasien", "Keluarga"]),
            new("ket_edukasi", "Keterangan Edukasi", Maks: 50),
            new("berjalan_a", "Cara Berjalan A", Pilihan: ["Ya", "Tidak"], Bagian: "VI. Pengkajian Resiko Jatuh"),
            new("berjalan_b", "Cara Berjalan B", Pilihan: ["Ya", "Tidak"]),
            new("berjalan_c", "Cara Berjalan C", Pilihan: ["Ya", "Tidak"]),
            new("hasil", "Hasil Pengkajian Resiko Jatuh", Pilihan: ["Tidak beresiko (tidak ditemukan a dan b)", "Resiko rendah (ditemukan a/b)", "Resiko tinggi (ditemukan a dan b)"]),
            new("lapor", "Dilaporkan Kepada Dokter", Pilihan: ["Ya", "Tidak"]),
            new("ket_lapor", "Jam Dilaporkan", Maks: 15),
            new("nyeri", "Tingkat Nyeri", Pilihan: ["Tidak Ada Nyeri", "Nyeri Akut", "Nyeri Kronis"], Bagian: "VII. Pengkajian Tingkat Nyeri"),
            new("lokasi", "Lokasi", Maks: 50),
            new("skala_nyeri", "Skala Nyeri", Pilihan: ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10"]),
            new("durasi", "Durasi", Maks: 25),
            new("frekuensi", "Frekuensi", Maks: 25),
            new("nyeri_hilang", "Nyeri Hilang Bila", Pilihan: ["Istirahat", "Medengar Musik", "Minum Obat", "Tidak ada nyeri", "Lain-lain"]),
            new("ket_nyeri", "Keterangan Hilang Nyeri", Maks: 40),
            new("pada_dokter", "Diberitahukan Pada Dokter", Pilihan: ["Tidak", "Ya"]),
            new("ket_dokter", "Jam Diberitahukan", Maks: 15),
            new("kebersihan_mulut", "Kebersihan Mulut", Pilihan: ["Baik", "Cukup", "Kurang"], Bagian: "VIII. Pengkajian Intraoral"),
            new("mukosa_mulut", "Mukosa Mulut", Pilihan: ["Normal", "Pigmentasi", "Radang"]),
            new("karies", "Karies", Pilihan: ["Ada", "Tidak"]),
            new("karang_gigi", "Karang Gigi", Pilihan: ["Ada", "Tidak"]),
            new("gingiva", "Gingiva", Pilihan: ["Normal", "Radang"]),
            new("palatum", "Palatum", Pilihan: ["Normal", "Radang"]),
            new("rencana", "Rencana", Maks: 200, Bagian: "IX. Rencana Keperawatan")
        ])
    {
        SatuPerKunjungan = true,
        Rincian =
        [
            new("penilaian_awal_keperawatan_gigi_masalah", "kode_masalah", "Masalah Keperawatan Gigi",
                "SELECT kode_masalah AS kode,nama_masalah AS nama FROM master_masalah_keperawatan_gigi ORDER BY kode_masalah",
                "btnMasterMasalahKeperawatanGigi"),
            new("penilaian_awal_keperawatan_ralan_rencana_gigi", "kode_rencana", "Rencana Keperawatan Gigi",
                "SELECT kode_rencana AS kode,rencana_keperawatan AS nama,kode_masalah AS induk FROM master_rencana_keperawatan_gigi ORDER BY kode_rencana",
                "btnMasterRencanaKeperawatanGigi", "penilaian_awal_keperawatan_gigi_masalah"),
        ],
        Hitung = isi =>
        {
            static bool Angka(IDictionary<string, string> data, string kolom, out double hasil) =>
                double.TryParse(data.TryGetValue(kolom, out var teks) ? teks : "", System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.GetCultureInfo("id-ID"), out hasil);

            if (Angka(isi, "bb", out var bb) && Angka(isi, "tb", out var tb) &&
                double.IsFinite(bb) && double.IsFinite(tb) && bb > 0 && tb > 0)
                isi["bmi"] = Math.Round(bb / Math.Pow(tb / 100d, 2), 1, MidpointRounding.AwayFromZero)
                    .ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            else isi["bmi"] = "";
        },
    };
}
