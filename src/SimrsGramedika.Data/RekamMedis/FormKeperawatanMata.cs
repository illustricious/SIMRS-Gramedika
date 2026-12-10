namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Pengkajian awal keperawatan rawat jalan mata, mengikuti struktur dan pilihan Khanza.</summary>
public static class FormKeperawatanMata
{
    public static readonly FormKlinis PenilaianAwal = new(
        "btnPenilaianAwalKeperawatanMata", "Pengkajian Awal Keperawatan Ralan Mata", "penilaian_awal_keperawatan_mata",
        "penilaian_awal_keperawatan_mata", PemilikForm.Petugas,
        [
            new("informasi", "Informasi", Pilihan: ["Autoanamnesis", "Alloanamnesis"], Bagian: "I. Informasi & Tanda Vital"),
            new("td", "TD", Maks: 8, Wajib: true),
            new("nadi", "Nadi", Maks: 5, Wajib: true),
            new("rr", "RR", Maks: 5, Wajib: true),
            new("suhu", "Suhu", Maks: 5, Wajib: true),
            new("gcs", "GCS", Maks: 5, Wajib: true),
            new("bb", "BB", Maks: 5, Wajib: true),
            new("tb", "TB", Maks: 5, Wajib: true),
            new("bmi", "BMI", Maks: 10, Wajib: true, Otomatis: true),
            new("keluhan_utama", "Keluhan Utama", Maks: 150, Wajib: true),
            new("rpd", "Riwayat Penyakit Dahulu", Maks: 100, Wajib: true, Bagian: "II. Riwayat Kesehatan"),
            new("rps", "Riwayat Penyakit Sekarang", Maks: 100, Wajib: true),
            new("rpk", "Riwayat Penyakit Keluarga", Maks: 100, Wajib: true),
            new("rpo", "Riwayat Pengobatan", Maks: 100, Wajib: true),
            new("alergi", "Alergi", Maks: 25, Wajib: true),
            new("alat_bantu", "Alat Bantu", Pilihan: ["Tidak", "Ya"]),
            new("ket_bantu", "Ket. Alat Bantu", Maks: 50),
            new("prothesa", "Prothesa", Pilihan: ["Tidak", "Ya"], Bagian: "III. Pengkajian Psikososial"),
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
            new("hasil", "Hasil Pengkajian Resiko Jatuh", Pilihan: [
                "Tidak beresiko (tidak ditemukan a dan b)",
                "Resiko rendah (ditemukan a/b)",
                "Resiko tinggi (ditemukan a dan b)"]),
            new("lapor", "Lapor Dokter", Pilihan: ["Ya", "Tidak"]),
            new("ket_lapor", "Ket. Lapor", Maks: 15, Bagian: "V. Skrining Gizi"),
            new("sg1", "Skrining Gizi 1", Pilihan: ["Tidak", "Tidak Yakin", "Ya, 1-5 Kg", "Ya, 6-10 Kg", "Ya, 11-15 Kg", "Ya, >15 Kg"]),
            new("nilai1", "Nilai 1", Otomatis: true),
            new("sg2", "Skrining Gizi 2", Pilihan: ["Ya", "Tidak"]),
            new("nilai2", "Nilai 2", Otomatis: true),
            new("sg3", "Skrining Gizi 3", Pilihan: ["Ya", "Tidak"]),
            new("nilai3", "Nilai 3", Otomatis: true),
            new("sg4", "Skrining Gizi 4", Pilihan: ["Ya", "Tidak"]),
            new("nilai4", "Nilai 4", Otomatis: true),
            new("total_hasil", "Total Skor", Wajib: true, Otomatis: true),
            new("nyeri", "Tingkat Nyeri", Pilihan: ["Tidak Ada Nyeri", "Nyeri Akut", "Nyeri Kronis"]),
            new("provokes", "Provokes", Pilihan: ["Proses Penyakit", "Benturan", "Lain-lain"]),
            new("ket_provokes", "Ket. Provokes", Maks: 40, Bagian: "VI. Pengkajian Nyeri"),
            new("quality", "Kualitas", Pilihan: ["Seperti Tertusuk", "Berdenyut", "Teriris", "Tertindih", "Tertiban", "Lain-lain"]),
            new("ket_quality", "Ket. Kualitas", Maks: 50),
            new("lokasi", "Lokasi", Maks: 50, Wajib: true),
            new("menyebar", "Menyebar", Pilihan: ["Tidak", "Ya"]),
            new("skala_nyeri", "Skala Nyeri", Pilihan: ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10"]),
            new("durasi", "Durasi", Maks: 25),
            new("nyeri_hilang", "Nyeri Hilang", Pilihan: ["Istirahat", "Medengar Musik", "Minum Obat"]),
            new("ket_nyeri", "Ket. Hilang Nyeri", Maks: 40),
            new("pada_dokter", "Lapor Ke Dokter", Pilihan: ["Tidak", "Ya"]),
            new("ket_dokter", "Jam Lapor", Maks: 15),
            new("visuskanan", "Visus Kanan", Maks: 20),
            new("visuskiri", "Visus Kiri", Maks: 20),
            new("refraksikanan", "Refraksi Kanan", Maks: 20),
            new("refraksikiri", "Refraksi Kiri", Maks: 20),
            new("tiokanan", "Tio Kanan", Maks: 20, Bagian: "VII. Pemeriksaan Mata"),
            new("tiokiri", "Tio Kiri", Maks: 20),
            new("palberakanan", "Palbera Kanan", Maks: 20),
            new("palberakiri", "Palbera Kiri", Maks: 20),
            new("konjungtivakanan", "Konjungtiva Kanan", Maks: 20),
            new("konjungtivakiri", "Konjungtiva Kiri", Maks: 20),
            new("sklerakanan", "Sklera Kanan", Maks: 20),
            new("sklerakiri", "Sklera Kiri", Maks: 20),
            new("korneakanan", "Kornea Kanan", Maks: 20),
            new("korneakiri", "Kornea Kiri", Maks: 20),
            new("bmdkanan", "BMD Kanan", Maks: 20),
            new("bmdkiri", "BMD Kiri", Maks: 20),
            new("iriskanan", "Iris Kanan", Maks: 20),
            new("iriskiri", "Iris Kiri", Maks: 20),
            new("pupilkanan", "Pupil Kanan", Maks: 20),
            new("pupilkiri", "Pupil Kiri", Maks: 20),
            new("lensakanan", "Lensa Kanan", Maks: 20),
            new("lensakiri", "Lensa Kiri", Maks: 20),
            new("oftalmoskopikanan", "Oftalmoskopi Kanan", Maks: 100),
            new("oftalmoskopikiri", "Oftalmoskopi Kiri", Maks: 100),
            new("rencana", "Rencana", Maks: 100, Wajib: true)
        ])
    {
        SatuPerKunjungan = true,
        Rincian = [new(
            "penilaian_awal_keperawatan_mata_masalah", "kode_masalah", "Masalah Keperawatan Mata",
            "SELECT m.kode_masalah AS kode,m.nama_masalah AS nama FROM master_masalah_keperawatan_mata m " +
            "JOIN master_masalah_keperawatan g ON g.kode_masalah=m.kode_masalah ORDER BY m.kode_masalah",
            "btnMasterMasalahKeperawatanMata")],
        Periksa = isi =>
        {
            if (isi.GetValueOrDefault("bmi", "").Length == 0) return "Berat badan dan tinggi badan diperlukan untuk menghitung BMI.";
            return null;
        },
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
            for (var i = 2; i <= 4; i++) isi[$"nilai{i}"] = isi.TryGetValue($"sg{i}", out var pilihan) && pilihan == "Tidak" ? "1" : "0";
            var total = Enumerable.Range(1, 4).Sum(i => isi.TryGetValue($"nilai{i}", out var teks) && int.TryParse(teks, out var nilai) ? nilai : 0);
            isi["total_hasil"] = total.ToString(System.Globalization.CultureInfo.InvariantCulture);
        },
    };
}
