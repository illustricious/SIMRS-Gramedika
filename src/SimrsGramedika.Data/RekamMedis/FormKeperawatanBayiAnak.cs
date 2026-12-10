namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Pengkajian awal keperawatan rawat jalan bayi dan anak.</summary>
public static class FormKeperawatanBayiAnak
{
    public static readonly FormKlinis PenilaianAwal = new(
        "btnPenilaianAwalRalanBayi", "Pengkajian Awal Keperawatan Bayi/Anak",
        "penilaian_awal_keperawatan_ralan_bayi", "penilaian_awal_keperawatan_ralan_bayi", PemilikForm.Petugas,
        [
            new("informasi", "Informasi", Pilihan: ["Autoanamnesis", "Alloanamnesis"], Bagian: "I. Informasi & Tanda Vital"),
            new("td", "TD", Maks: 8), new("nadi", "Nadi", Maks: 5), new("rr", "RR", Maks: 5),
            new("suhu", "Suhu", Maks: 5), new("gcs", "GCS", Maks: 5), new("bb", "BB", Maks: 5),
            new("tb", "TB", Maks: 5), new("lp", "Lingkar Perut", Maks: 5), new("lk", "Lingkar Kepala", Maks: 5), new("ld", "Lingkar Dada", Maks: 5),
            new("keluhan_utama", "Keluhan Utama", Maks: 150, Wajib: true, Bagian: "II. Riwayat Kesehatan"),
            new("rpd", "Riwayat Penyakit Dahulu", Maks: 100, Wajib: true), new("rpk", "Riwayat Penyakit Keluarga", Maks: 100),
            new("rpo", "Riwayat Pengobatan", Maks: 100, Wajib: true), new("alergi", "Alergi", Maks: 25),
            new("anakke", "Anak ke", Maks: 4, Bagian: "III. Riwayat Kelahiran & Tumbuh Kembang"), new("darisaudara", "Dari saudara", Maks: 4),
            new("caralahir", "Cara Kelahiran", Pilihan: ["Spontan", "Sectio Caesaria", "Lain-Lain"]), new("ket_caralahir", "Keterangan Cara Kelahiran", Maks: 30),
            new("umurkelahiran", "Umur Kelahiran", Pilihan: ["Cukup Bulan", "Kurang Bulan"]),
            new("kelainanbawaan", "Kelainan Bawaan", Pilihan: ["Tidak Ada", "Ada"]), new("ket_kelainan_bawaan", "Keterangan Kelainan Bawaan", Maks: 30),
            new("usiatengkurap", "Usia Tengkurap", Maks: 15), new("usiaduduk", "Usia Duduk", Maks: 15), new("usiaberdiri", "Usia Berdiri", Maks: 15),
            new("usiagigipertama", "Usia Gigi Pertama", Maks: 15), new("usiaberjalan", "Usia Berjalan", Maks: 15), new("usiabicara", "Usia Bicara", Maks: 15),
            new("usiamembaca", "Usia Membaca", Maks: 15), new("usiamenulis", "Usia Menulis", Maks: 15), new("gangguanemosi", "Gangguan Emosi", Maks: 50),
            new("alat_bantu", "Alat Bantu", Pilihan: ["Tidak", "Ya"], Bagian: "IV. Psikososial"), new("ket_bantu", "Keterangan Alat Bantu", Maks: 50),
            new("prothesa", "Prothesa", Pilihan: ["Tidak", "Ya"]), new("ket_pro", "Keterangan Prothesa", Maks: 50),
            new("adl", "ADL", Pilihan: ["Mandiri", "Dibantu"]), new("status_psiko", "Status Psikologis", Pilihan: ["Tenang", "Takut", "Tempertantrum", "Cemas", "Depresi", "Lain-lain"]),
            new("ket_psiko", "Keterangan Psikologis", Maks: 70), new("hub_keluarga", "Hubungan Keluarga", Pilihan: ["Baik", "Tidak Baik"]),
            new("pengasuh", "Pengasuh", Pilihan: ["Orang Tua", "Kakek/Nenek", "Keluarga Lainnya"]), new("ket_pengasuh", "Keterangan Pengasuh", Maks: 40),
            new("ekonomi", "Ekonomi", Pilihan: ["Baik", "Cukup", "Kurang"]), new("budaya", "Budaya", Pilihan: ["Tidak Ada", "Ada"]),
            new("ket_budaya", "Keterangan Budaya", Maks: 50), new("edukasi", "Edukasi", Pilihan: ["Orang Tua", "Keluarga"]), new("ket_edukasi", "Keterangan Edukasi", Maks: 50),
            new("berjalan_a", "Cara Berjalan A", Pilihan: ["Ya", "Tidak"], Bagian: "V. Risiko Jatuh"), new("berjalan_b", "Cara Berjalan B", Pilihan: ["Ya", "Tidak"]),
            new("berjalan_c", "Cara Berjalan C", Pilihan: ["Ya", "Tidak"]), new("hasil", "Hasil Pengkajian Risiko Jatuh", Pilihan: ["Tidak beresiko (tidak ditemukan a dan b)", "Resiko rendah (ditemukan a/b)", "Resiko tinggi (ditemukan a dan b)"]),
            new("lapor", "Lapor Dokter", Pilihan: ["Ya", "Tidak"]), new("ket_lapor", "Jam Lapor", Maks: 15),
            new("sg1", "Skrining Gizi 1", Pilihan: ["Tidak", "Ya"], Bagian: "VI. Skrining Gizi"), new("nilai1", "Nilai 1", Pilihan: ["0", "1"], Otomatis: true),
            new("sg2", "Skrining Gizi 2", Pilihan: ["Tidak", "Ya"]), new("nilai2", "Nilai 2", Pilihan: ["0", "1"], Otomatis: true),
            new("sg3", "Skrining Gizi 3", Pilihan: ["Tidak", "Ya"]), new("nilai3", "Nilai 3", Pilihan: ["0", "1"], Otomatis: true),
            new("sg4", "Skrining Gizi 4", Pilihan: ["Tidak", "Ya"]), new("nilai4", "Nilai 4", Pilihan: ["0", "1"], Otomatis: true), new("total_hasil", "Total Skor Gizi", Otomatis: true),
            new("wajah", "Wajah", Pilihan: ["Tersenyum/tidak ada ekspresi khusus", "Terkadang meringis/menarik diri", "Sering menggetarkan dagu dan mengatupkan rahang"], Bagian: "VII. Skala Nyeri Bayi/Anak"),
            new("nilaiwajah", "Nilai Wajah", Pilihan: ["0", "1", "2"], Otomatis: true),
            new("kaki", "Kaki", Pilihan: ["Gerakan normal/relaksasi", "Tidak tenang/tegang", "Kaki dibuat menendang/menarik"]), new("nilaikaki", "Nilai Kaki", Pilihan: ["0", "1", "2"], Otomatis: true),
            new("aktifitas", "Aktifitas", Pilihan: ["Tidur posisi normal, mudah bergerak", "Gerakan menggeliat/berguling, kaku", "Melengkungkan punggung/kaku menghentak"]), new("nilaiaktifitas", "Nilai Aktifitas", Pilihan: ["0", "1", "2"], Otomatis: true),
            new("menangis", "Menangis", Pilihan: ["Tidak menangis (mudah bergerak)", "Mengerang/merengek", "Menangis terus menerus, terisak, menjerit"]), new("nilaimenangis", "Nilai Menangis", Pilihan: ["0", "1", "2"], Otomatis: true),
            new("bersuara", "Bersuara", Pilihan: ["Bersuara normal/tenang", "Tenang bila dipeluk, digendong/diajak bicara", "Sulit untuk menenangkan"]), new("nilaibersuara", "Nilai Bersuara", Pilihan: ["0", "1", "2"], Otomatis: true), new("hasilnyeri", "Total Skala Nyeri", Otomatis: true),
            new("nyeri", "Tingkat Nyeri", Pilihan: ["Tidak Ada Nyeri", "Nyeri Akut", "Nyeri Kronis"], Bagian: "VIII. Pengkajian Nyeri"), new("lokasi", "Lokasi", Maks: 50),
            new("durasi", "Durasi", Maks: 25), new("frekuensi", "Frekuensi", Maks: 25), new("nyeri_hilang", "Nyeri Hilang Bila", Pilihan: ["Minum Obat", "Istirahat", "Mendengar Music", "Berubah Posisi/Tidur", "Lain-lain"]),
            new("ket_nyeri", "Keterangan Nyeri Hilang", Maks: 40), new("pada_dokter", "Diberitahukan Dokter", Pilihan: ["Tidak", "Ya"]), new("ket_dokter", "Jam Diberitahukan", Maks: 15),
            new("rencana", "Rencana Keperawatan Lainnya", Maks: 200, Bagian: "IX. Rencana Keperawatan")
        ])
    {
        SatuPerKunjungan = true,
        Rincian =
        [
            new("penilaian_awal_keperawatan_ralan_bayi_masalah", "kode_masalah", "Masalah Keperawatan Anak",
                "SELECT kode_masalah AS kode,nama_masalah AS nama FROM master_masalah_keperawatan_anak ORDER BY kode_masalah", "btnMasterMasalahKeperawatanAnak"),
            new("penilaian_awal_keperawatan_ralan_rencana_anak", "kode_rencana", "Rencana Keperawatan Anak",
                "SELECT kode_rencana AS kode,rencana_keperawatan AS nama,kode_masalah AS induk FROM master_rencana_keperawatan_anak ORDER BY kode_rencana",
                "btnMasterRencanaKeperawatanAnak", "penilaian_awal_keperawatan_ralan_bayi_masalah"),
        ],
        Hitung = isi =>
        {
            static int Nilai(string pilihan, string[] opsinya) => Math.Max(0, Array.IndexOf(opsinya, pilihan));
            for (var i = 1; i <= 4; i++)
            {
                isi.TryGetValue($"sg{i}", out var jawaban);
                isi[$"nilai{i}"] = jawaban == "Ya" ? "1" : "0";
            }
            isi["total_hasil"] = Enumerable.Range(1, 4).Sum(i => int.TryParse(isi[$"nilai{i}"], out var n) ? n : 0).ToString();
            var field = new[] { "wajah", "kaki", "aktifitas", "menangis", "bersuara" };
            var scale = new[] {
                new[] { "Tersenyum/tidak ada ekspresi khusus", "Terkadang meringis/menarik diri", "Sering menggetarkan dagu dan mengatupkan rahang" },
                new[] { "Gerakan normal/relaksasi", "Tidak tenang/tegang", "Kaki dibuat menendang/menarik" },
                new[] { "Tidur posisi normal, mudah bergerak", "Gerakan menggeliat/berguling, kaku", "Melengkungkan punggung/kaku menghentak" },
                new[] { "Tidak menangis (mudah bergerak)", "Mengerang/merengek", "Menangis terus menerus, terisak, menjerit" },
                new[] { "Bersuara normal/tenang", "Tenang bila dipeluk, digendong/diajak bicara", "Sulit untuk menenangkan" }
            };
            var total = 0;
            for (var i = 0; i < field.Length; i++) { isi.TryGetValue(field[i], out var jawaban); var n = Nilai(jawaban ?? "", scale[i]); isi["nilai" + field[i]] = n.ToString(); total += n; }
            isi["hasilnyeri"] = total.ToString();
        }
    };
}
