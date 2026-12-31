using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Master;

/// <summary>
/// Laporan Monitoring Efek Samping Obat (RMLaporanMESO): laporan beserta skor Naranjo, dan rincian obat di jendela
/// sendiri. Ubah dan hapus seperti Java: Admin Utama, atau petugas pelapor dalam 2 x 24 jam.
/// Berbeda dari Java: obat disimpan sesudah laporan, sehingga syarat minimal satu obat dicurigai tidak dipaksakan.
/// </summary>
public static class MesoSpecs
{
    private static readonly string[] YaTidak = ["Tidak", "Ya"];
    private static readonly string[] Kesudahan = ["Sembuh", "Sembuh Dengan Gejala Sisa", "Belum Sembuh", "Meninggal", "Tidak Tahu"];
    private static readonly string[] JawabNaranjo = ["-", "Ya", "Tidak", "Tidak Diketahui"];

    /// <summary>Pertanyaan Naranjo dengan skor jawaban Ya dan Tidak; jawaban lain bernilai 0.</summary>
    private static readonly (string Tanya, int Ya, int Tidak)[] Naranjo =
    [
        ("Ada laporan efek samping obat yang serupa?", 1, 0),
        ("Terjadi setelah obat yang dicurigai diberikan?", 2, -1),
        ("Membaik setelah obat dihentikan atau diberi antagonis?", 1, 0),
        ("Terjadi berulang setelah obat diberikan kembali?", 2, -1),
        ("Ada penyebab lain yang dapat menjelaskan?", -1, 2),
        ("Muncul kembali ketika plasebo diberikan?", -1, 1),
        ("Obat terdeteksi dalam darah atau cairan tubuh dengan kadar toksik?", 1, 0),
        ("Bertambah parah saat dosis naik atau ringan saat dosis turun?", 1, 0),
        ("Pernah mengalami efek serupa dengan obat yang sama atau mirip?", 1, 0),
        ("Dapat dikonfirmasi dengan bukti yang obyektif?", 1, 0),
    ];

    /// <summary>Skor tiap jawaban, total, dan kategori seperti hitungSkor() Java.</summary>
    public static (int[] Skor, int Total, string Kategori) HitungNaranjo(IReadOnlyList<string> jawaban)
    {
        var skor = Naranjo.Select((n, i) => jawaban[i] switch { "Ya" => n.Ya, "Tidak" => n.Tidak, _ => 0 }).ToArray();
        var total = skor.Sum();
        var kategori = jawaban.All(j => j == "-") ? "-"
            : total >= 9 ? "Highly Probable" : total >= 5 ? "Probable" : total >= 1 ? "Possible" : "Doubtful";
        return (skor, total, kategori);
    }

    private static MasterField Teks(string kolom, string label, int maks) => new(kolom, label, FieldKind.Memo, MaxLen: maks);
    private static MasterField Pilih(string kolom, string label, string[] pilihan) =>
        new(kolom, label, FieldKind.Choice, Choices: pilihan, Required: true) { Default = pilihan[0] };

