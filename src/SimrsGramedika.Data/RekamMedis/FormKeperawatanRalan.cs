namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Pengkajian awal keperawatan rawat jalan umum dengan masalah dan rencana terpilih.</summary>
public static class FormKeperawatanRalan
{
    public static readonly FormKlinis PenilaianAwal = new(
        "btnPenilaianAwalKeperawatanRalan", "Pengkajian Awal Keperawatan Ralan", "penilaian_awal_keperawatan_ralan",
        "penilaian_awal_keperawatan_ralan", PemilikForm.Petugas,
        [
            new("informasi", "Informasi", Pilihan: ["Autoanamnesis", "Alloanamnesis"], Bagian: "I. Informasi & Tanda Vital"),
            new("td", "TD", Maks: 8),
            new("nadi", "Nadi", Maks: 5),
            new("rr", "RR", Maks: 5),
            new("suhu", "Suhu", Maks: 5),
            new("gcs", "GCS", Maks: 5),
            new("bb", "BB", Maks: 5),
            new("tb", "TB", Maks: 5),
            new("bmi", "BMI", Maks: 10, Otomatis: true),
            new("keluhan_utama", "Keluhan Utama", Maks: 150, Wajib: true, Bagian: "II. Riwayat Kesehatan"),
            new("rpd", "Riwayat Penyakit Dahulu", Maks: 100, Wajib: true),
            new("rpk", "Riwayat Penyakit Keluarga", Maks: 100),
            new("rpo", "Riwayat Pengobatan", Maks: 100, Wajib: true),
            new("alergi", "Alergi", Maks: 25),
            new("alat_bantu", "Alat Bantu", Pilihan: ["Tidak", "Ya"]),
            new("ket_bantu", "Ket. Alat Bantu", Maks: 50, Bagian: "III. Pengkajian Psikososial"),
            new("prothesa", "Prothesa", Pilihan: ["Tidak", "Ya"]),
            new("ket_pro", "Ket. Prothesa", Maks: 50),
            new("adl", "ADL", Pilihan: ["Mandiri", "Dibantu"]),
            new("status_psiko", "Stts Psikologi", Pilihan: ["Tenang", "Takut", "Cemas", "Depresi", "Lain-lain"]),
            new("ket_psiko", "Ket. Psikologi", Maks: 70),
            new("hub_keluarga", "Hubungan Keluarga", Pilihan: ["Baik", "Tidak Baik"]),
            new("tinggal_dengan", "Tinggal Dengan", Pilihan: ["Sendiri", "Orang Tua", "Suami / Istri", "Lainnya"]),
            new("ket_tinggal", "Ket. Tinggal", Maks: 40),
            new("ekonomi", "Ekonomi", Pilihan: ["Baik", "Cukup", "Kurang"]),
            new("budaya", "Budaya", Pilihan: ["Tidak Ada", "Ada"]),
            new("ket_budaya", "Ket. Budaya", Maks: 50),
            new("edukasi", "Edukasi", Pilihan: ["Pasien", "Keluarga"]),
            new("ket_edukasi", "Ket. Edukasi", Maks: 50),
            new("berjalan_a", "Cara Berjalan A", Pilihan: ["Ya", "Tidak"], Bagian: "IV. Risiko Jatuh"),
            new("berjalan_b", "Cara Berjalan B", Pilihan: ["Ya", "Tidak"]),
            new("berjalan_c", "Cara Berjalan C", Pilihan: ["Ya", "Tidak"]),
            new("hasil", "Hasil Pengkajian Resiko Jatuh", Pilihan: ["Tidak beresiko (tidak ditemukan a dan b)", "Resiko rendah (ditemukan a/b)", "Resiko tinggi (ditemukan a dan b)"]),
            new("lapor", "Lapor Dokter", Pilihan: ["Ya", "Tidak"]),
            new("ket_lapor", "Ket. Lapor", Maks: 15),
            new("sg1", "Skrining Gizi 1", Pilihan: ["Tidak", "Tidak Yakin", "Ya, 1-5 Kg", "Ya, 6-10 Kg", "Ya, 11-15 Kg", "Ya, >15 Kg"], Bagian: "V. Skrining Gizi"),
            new("nilai1", "Nilai 1", Pilihan: ["0", "1", "2", "3", "4"], Otomatis: true),
            new("sg2", "Skrining Gizi 2", Pilihan: ["Tidak", "Ya"]),
            new("nilai2", "Nilai 2", Pilihan: ["0", "1"], Otomatis: true),
            new("total_hasil", "Total Skor", Otomatis: true),
            new("nyeri", "Tingkat Nyeri", Pilihan: ["Tidak Ada Nyeri", "Nyeri Akut", "Nyeri Kronis"]),
            new("provokes", "Provokes", Pilihan: ["Proses Penyakit", "Benturan", "Lain-lain"]),
            new("ket_provokes", "Ket. Provokes", Maks: 40),
            new("quality", "Kualitas", Pilihan: ["Seperti Tertusuk", "Berdenyut", "Teriris", "Tertindih", "Tertiban", "Lain-lain"], Bagian: "VI. Pengkajian Nyeri"),
            new("ket_quality", "Ket. Kualitas", Maks: 50),
            new("lokasi", "Lokasi", Maks: 50),
            new("menyebar", "Menyebar", Pilihan: ["Tidak", "Ya"]),
            new("skala_nyeri", "Skala Nyeri", Pilihan: ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10"]),
            new("durasi", "Durasi", Maks: 25),
            new("nyeri_hilang", "Nyeri Hilang", Pilihan: ["Istirahat", "Medengar Musik", "Minum Obat"]),
            new("ket_nyeri", "Ket. Hilang Nyeri", Maks: 40),
            new("pada_dokter", "Lapor Ke Dokter", Pilihan: ["Tidak", "Ya"]),
            new("ket_dokter", "Jam Lapor", Maks: 15),
            new("rencana", "Rencana Keperawatan Lainnya", Maks: 200, Bagian: "VII. Rencana Keperawatan")
        ])
    {
        SatuPerKunjungan = true,
        Rincian =
        [
            new("penilaian_awal_keperawatan_ralan_masalah", "kode_masalah", "Masalah Keperawatan",
                "SELECT kode_masalah AS kode,nama_masalah AS nama FROM master_masalah_keperawatan ORDER BY kode_masalah",
                "btnMasterMasalahKeperawatan"),
            new("penilaian_awal_keperawatan_ralan_rencana", "kode_rencana", "Rencana Keperawatan",
                "SELECT kode_rencana AS kode,rencana_keperawatan AS nama,kode_masalah AS induk FROM master_rencana_keperawatan ORDER BY kode_rencana",
                "btnMasterRencanaKeperawatan", "penilaian_awal_keperawatan_ralan_masalah"),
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

            var pilihan1 = new[] { "Tidak", "Tidak Yakin", "Ya, 1-5 Kg", "Ya, 6-10 Kg", "Ya, 11-15 Kg", "Ya, >15 Kg" };
            var nilai1 = new[] { "0", "2", "1", "2", "3", "4" };
            var sg1 = isi.TryGetValue("sg1", out var pilihanSg1) ? pilihanSg1 : "";
            var indeks1 = Array.IndexOf(pilihan1, sg1);
            isi["nilai1"] = indeks1 >= 0 ? nilai1[indeks1] : "0";
            isi["nilai2"] = isi.TryGetValue("sg2", out var pilihanSg2) && pilihanSg2 == "Ya" ? "1" : "0";
            var total = (isi.TryGetValue("nilai1", out var teks1) && int.TryParse(teks1, out var n1) ? n1 : 0) +
                (isi.TryGetValue("nilai2", out var teks2) && int.TryParse(teks2, out var n2) ? n2 : 0);
            isi["total_hasil"] = total.ToString(System.Globalization.CultureInfo.InvariantCulture);
        },
    };
}
