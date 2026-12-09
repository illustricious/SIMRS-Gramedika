using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

public sealed record IsianKomunikasi(string Kolom, string Label, int Maks, string[]? Pilihan = null, bool Wajib = true);

/// <summary>
/// Satu alur minta-lalu-jawab antar unit. Parameter SQL: Tambah/Ubah @p0 nomor, @p1 no_rawat, @p2 waktu, @p3 pengirim,
/// @p4 dokter dikonsuli, @p5.. isian permintaan. Jawab @p0 nomor, @p1 waktu, @p2 nip, @p3.. isian jawaban.
/// </summary>
public sealed record Komunikasi(
    string Tile, string Judul, string Prefix, string Izin, string IzinJawab, string Tabel, string TabelJawab,
    string? KolomPengirim, string? JudulPengirim, string KolomWaktuJawab, bool PenjawabPetugas,
    IsianKomunikasi[] Minta, IsianKomunikasi[] Jawab,
    string Tambah, string Ubah, string Hapus, string SimpanJawaban)
{
    /// <summary>Konsultasi punya dokter yang dikonsuli; PIO dijawab apoteker mana pun yang berhak.</summary>
    public bool Konsultasi => KolomPengirim is not null;
}

public static class KomunikasiKatalog
{
    private static readonly string[] Metode = ["Lisan", "Tertulis", "Telepon"];

    public static readonly Komunikasi Medik = new(
        "btnKonsultasiMedik", "Konsultasi Medik", "KM", "konsultasi_medik", "jawaban_konsultasi_medik",
        "konsultasi_medik", "jawaban_konsultasi_medik", "kd_dokter", "Dokter Konsul", "tanggal", false,
        [
            new("jenis_permintaan", "Jenis Permintaan", 0, ["Konsultasi", "Evaluasi", "Rawat Bersama", "Alih Rawat", "Pre/Post Operasi"]),
            new("diagnosa_kerja", "Diagnosa Kerja", 200), new("uraian_konsultasi", "Uraian Konsultasi", 800),
        ],
        [new("diagnosa_kerja", "Jawaban Diagnosa Kerja", 200), new("uraian_jawaban", "Jawaban Konsultasi", 800)],
        """
        INSERT INTO konsultasi_medik (no_permintaan,no_rawat,tanggal,kd_dokter,kd_dokter_dikonsuli,jenis_permintaan,diagnosa_kerja,uraian_konsultasi)
        VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)
        """,
        """
        UPDATE konsultasi_medik SET tanggal=@p2,kd_dokter=@p3,kd_dokter_dikonsuli=@p4,jenis_permintaan=@p5,diagnosa_kerja=@p6,
        uraian_konsultasi=@p7 WHERE no_permintaan=@p0
        """,
        "DELETE FROM konsultasi_medik WHERE no_permintaan=@p0",
        """
        INSERT INTO jawaban_konsultasi_medik (no_permintaan,tanggal,diagnosa_kerja,uraian_jawaban) VALUES (@p0,@p1,@p3,@p4)
        ON DUPLICATE KEY UPDATE tanggal=@p1,diagnosa_kerja=@p3,uraian_jawaban=@p4
        """);

    public static readonly Komunikasi Perawat = new(
        "btnKonsultasiPerawat", "Konsultasi Perawat", "KP", "konsultasi_perawat", "jawaban_konsultasi_perawat",
        "konsultasi_perawat", "jawaban_konsultasi_perawat", "nip", "Perawat Yang Konsul", "tanggal", false,
        [
            new("situation", "Situation", 500), new("background", "Background", 500),
            new("assessment", "Assessment", 500), new("recomendation", "Recommendation", 500),
        ],
        [new("respon", "Respon", 80), new("instruksi", "Instruksi", 500), new("rencana", "Rencana", 500)],
        """
        INSERT INTO konsultasi_perawat (no_permintaan,no_rawat,tanggal,nip,kd_dokter_dikonsuli,situation,background,assessment,recomendation)
        VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8)
        """,
        """
        UPDATE konsultasi_perawat SET tanggal=@p2,nip=@p3,kd_dokter_dikonsuli=@p4,situation=@p5,background=@p6,assessment=@p7,
        recomendation=@p8 WHERE no_permintaan=@p0
        """,
        "DELETE FROM konsultasi_perawat WHERE no_permintaan=@p0",
        """
        INSERT INTO jawaban_konsultasi_perawat (no_permintaan,tanggal,respon,instruksi,rencana) VALUES (@p0,@p1,@p3,@p4,@p5)
        ON DUPLICATE KEY UPDATE tanggal=@p1,respon=@p3,instruksi=@p4,rencana=@p5
        """);