    public static readonly MasterSpec Laporan = new("Laporan Monitoring Efek Samping Obat", "laporan_meso",
        [
            new("no_laporan", "No. Laporan", Key: true, AutoKey: true),
            new("no_rawat", "Pasien (kunjungan 90 hari terakhir)", FieldKind.Lookup, Required: true, LookupSql: """
                SELECT r.no_rawat AS kode, CONCAT(r.no_rawat,' - ',p.nm_pasien,' (',r.no_rkm_medis,')') AS nama
                FROM reg_periksa r JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
                WHERE r.tgl_registrasi>=CURDATE()-INTERVAL 90 DAY OR r.no_rawat IN (SELECT no_rawat FROM laporan_meso)
                ORDER BY r.tgl_registrasi DESC,r.jam_reg DESC LIMIT 3000
                """),
            new("tanggal", "Tanggal Lapor", FieldKind.DateTime),
            new("nip", "Pelapor", FieldKind.Lookup, Required: true,
                LookupSql: "SELECT nip AS kode,nama FROM petugas WHERE status='1' ORDER BY nama")
                { DefaultFactory = () => AppSession.Kode },
            new("berat_badan", "Berat Badan (Kg)", MaxLen: 6),
            Teks("anamnesa", "Anamnesa", 500),
            Teks("penyakit_utama", "Penyakit Utama", 300),
            Pilih("kesudahan_penyakit", "Kesudahan Penyakit", Kesudahan),
            Pilih("gangguan_ginjal", "Gangguan Ginjal", YaTidak),
            Pilih("gangguan_hati", "Gangguan Hati", YaTidak),
            Pilih("alergi", "Alergi", YaTidak),
            Pilih("kondisi_medis_lain", "Kondisi Medis Lain", YaTidak),
            Pilih("faktor_industri", "Faktor Industri, Pertanian, Kimia", YaTidak),
            Pilih("lain_lain", "Lain-lain", YaTidak),
            new("ket_lain_lain", "Keterangan Lain-lain", MaxLen: 100),
            new("manifestasi_eso", "Manifestasi ESO", FieldKind.Memo, MaxLen: 500, Required: true),
            Teks("masalah_mutu", "Masalah Mutu Produk", 200),
            new("tgl_mula_eso", "Tanggal Mula ESO", FieldKind.Date),
            Pilih("kesudahan_eso", "Kesudahan ESO", Kesudahan),
            new("tgl_kesudahan_eso", "Tanggal Kesudahan ESO", FieldKind.Date),
            Teks("riwayat_eso", "Riwayat ESO Yang Pernah Dialami", 300),
            Teks("keterangan_tambahan", "Keterangan Tambahan", 500),
            Teks("data_laboratorium", "Data Laboratorium", 300),
            new("tgl_pemeriksaan_lab", "Tanggal Pemeriksaan Lab", FieldKind.Date),
            .. Naranjo.Select((n, i) => Pilih($"naranjo_{i + 1}", $"Naranjo {i + 1}. {n.Tanya}", JawabNaranjo)),
        ],
        """
        SELECT h.*,r.no_rkm_medis,p.nm_pasien,pt.nama AS pelapor FROM laporan_meso h
        LEFT JOIN reg_periksa r ON r.no_rawat=h.no_rawat LEFT JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
        LEFT JOIN petugas pt ON pt.nip=h.nip
        WHERE h.tanggal BETWEEN @p1 AND @p2
          AND CONCAT_WS(' ',h.no_laporan,h.no_rawat,r.no_rkm_medis,p.nm_pasien,h.manifestasi_eso,pt.nama) LIKE @p0
        ORDER BY h.tanggal DESC,h.no_laporan DESC
        """,
        [("no_laporan", "No. Laporan"), ("tanggal", "Tanggal"), ("no_rawat", "No. Rawat"), ("no_rkm_medis", "No. RM"),
         ("nm_pasien", "Pasien"), ("manifestasi_eso", "Manifestasi ESO"), ("skor_naranjo", "Skor Naranjo"),
         ("kategori_naranjo", "Kategori"), ("pelapor", "Pelapor")],
        "SELECT IFNULL(MAX(CONVERT(RIGHT(no_laporan,3),SIGNED)),0) FROM laporan_meso WHERE DATE(tanggal)=@p0", 3)
    {
        Period = PeriodFilter.DateRange, AutoKeyPrefix = "ESO{0:yyyyMMdd}", AutoKeyDateField = "tanggal",
        ComputedColumns = [.. Enumerable.Range(1, 10).Select(i => $"skor_naranjo_{i}"), "skor_naranjo", "kategori_naranjo"],
        Hint = "Simpan laporan dulu, lalu isi obatnya lewat tombol Obat Laporan MESO (minimal satu obat dicurigai). Skor Naranjo dihitung saat disimpan.",
        BeforeSave = async (db, v, asli) =>
        {
            if (asli is not null) await PeriksaPemilikAsync(db, (string)asli["no_laporan"]!);
            if (AppSession.Kode != "Admin Utama" && await db.CountAsync(
                    "SELECT COUNT(*) FROM reg_periksa WHERE no_rawat=@p0 AND TIMESTAMP(tgl_registrasi,jam_reg)>@p1",
                    v["no_rawat"], v["tanggal"]) > 0)
                throw new InvalidOperationException("Tanggal lapor tidak boleh sebelum waktu registrasi.");
            var hasil = HitungNaranjo([.. Enumerable.Range(1, 10).Select(i => v[$"naranjo_{i}"] as string ?? "-")]);
            for (var i = 0; i < 10; i++) v[$"skor_naranjo_{i + 1}"] = hasil.Skor[i];
            v["skor_naranjo"] = hasil.Total;
            v["kategori_naranjo"] = hasil.Kategori;
        },
        BeforeDelete = (db, keys) => PeriksaPemilikAsync(db, (string)keys["no_laporan"]!),
    };

