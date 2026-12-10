namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Pengkajian awal keperawatan ralan geriatri, termasuk edukasi dan Frailty Phenotype.</summary>
public static class FormKeperawatanGeriatri
{
    public static readonly FormKlinis PenilaianAwal = new(
        "btnPenilaianAwalKeperawatanRalanGeriatri", "Pengkajian Awal Keperawatan Ralan Geriatri",
        "penilaian_awal_keperawatan_ralan_geriatri", "penilaian_awal_keperawatan_ralan_geriatri", PemilikForm.Petugas,
        [
            new("informasi", "Informasi", Pilihan: ["Autoanamnesis", "Alloanamnesis"], Bagian: "I. Informasi & Tanda Vital"),
            new("td", "TD", Maks: 8), new("nadi", "Nadi", Maks: 5), new("rr", "RR", Maks: 5),
            new("suhu", "Suhu", Maks: 5), new("gcs", "GCS", Maks: 5), new("bb", "BB", Maks: 5),
            new("tb", "TB", Maks: 5), new("bmi", "BMI", Maks: 10, Otomatis: true),
            new("keluhan_utama", "Keluhan Utama", Maks: 150, Wajib: true, Bagian: "II. Riwayat Kesehatan"),
            new("rpd", "Riwayat Penyakit Dahulu", Maks: 100, Wajib: true),
            new("rpk", "Riwayat Penyakit Keluarga", Maks: 100), new("rpo", "Riwayat Pengobatan", Maks: 100, Wajib: true),
            new("alergi", "Alergi", Maks: 25), new("alat_bantu", "Alat Bantu", Pilihan: ["Tidak", "Ya"]),
            new("ket_bantu", "Ket. Alat Bantu", Maks: 50, Bagian: "III. Pengkajian Psikososial"),
            new("prothesa", "Prothesa", Pilihan: ["Tidak", "Ya"]), new("ket_pro", "Ket. Prothesa", Maks: 50),
            new("adl", "ADL", Pilihan: ["Mandiri", "Dibantu"]),
            new("status_psiko", "Stts Psikologi", Pilihan: ["Tenang", "Takut", "Cemas", "Depresi", "Lain-lain"]),
            new("ket_psiko", "Ket. Psikologi", Maks: 70),
            new("hub_keluarga", "Hubungan Keluarga", Pilihan: ["Baik", "Tidak Baik"]),
            new("tinggal_dengan", "Tinggal Dengan", Pilihan: ["Sendiri", "Orang Tua", "Suami / Istri", "Lainnya"]),
            new("ket_tinggal", "Ket. Tinggal", Maks: 40), new("ekonomi", "Ekonomi", Pilihan: ["Baik", "Cukup", "Kurang"]),
            new("budaya", "Budaya", Pilihan: ["Tidak Ada", "Ada"]), new("ket_budaya", "Ket. Budaya", Maks: 50),
            new("edukasi", "Edukasi", Pilihan: ["Pasien", "Keluarga"]), new("ket_edukasi", "Ket. Edukasi", Maks: 50),
            new("berjalan_a", "Cara Berjalan A", Pilihan: ["Ya", "Tidak"], Bagian: "IV. Risiko Jatuh"),
            new("berjalan_b", "Cara Berjalan B", Pilihan: ["Ya", "Tidak"]),
            new("berjalan_c", "Cara Berjalan C", Pilihan: ["Ya", "Tidak"]),
            new("hasil", "Hasil Pengkajian Resiko Jatuh", Pilihan: ["Tidak beresiko (tidak ditemukan a dan b)", "Resiko rendah (ditemukan a/b)", "Resiko tinggi (ditemukan a dan b)"]),
            new("lapor", "Lapor Dokter", Pilihan: ["Ya", "Tidak"]), new("ket_lapor", "Ket. Lapor", Maks: 15),
            new("sg1", "Skrining Gizi 1", Pilihan: ["Tidak", "Tidak Yakin", "Ya, 1-5 Kg", "Ya, 6-10 Kg", "Ya, 11-15 Kg", "Ya, >15 Kg"], Bagian: "V. Skrining Gizi"),
            new("nilai1", "Nilai 1", Pilihan: ["0", "1", "2", "3", "4"], Otomatis: true),
            new("sg2", "Skrining Gizi 2", Pilihan: ["Tidak", "Ya"]),
            new("nilai2", "Nilai 2", Pilihan: ["0", "1"], Otomatis: true), new("total_hasil", "Total Skor", Otomatis: true),
            new("nyeri", "Tingkat Nyeri", Pilihan: ["Tidak Ada Nyeri", "Nyeri Akut", "Nyeri Kronis"]),
            new("provokes", "Provokes", Pilihan: ["Proses Penyakit", "Benturan", "Lain-lain"]), new("ket_provokes", "Ket. Provokes", Maks: 40),
            new("quality", "Kualitas", Pilihan: ["Seperti Tertusuk", "Berdenyut", "Teriris", "Tertindih", "Tertiban", "Lain-lain"], Bagian: "VI. Pengkajian Nyeri"),
            new("ket_quality", "Ket. Kualitas", Maks: 50), new("lokasi", "Lokasi", Maks: 50),
            new("menyebar", "Menyebar", Pilihan: ["Tidak", "Ya"]),
            new("skala_nyeri", "Skala Nyeri", Pilihan: ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10"]),
            new("durasi", "Durasi", Maks: 25), new("nyeri_hilang", "Nyeri Hilang", Pilihan: ["Istirahat", "Medengar Musik", "Minum Obat"]),
            new("ket_nyeri", "Ket. Hilang Nyeri", Maks: 40), new("pada_dokter", "Lapor Ke Dokter", Pilihan: ["Tidak", "Ya"]),
            new("ket_dokter", "Jam Lapor", Maks: 15),
            new("edukasi_kemampuan_bacatulis", "Kemampuan Baca Tulis", Pilihan: ["Baik", "Kurang", "Tidak Bisa"], Bagian: "VII. Pengkajian Edukasi"),
            new("edukasi_kebutuhan_penerjemah", "Membutuhkan Penerjemah", Pilihan: ["Ya", "Tidak"]),
            new("edukasi_keterangan_kebutuhan_penerjemah", "Keterangan Penerjemah", Maks: 30),
            new("edukasi_hambatan", "Hambatan Pembelajaran", Pilihan: ["Tidak", "Ya"]),
            new("edukasi_hambatan_kategori", "Kategori Hambatan", Pilihan: ["-", "Pendengaran", "Penglihatan", "Kognitif", "Fisik", "Budaya", "Emosi", "Bahasa", "Lainnya"], KosongSebagaiNull: false),
            new("edukasi_keterangan_hambatan", "Keterangan Hambatan", Maks: 30),
            new("edukasi_cara_bicara", "Cara Bicara", Pilihan: ["Normal", "Gangguan Bicara"]),
            new("edukasi_bahasa_isyarat", "Bahasa Isyarat", Pilihan: ["Tidak", "Ya"]),
            new("edukasi_menerima_informasi", "Bersedia Menerima Informasi", Pilihan: ["Ya", "Tidak"]),
            new("edukasi_keterangan_menerima_informasi", "Keterangan Menerima Informasi", Maks: 30),
            new("edukasi_metode_belajar", "Metode Belajar", Pilihan: ["Audio", "Lisan", "Visual", "Demonstrasi", "Tulisan"]),
            new("fraily_phenotype_berat_badan", "Kehilangan Berat Badan", Pilihan: ["Tidak", "Ya"], Bagian: "VIII. Frailty Phenotype"),
            new("fraily_phenotype_berat_badan_nilai", "Nilai Berat Badan", Otomatis: true),
            new("fraily_phenotype_aktifitas_fisik", "Aktivitas Fisik", Pilihan: ["Tidak Terbatas/Sedikit Terbatas", "Sangat Terbatas"]),
            new("fraily_phenotype_aktifitas_fisik_nilai", "Nilai Aktivitas Fisik", Otomatis: true),
            new("fraily_phenotype_kelelahan", "Kelelahan", Pilihan: ["0 - 2 Hari", "3 - 7 Hari"]),
            new("fraily_phenotype_kelelahan_nilai", "Nilai Kelelahan", Otomatis: true),
            new("fraily_phenotype_kekuatan", "Kekuatan", Pilihan: ["Melemah < 20 %", "Melemah > 20 %"]),
            new("fraily_phenotype_kekuatan_nilai", "Nilai Kekuatan", Otomatis: true),
            new("fraily_phenotype_waktu_berjalan", "Waktu Berjalan", Pilihan: ["Tidak Melambat", "Melambat"]),
            new("fraily_phenotype_waktu_berjalan_nilai", "Nilai Waktu Berjalan", Otomatis: true),
            new("fraily_phenotype_nilai_total", "Total Frailty", Otomatis: true),
            new("fraily_phenotype_status", "Status Frailty", Pilihan: ["Sehat", "Sedikit Lemah", "Lemah", "Sangat Lemah"], Otomatis: true),
            new("rencana", "Rencana Keperawatan Lainnya", Maks: 200, Bagian: "IX. Rencana Keperawatan")
        ])
    {
        SatuPerKunjungan = true,
        Rincian =
        [
            new("penilaian_awal_keperawatan_ralan_masalah_geriatri", "kode_masalah", "Masalah Keperawatan Geriatri",
                "SELECT kode_masalah AS kode,nama_masalah AS nama FROM master_masalah_keperawatan_geriatri ORDER BY kode_masalah",
                "btnMasterMasalahKeperawatanGeriatri"),
            new("penilaian_awal_keperawatan_ralan_rencana_geriatri", "kode_rencana", "Rencana Keperawatan Geriatri",
                "SELECT kode_rencana AS kode,rencana_keperawatan AS nama,kode_masalah AS induk FROM master_rencana_keperawatan_geriatri ORDER BY kode_rencana",
                "btnMasterRencanaKeperawatanGeriatri", "penilaian_awal_keperawatan_ralan_masalah_geriatri"),
        ],
        Hitung = isi =>
        {
            static bool Angka(IDictionary<string, string> data, string kolom, out double hasil) =>
                double.TryParse(data.TryGetValue(kolom, out var teks) ? teks : "", System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.GetCultureInfo("id-ID"), out hasil);
            if (Angka(isi, "bb", out var bb) && Angka(isi, "tb", out var tb) && double.IsFinite(bb) && double.IsFinite(tb) && bb > 0 && tb > 0)
                isi["bmi"] = Math.Round(bb / Math.Pow(tb / 100d, 2), 1, MidpointRounding.AwayFromZero).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            else isi["bmi"] = "";

            var pilihanGizi = new[] { "Tidak", "Tidak Yakin", "Ya, 1-5 Kg", "Ya, 6-10 Kg", "Ya, 11-15 Kg", "Ya, >15 Kg" };
            var nilaiGizi = new[] { "0", "2", "1", "2", "3", "4" };
            var indeksGizi = Array.IndexOf(pilihanGizi, isi.TryGetValue("sg1", out var sg1) ? sg1 : "");
            isi["nilai1"] = indeksGizi >= 0 ? nilaiGizi[indeksGizi] : "0";
            isi["nilai2"] = isi.TryGetValue("sg2", out var sg2) && sg2 == "Ya" ? "1" : "0";
            int Nilai(string kolom) => isi.TryGetValue(kolom, out var teks) && int.TryParse(teks, out var n) ? n : 0;
            isi["total_hasil"] = (Nilai("nilai1") + Nilai("nilai2")).ToString(System.Globalization.CultureInfo.InvariantCulture);

            var skalaFrailty = new[] { "fraily_phenotype_berat_badan", "fraily_phenotype_aktifitas_fisik", "fraily_phenotype_kelelahan", "fraily_phenotype_kekuatan", "fraily_phenotype_waktu_berjalan" };
            var nilaiFrailty = new int[skalaFrailty.Length];
            for (var i = 0; i < skalaFrailty.Length; i++)
            {
                var pilihan = isi.TryGetValue(skalaFrailty[i], out var p) ? p : "";
                nilaiFrailty[i] = i switch
                {
                    0 => pilihan == "Ya" ? 1 : 0,
                    1 => pilihan == "Sangat Terbatas" ? 1 : 0,
                    2 => pilihan == "3 - 7 Hari" ? 1 : 0,
                    3 => pilihan == "Melemah > 20 %" ? 1 : 0,
                    4 => pilihan == "Melambat" ? 1 : 0,
                    _ => 0,
                };
                isi[skalaFrailty[i] + "_nilai"] = nilaiFrailty[i].ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            var totalFrailty = nilaiFrailty.Sum();
            isi["fraily_phenotype_nilai_total"] = totalFrailty.ToString(System.Globalization.CultureInfo.InvariantCulture);
            isi["fraily_phenotype_status"] = totalFrailty > 4 ? "Sangat Lemah" : totalFrailty > 2 ? "Lemah" : totalFrailty > 0 ? "Sedikit Lemah" : "Sehat";
        },
    };
}