    public static readonly Komunikasi InformasiObat = new(
        "btnPelayananInformasiObat", "Pelayanan Informasi Obat", "PIO", "pelayanan_informasi_obat", "jawaban_pio_apoteker",
        "pelayanan_informasi_obat", "jawaban_pio_apoteker", null, null, "tanggal_jawab", true,
        [
            new("metode", "Metode", 0, Metode), new("penanya", "Penanya", 70),
            new("status_penanya", "Status Penanya", 0, ["Pasien", "Keluarga Pasien", "Petugas Kesehatan"]),
            new("no_telp_penanya", "No. Telp", 30),
            new("jenis_pertanyaan", "Jenis Pertanyaan", 0,
            [
                "Identifikasi Obat", "Interaksi Obat", "Harga Obat", "Kontraindikasi", "Cara Pemakaian", "Stabilitas", "Dosis",
                "Keracunan", "Efek Samping Obat", "Penggunaan Terapeutik", "Farmakokinetika", "Farmakodinamika",
                "Ketersediaan Obat", "Lain-lain",
            ]),
            new("keterangan_jenis_pertanyaan", "Keterangan", 30, Wajib: false),
            new("uraian_pertanyaan", "Uraian Pertanyaan", 500),
        ],
        [
            new("metode", "Metode Jawab", 0, Metode),
            new("penyampaian_jawaban", "Penyampaian", 0, ["Segera", "Dalam 24 Jam", "Lebih Dari 24 Jam"]),
            new("jawaban", "Jawaban Apoteker", 500), new("referensi", "Referensi", 500),
        ],
        """
        INSERT INTO pelayanan_informasi_obat (no_permintaan,no_rawat,tanggal,metode,penanya,status_penanya,no_telp_penanya,
        jenis_pertanyaan,keterangan_jenis_pertanyaan,uraian_pertanyaan) VALUES (@p0,@p1,@p2,@p5,@p6,@p7,@p8,@p9,@p10,@p11)
        """,
        """
        UPDATE pelayanan_informasi_obat SET tanggal=@p2,metode=@p5,penanya=@p6,status_penanya=@p7,no_telp_penanya=@p8,
        jenis_pertanyaan=@p9,keterangan_jenis_pertanyaan=@p10,uraian_pertanyaan=@p11 WHERE no_permintaan=@p0
        """,
        "DELETE FROM pelayanan_informasi_obat WHERE no_permintaan=@p0",
        """
        INSERT INTO jawaban_pio_apoteker (no_permintaan,tanggal_jawab,nip,metode,penyampaian_jawaban,jawaban,referensi)
        VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6)
        ON DUPLICATE KEY UPDATE tanggal_jawab=@p1,nip=@p2,metode=@p3,penyampaian_jawaban=@p4,jawaban=@p5,referensi=@p6
        """);

    public static Komunikasi? Cari(string? tile) => new[] { Medik, Perawat, InformasiObat }.FirstOrDefault(k => k.Tile == tile);
}

/// <summary>Isi satu permintaan. Nilai mengikuti urutan <see cref="Komunikasi.Minta"/>.</summary>
public sealed record PermintaanKomunikasi(string NoRawat, DateTime Waktu, string Pengirim, string Dikonsuli, string[] Nilai);