    public static readonly MasterSpec Obat = new("Obat Laporan MESO", "laporan_meso_obat",
        [
            new("no_laporan", "No. Laporan", FieldKind.Lookup, Key: true, LookupSql: """
                SELECT m.no_laporan AS kode,CONCAT(m.no_laporan,' - ',IFNULL(p.nm_pasien,'')) AS nama FROM laporan_meso m
                LEFT JOIN reg_periksa r ON r.no_rawat=m.no_rawat LEFT JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
                ORDER BY m.tanggal DESC LIMIT 2000
                """),
            new("nama_obat", "Nama Obat", MaxLen: 100, Key: true),
            new("bentuk_sediaan", "Bentuk Sediaan", MaxLen: 30, Key: true),
            Pilih("obat_jkn", "Obat JKN", YaTidak),
            new("no_batch", "No. Batch", MaxLen: 30, Key: true, AllowEmptyKey: true),
            Pilih("obat_dicurigai", "Obat Dicurigai", YaTidak),
            new("cara", "Cara Pemberian", MaxLen: 30),
            new("dosis_waktu", "Dosis / Waktu", MaxLen: 50),
            new("tgl_mulai", "Tanggal Mulai", FieldKind.Date, Key: true),
            new("tgl_akhir", "Tanggal Akhir", FieldKind.Date),
            new("indikasi", "Indikasi", MaxLen: 100),
        ],
        """
        SELECT * FROM laporan_meso_obat
        WHERE CONCAT_WS(' ',no_laporan,nama_obat,bentuk_sediaan,indikasi) LIKE @p0
        ORDER BY no_laporan DESC,nama_obat LIMIT 2000
        """,
        [("no_laporan", "No. Laporan"), ("nama_obat", "Nama Obat"), ("bentuk_sediaan", "Sediaan"), ("obat_dicurigai", "Dicurigai"),
         ("dosis_waktu", "Dosis / Waktu"), ("tgl_mulai", "Mulai"), ("tgl_akhir", "Akhir"), ("indikasi", "Indikasi")])
    {
        BeforeSave = async (db, v, asli) =>
        {
            if (asli is not null) await PeriksaPemilikAsync(db, (string)asli["no_laporan"]!);
            await PeriksaPemilikAsync(db, v["no_laporan"] as string ?? "");
        },
        BeforeDelete = (db, keys) => PeriksaPemilikAsync(db, (string)keys["no_laporan"]!),
    };

    private static async Task PeriksaPemilikAsync(Db db, string noLaporan)
    {
        if (AppSession.Kode == "Admin Utama") return;
        var row = await db.FirstAsync(
                "SELECT nip,tanggal<NOW()-INTERVAL 48 HOUR AS lewat FROM laporan_meso WHERE no_laporan=@p0 FOR UPDATE", noLaporan)
            ?? throw new InvalidOperationException("Laporan tidak ditemukan.");
        if (row.S("nip") != AppSession.Kode) throw new InvalidOperationException("Hanya bisa diubah atau dihapus oleh petugas pelapor.");
        if (row.S("lewat") != "0") throw new InvalidOperationException("Sudah lewat 2 x 24 jam, tidak bisa diubah atau dihapus.");
    }
}