public sealed class KomunikasiService(DatabaseSettings settings, AuthenticatedUser user)
{
    /// <summary>
    /// Baris permintaan beserta jawabannya (kolom jawaban diawali "j_"). Seperti Khanza, selain admin hanya melihat
    /// konsultasi yang ia kirim atau yang ditujukan kepadanya.
    /// </summary>
    public async Task<List<Row>> DaftarAsync(Komunikasi k, DateTime dari, DateTime sampai, string cari = "", string? noRawat = null)
    {
        Wajib(user.HasPermission(k.Izin) || user.HasPermission(k.IzinJawab), "Anda tidak punya hak akses " + k.Judul + ".");
        var kolomJawab = string.Join("", k.Jawab.Select(f => $",j.{f.Kolom} AS j_{f.Kolom}"));
        var kolom = $"s.*,r.no_rkm_medis,p.nm_pasien,j.{k.KolomWaktuJawab} AS j_waktu{kolomJawab}";
        var join = $"JOIN reg_periksa r ON r.no_rawat=s.no_rawat JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis " +
                   $"LEFT JOIN {k.TabelJawab} j ON j.no_permintaan=s.no_permintaan";
        if (k.Konsultasi)
        {
            var pengirim = k == KomunikasiKatalog.Medik ? "dokter" : "petugas";
            var kunci = pengirim == "dokter" ? "kd_dokter" : "nip";
            var nama = pengirim == "dokter" ? "nm_dokter" : "nama";
            kolom += $",a.{nama} AS nama_pengirim,d.nm_dokter AS nama_dikonsuli";
            join += $" LEFT JOIN {pengirim} a ON a.{kunci}=s.{k.KolomPengirim} LEFT JOIN dokter d ON d.kd_dokter=s.kd_dokter_dikonsuli";
        }
        else
        {
            kolom += ",j.nip AS j_nip,a.nama AS nama_penjawab";
            join += " LEFT JOIN petugas a ON a.nip=j.nip";
        }

        // Satu kunjungan menampilkan semua riwayatnya, tanpa dibatasi periode.
        var where = noRawat is null ? "s.tanggal>=@p0 AND s.tanggal<@p1" : "s.no_rawat=@p4";
        where += " AND (@p2='' OR CONCAT_WS(' ',s.no_permintaan,s.no_rawat,r.no_rkm_medis,p.nm_pasien) LIKE CONCAT('%',@p2,'%'))";
        if (k.Konsultasi && !user.IsAdminUtama) where += $" AND (s.{k.KolomPengirim}=@p3 OR s.kd_dokter_dikonsuli=@p3)";

        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"SELECT {kolom} FROM {k.Tabel} s {join} WHERE {where} ORDER BY s.tanggal DESC LIMIT 500",
            dari.Date, sampai.Date.AddDays(1), cari.Trim(), user.UserId, noRawat);
    }

    /// <summary>Nomor baru: prefix + tanggal + urutan empat angka per hari.</summary>
    public async Task<string> TambahAsync(Komunikasi k, PermintaanKomunikasi p)
    {
        Periksa(k, p);
        await using var db = await Db.OpenAsync(settings);
        var nomor = "";
        await db.WithNamedLockAsync($"simrs.{db.Conn.Database}.{k.Tabel}", "Nomor permintaan sedang dipakai, coba lagi.", async () =>
        {
            Wajib(await db.CountAsync("SELECT COUNT(*) FROM reg_periksa WHERE no_rawat=@p0", p.NoRawat) == 1, "Kunjungan tidak ditemukan.");
            nomor = await db.AutoNomorAsync(
                $"SELECT IFNULL(MAX(CONVERT(RIGHT(no_permintaan,4),SIGNED)),0) FROM {k.Tabel} WHERE DATE(tanggal)=@p0",
                k.Prefix + p.Waktu.ToString("yyyyMMdd"), 4, p.Waktu.Date);
            await db.ExecAsync(k.Tambah, Argumen(nomor, p));
        });
        return nomor;
    }

    public async Task UbahAsync(Komunikasi k, string nomor, PermintaanKomunikasi p)
    {
        Periksa(k, p);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        await BolehDiubahAsync(db, k, nomor);
        await db.ExecAsync(k.Ubah, Argumen(nomor, p));
        await db.CommitAsync();
    }

    /// <summary>Beda dari Khanza: aturan ubah juga berlaku saat hapus, karena menghapus ikut menghapus jawabannya.</summary>
    public async Task HapusAsync(Komunikasi k, string nomor)
    {
        Wajib(user.HasPermission(k.Izin), "Anda tidak punya hak akses " + k.Judul + ".");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        await BolehDiubahAsync(db, k, nomor);
        await db.ExecAsync(k.Hapus, nomor);
        await db.CommitAsync();
    }

    public async Task JawabAsync(Komunikasi k, string nomor, DateTime waktu, string[] nilai, string nip = "")
    {
        Wajib(user.HasPermission(k.IzinJawab), "Anda tidak punya hak akses menjawab " + k.Judul + ".");
        PeriksaIsian(k.Jawab, nilai);
        if (k.PenjawabPetugas)
        {
            if (!user.IsAdminUtama) nip = user.UserId;
            Wajib(nip.Length > 0, "Petugas apoteker belum dipilih.");
        }

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var kolom = k.Konsultasi ? "tanggal,kd_dokter_dikonsuli" : "tanggal";
        var permintaan = await db.FirstAsync($"SELECT {kolom} FROM {k.Tabel} WHERE no_permintaan=@p0 FOR UPDATE", nomor);
        Wajib(permintaan is not null, "Permintaan sudah tidak ada.");
        if (k.Konsultasi)
            Wajib(user.IsAdminUtama || permintaan!.S("kd_dokter_dikonsuli") == user.UserId, "Hanya bisa dijawab oleh dokter yang dikonsuli.");
        if (k.PenjawabPetugas)
            Wajib(await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0", nip) == 1, "Penjawab bukan petugas terdaftar.");
        await db.ExecAsync(k.SimpanJawaban, [nomor, waktu, nip, .. nilai.Select(v => v.Trim())]);
        await db.CommitAsync();
    }

    private async Task BolehDiubahAsync(Db db, Komunikasi k, string nomor)
    {
        var kolom = k.KolomPengirim is null ? "no_permintaan" : k.KolomPengirim;
        var permintaan = await db.FirstAsync($"SELECT {kolom} FROM {k.Tabel} WHERE no_permintaan=@p0 FOR UPDATE", nomor);
        Wajib(permintaan is not null, "Permintaan sudah tidak ada.");
        if (user.IsAdminUtama) return;
        Wajib(await db.CountAsync($"SELECT COUNT(*) FROM {k.TabelJawab} WHERE no_permintaan=@p0", nomor) == 0,
            "Sudah ada jawaban, data tidak bisa diubah atau dihapus.");
        Wajib(k.KolomPengirim is null || permintaan!.S(k.KolomPengirim) == user.UserId,
            "Hanya bisa diubah atau dihapus oleh pengirimnya.");
    }

    private void Periksa(Komunikasi k, PermintaanKomunikasi p)
    {
        Wajib(user.HasPermission(k.Izin), "Anda tidak punya hak akses " + k.Judul + ".");
        Wajib(p.NoRawat.Length > 0, "Pasien belum dipilih.");
        PeriksaIsian(k.Minta, p.Nilai);
        if (!k.Konsultasi) return;
        Wajib(p.Pengirim.Length > 0, k.JudulPengirim + " belum dipilih.");
        Wajib(p.Dikonsuli.Length > 0, "Dokter yang dikonsuli belum dipilih.");
        Wajib(user.IsAdminUtama || p.Pengirim == user.UserId, k.JudulPengirim + " harus akun yang sedang login.");
        Wajib(p.Pengirim != p.Dikonsuli, "Dokter yang dikonsuli jangan diri sendiri.");
    }

    private static void PeriksaIsian(IsianKomunikasi[] isian, string[] nilai)
    {
        Wajib(isian.Length == nilai.Length, "Isian tidak lengkap.");
        foreach (var (f, v) in isian.Zip(nilai))
        {
            Wajib(!f.Wajib || !string.IsNullOrWhiteSpace(v), f.Label + " masih kosong.");
            Wajib(f.Pilihan is null || f.Pilihan.Contains(v), f.Label + " tidak dikenal.");
            Wajib(f.Maks == 0 || v.Trim().Length <= f.Maks, $"{f.Label} maksimal {f.Maks} karakter.");
        }
    }

    private static object?[] Argumen(string nomor, PermintaanKomunikasi p) =>
        [nomor, p.NoRawat, p.Waktu, p.Pengirim, p.Dikonsuli, .. p.Nilai.Select(v => v.Trim())];

    private static void Wajib(bool syarat, string pesan)
    {
        if (!syarat) throw new InvalidOperationException(pesan);
    }
}
