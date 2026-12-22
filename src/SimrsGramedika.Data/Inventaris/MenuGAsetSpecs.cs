using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

/// <summary>
/// Inventaris aset: InventarisBarang, InventarisKoleksi, InventarisSirkulasi, InventarisPermintaanPerbaikan, InventarisPerbaikan dan
/// InventarisPemeliharaan, serta PengajuanInventaris. Status barang mengikuti Java (Dipinjam, Perbaikan, Ada, Rusak). Beda dari Java: semua perubahan satu transaksi,
/// data yang masih dipakai tidak bisa dihapus (skema akan menghapus turunannya), tanggal kembali kosong disimpan NULL (Java 0000-00-00),
/// barang hanya bisa dipinjam bila masih 'Ada' saat disimpan, dan permintaan perbaikan untuk barang yang sedang dipinjam ditolak.
/// </summary>
internal static class MenuGAsetSpecs
{
    private const string Aset = """
        SELECT i.no_inventaris AS kode,CONCAT_WS(' · ',b.nama_barang,r.nama_ruang,i.status_barang) AS nama
        FROM inventaris i LEFT JOIN inventaris_barang b ON b.kode_barang=i.kode_barang
        LEFT JOIN inventaris_ruang r ON r.id_ruang=i.id_ruang ORDER BY b.nama_barang,i.no_inventaris
        """;
    private const string Petugas = "SELECT nip AS kode,nama FROM petugas WHERE status='1' ORDER BY nama";
    private const string Pegawai = "SELECT nik AS kode,nama FROM pegawai WHERE stts_aktif<>'KELUAR' ORDER BY nama";
    private static readonly string[] Pelaksana = ["Teknisi Rumah Sakit", "Teknisi Rujukan", "Pihak ke III"];

    private static MasterField Cari(string col, string label, string table, string kode, string nama) =>
        new(col, label, FieldKind.Lookup, LookupSql: $"SELECT {kode} AS kode,{nama} AS nama FROM {table} ORDER BY {nama}", Required: true);

    private static async Task<string> StatusAsync(Db db, object? no) =>
        await db.StrAsync("SELECT status_barang FROM inventaris WHERE no_inventaris=@p0 FOR UPDATE", no) is { Length: > 0 } s
            ? s : throw new InvalidOperationException("Barang inventaris tidak ditemukan.");

    private static Task SetStatusAsync(Db db, object? no, string status) =>
        db.ExecAsync("UPDATE inventaris SET status_barang=@p0 WHERE no_inventaris=@p1", status, no);

    private static async Task TolakBilaDipakaiAsync(Db db, object? kunci, string kolom, string pesan, params string[] tabel)
    {
        foreach (var t in tabel)
            if (await db.CountAsync($"SELECT COUNT(*) FROM {t} WHERE {kolom}=@p0", kunci) > 0) throw new InvalidOperationException(pesan);
    }

    private static readonly MasterSpec Barang = new(
        "Barang Inventaris", "inventaris_barang",
        [
            new("kode_barang", "Kode Barang", Key: true, AutoKey: true, MaxLen: 20),
            new("nama_barang", "Nama Barang", MaxLen: 60, Required: true),
            new("jml_barang", "Jumlah", FieldKind.Integer),
            Cari("kode_produsen", "Produsen", "inventaris_produsen", "kode_produsen", "nama_produsen"),
            Cari("id_merk", "Merk", "inventaris_merk", "id_merk", "nama_merk"),
            new("thn_produksi", "Tahun Produksi", FieldKind.Integer) { DefaultFactory = () => (long)DateTime.Today.Year },
            new("isbn", "ISBN", MaxLen: 20),
            Cari("id_kategori", "Kategori", "inventaris_kategori", "id_kategori", "nama_kategori"),
            Cari("id_jenis", "Jenis", "inventaris_jenis", "id_jenis", "nama_jenis"),
        ],
        """
        SELECT b.kode_barang,b.nama_barang,b.jml_barang,b.kode_produsen,b.id_merk,CAST(b.thn_produksi AS UNSIGNED) AS thn_produksi,b.isbn,
               b.id_kategori,b.id_jenis,p.nama_produsen,m.nama_merk,k.nama_kategori,j.nama_jenis
        FROM inventaris_barang b
        LEFT JOIN inventaris_produsen p ON p.kode_produsen=b.kode_produsen
        LEFT JOIN inventaris_merk m ON m.id_merk=b.id_merk
        LEFT JOIN inventaris_kategori k ON k.id_kategori=b.id_kategori
        LEFT JOIN inventaris_jenis j ON j.id_jenis=b.id_jenis
        WHERE CONCAT_WS(' ',b.kode_barang,b.nama_barang,p.nama_produsen,m.nama_merk,k.nama_kategori,j.nama_jenis,b.isbn) LIKE @p0
        ORDER BY b.nama_barang,b.kode_barang
        """,
        [("kode_barang", "Kode Barang"), ("nama_barang", "Nama Barang"), ("jml_barang", "Jumlah"), ("nama_produsen", "Produsen"),
         ("nama_merk", "Merk"), ("thn_produksi", "Tahun Produksi"), ("isbn", "ISBN"), ("nama_kategori", "Kategori"), ("nama_jenis", "Jenis")],
        "SELECT IFNULL(MAX(CONVERT(RIGHT(kode_barang,4),SIGNED)),0) FROM inventaris_barang", 8)
    {
        AutoKeyPrefix = "BI",
        BeforeDelete = (db, k) => TolakBilaDipakaiAsync(db, k["kode_barang"], "kode_barang", "Barang ini sudah punya koleksi inventaris.", "inventaris"),
    };

    private static readonly MasterSpec Koleksi = new(
        "Data Inventaris", "inventaris",
        [
            new("no_inventaris", "No. Inventaris", Key: true, AutoKey: true, MaxLen: 30),
            Cari("kode_barang", "Barang", "inventaris_barang", "kode_barang", "nama_barang"),
            new("asal_barang", "Asal", FieldKind.Choice, Choices: ["Beli", "Bantuan", "Hibah", "-"], Required: true),
            new("tgl_pengadaan", "Tgl. Pengadaan", FieldKind.Date, Required: true),
            new("harga", "Harga", FieldKind.Number),
            new("status_barang", "Status", FieldKind.Choice, Choices: ["Ada", "Rusak", "Hilang", "Perbaikan", "Dipinjam", "-"], Required: true),
            Cari("id_ruang", "Ruang", "inventaris_ruang", "id_ruang", "nama_ruang"),
            new("no_rak", "No. Rak", MaxLen: 3),
            new("no_box", "No. Box", MaxLen: 3),
        ],
        """
        SELECT i.no_inventaris,i.kode_barang,b.nama_barang,i.asal_barang,i.tgl_pengadaan,i.harga,i.status_barang,i.id_ruang,r.nama_ruang,i.no_rak,i.no_box
        FROM inventaris i
        LEFT JOIN inventaris_barang b ON b.kode_barang=i.kode_barang
        LEFT JOIN inventaris_ruang r ON r.id_ruang=i.id_ruang
        WHERE CONCAT_WS(' ',i.no_inventaris,i.kode_barang,b.nama_barang,i.asal_barang,i.status_barang,i.id_ruang,r.nama_ruang,i.no_rak,i.no_box) LIKE @p0
        ORDER BY i.no_inventaris
        """,
        [("no_inventaris", "No. Inventaris"), ("kode_barang", "Kode Barang"), ("nama_barang", "Nama Barang"), ("asal_barang", "Asal"),
         ("tgl_pengadaan", "Tgl. Pengadaan"), ("harga", "Harga"), ("status_barang", "Status"), ("nama_ruang", "Ruang"), ("no_rak", "Rak"), ("no_box", "Box")],
        "SELECT IFNULL(MAX(CONVERT(RIGHT(no_inventaris,5),SIGNED)),0) FROM inventaris", 9)
    {
        AutoKeyPrefix = "I",
        BeforeDelete = (db, k) => TolakBilaDipakaiAsync(db, k["no_inventaris"], "no_inventaris", "Inventaris ini sudah punya riwayat.",
            "inventaris_peminjaman", "permintaan_perbaikan_inventaris", "pemeliharaan_inventaris", "cssd_barang"),
    };

    private static readonly MasterSpec Sirkulasi = new(
        "Sirkulasi Inventaris", "inventaris_peminjaman",
        [
            new("no_inventaris", "Inventaris", FieldKind.Lookup, LookupSql: Aset, Key: true),
            new("peminjam", "Peminjam", MaxLen: 50, Key: true),
            new("tlp", "Telepon", MaxLen: 13),
            new("tgl_pinjam", "Tgl. Pinjam", FieldKind.Date, Key: true),
            new("nip", "Petugas", FieldKind.Lookup, LookupSql: Petugas, Key: true),
        ],
        """
        SELECT s.no_inventaris,b.nama_barang,s.peminjam,s.tlp,s.tgl_pinjam,s.tgl_kembali,s.status_pinjam,s.nip,p.nama AS petugas
        FROM inventaris_peminjaman s
        LEFT JOIN inventaris i ON i.no_inventaris=s.no_inventaris
        LEFT JOIN inventaris_barang b ON b.kode_barang=i.kode_barang
        LEFT JOIN petugas p ON p.nip=s.nip
        WHERE CONCAT_WS(' ',s.no_inventaris,b.nama_barang,s.peminjam,s.nip,p.nama,s.status_pinjam) LIKE @p0 AND s.tgl_pinjam BETWEEN @p1 AND @p2
        ORDER BY s.tgl_pinjam DESC,s.no_inventaris,s.peminjam
        """,
        [("no_inventaris", "No. Inventaris"), ("nama_barang", "Nama Barang"), ("peminjam", "Peminjam"), ("tlp", "Telepon"),
         ("tgl_pinjam", "Tgl. Pinjam"), ("tgl_kembali", "Tgl. Kembali"), ("status_pinjam", "Status"), ("petugas", "Petugas")])
    {
        Period = PeriodFilter.DateRange,
        CanEdit = false,
        Hint = "Simpan = meminjamkan (barang harus berstatus Ada). Pilih baris lalu Kembalikan untuk menerima barangnya.",
        ComputedColumns = ["status_pinjam"],
        BeforeSave = async (db, v, _) =>
        {
            if (await StatusAsync(db, v["no_inventaris"]) is var s && s != "Ada") throw new InvalidOperationException($"Barang berstatus {s}.");
            v["status_pinjam"] = "Masih Dipinjam";
            await SetStatusAsync(db, v["no_inventaris"], "Dipinjam");
        },
        BeforeDelete = async (db, k) =>
        {
            if (await db.CountAsync("SELECT COUNT(*) FROM inventaris_peminjaman WHERE no_inventaris=@p0 AND peminjam=@p1 AND tgl_pinjam=@p2 AND nip=@p3 AND status_pinjam='Masih Dipinjam'",
                    k["no_inventaris"], k["peminjam"], k["tgl_pinjam"], k["nip"]) > 0)
                throw new InvalidOperationException("Barang belum kembali; data belum bisa dihapus.");
        },
        Actions =
        [
            new("Kembalikan", "", "Terima kembali barang ini?", Handler: async (settings, k, _) =>
            {
                await using var db = await Db.OpenAsync(settings);
                await db.BeginAsync();
                var n = await db.ExecAsync("UPDATE inventaris_peminjaman SET tgl_kembali=CURDATE(),status_pinjam='Sudah Kembali' WHERE no_inventaris=@p0 AND peminjam=@p1 AND tgl_pinjam=@p2 AND nip=@p3 AND status_pinjam='Masih Dipinjam'",
                    k["no_inventaris"], k["peminjam"], k["tgl_pinjam"], k["nip"]);
                if (n != 1) throw new InvalidOperationException("Peminjaman ini sudah dikembalikan.");
                await SetStatusAsync(db, k["no_inventaris"], "Ada");
                await db.CommitAsync();
            }),
        ],
    };

    private static readonly MasterSpec Permintaan = new(
        "Permintaan Perbaikan Inventaris", "permintaan_perbaikan_inventaris",
        [
            new("no_permintaan", "No. Permintaan", Key: true, AutoKey: true, MaxLen: 15),
            new("no_inventaris", "Inventaris", FieldKind.Lookup, LookupSql: Aset, Required: true),
            new("nik", "Yang Meminta", FieldKind.Lookup, LookupSql: Pegawai, Required: true),
            new("tanggal", "Waktu", FieldKind.DateTime),
            new("deskripsi_kerusakan", "Deskripsi Kerusakan", FieldKind.Memo, MaxLen: 300, Required: true),
        ],
        """
        SELECT q.no_permintaan,q.tanggal,q.no_inventaris,b.nama_barang,r.nama_ruang,q.nik,p.nama AS pemohon,q.deskripsi_kerusakan
        FROM permintaan_perbaikan_inventaris q
        LEFT JOIN inventaris i ON i.no_inventaris=q.no_inventaris
        LEFT JOIN inventaris_barang b ON b.kode_barang=i.kode_barang
        LEFT JOIN inventaris_ruang r ON r.id_ruang=i.id_ruang
        LEFT JOIN pegawai p ON p.nik=q.nik
        WHERE CONCAT_WS(' ',q.no_permintaan,q.no_inventaris,b.nama_barang,r.nama_ruang,q.nik,p.nama,q.deskripsi_kerusakan) LIKE @p0 AND q.tanggal BETWEEN @p1 AND @p2
        ORDER BY q.tanggal DESC,q.no_permintaan DESC
        """,
        [("no_permintaan", "No. Permintaan"), ("tanggal", "Waktu"), ("no_inventaris", "No. Inventaris"), ("nama_barang", "Nama Barang"),
         ("nama_ruang", "Ruang"), ("pemohon", "Pemohon"), ("deskripsi_kerusakan", "Deskripsi Kerusakan")],
        "SELECT IFNULL(MAX(CONVERT(RIGHT(no_permintaan,3),SIGNED)),0) FROM permintaan_perbaikan_inventaris WHERE DATE(tanggal)=@p0", 3)
    {
        Period = PeriodFilter.DateRange,
        AutoKeyPrefix = "PPI{0:yyyyMMdd}",
        AutoKeyDateField = "tanggal",
        CanDelete = false,
        BeforeSave = async (db, v, keys) =>
        {
            var lama = keys is null ? null : await db.StrAsync("SELECT no_inventaris FROM permintaan_perbaikan_inventaris WHERE no_permintaan=@p0", keys["no_permintaan"]);
            var baru = Convert.ToString(v["no_inventaris"]);
            if (lama == baru) return;
            if (await StatusAsync(db, baru) == "Dipinjam") throw new InvalidOperationException("Barang sedang dipinjam.");
            if (!string.IsNullOrEmpty(lama)) await SetStatusAsync(db, lama, "Ada");
            await SetStatusAsync(db, baru, "Perbaikan");
        },
        Actions =
        [
            // Java: petugas biasa hanya boleh menghapus permintaannya sendiri.
            new("Hapus Permintaan", "", "Hapus permintaan ini?", Handler: async (settings, k, petugas) =>
            {
                await using var db = await Db.OpenAsync(settings);
                await db.BeginAsync();
                var q = await db.FirstAsync("SELECT nik,no_inventaris FROM permintaan_perbaikan_inventaris WHERE no_permintaan=@p0 FOR UPDATE", k["no_permintaan"])
                    ?? throw new InvalidOperationException("Permintaan sudah tidak ada.");
                if (petugas != "Admin Utama" && petugas != q.S("nik")) throw new InvalidOperationException("Harus dihapus oleh yang meminta perbaikan.");
                await TolakBilaDipakaiAsync(db, k["no_permintaan"], "no_permintaan", "Permintaan ini sudah punya data perbaikan.", "perbaikan_inventaris");
                await db.ExecAsync("DELETE FROM permintaan_perbaikan_inventaris WHERE no_permintaan=@p0", k["no_permintaan"]);
                await SetStatusAsync(db, q.S("no_inventaris"), "Ada");
                await db.CommitAsync();
            }),
        ],
    };

    private const string AsetPermintaan = "SELECT no_inventaris FROM permintaan_perbaikan_inventaris WHERE no_permintaan=@p0";

    private static readonly MasterSpec Perbaikan = new(
        "Perbaikan Inventaris", "perbaikan_inventaris",
        [
            new("no_permintaan", "Permintaan", FieldKind.Lookup, Key: true, LookupSql: """
                SELECT q.no_permintaan AS kode,CONCAT_WS(' · ',b.nama_barang,q.deskripsi_kerusakan) AS nama
                FROM permintaan_perbaikan_inventaris q LEFT JOIN inventaris i ON i.no_inventaris=q.no_inventaris
                LEFT JOIN inventaris_barang b ON b.kode_barang=i.kode_barang ORDER BY q.tanggal DESC
                """),
            new("tanggal", "Tgl. Perbaikan", FieldKind.Date, Required: true),
            new("uraian_kegiatan", "Uraian Kegiatan", FieldKind.Memo, MaxLen: 255, Required: true),
            new("nip", "Petugas", FieldKind.Lookup, LookupSql: Petugas, Required: true),
            new("pelaksana", "Pelaksana", FieldKind.Choice, Choices: Pelaksana, Required: true),
            new("biaya", "Biaya", FieldKind.Number),
            new("keterangan", "Keterangan", MaxLen: 255, Required: true),
            new("status", "Hasil", FieldKind.Choice, Choices: ["Bisa Diperbaiki", "Tidak Bisa Diperbaiki"], Required: true),
        ],
        """
        SELECT x.no_permintaan,x.tanggal,q.no_inventaris,b.nama_barang,x.uraian_kegiatan,x.nip,p.nama AS petugas,x.pelaksana,x.biaya,x.keterangan,x.status
        FROM perbaikan_inventaris x
        LEFT JOIN permintaan_perbaikan_inventaris q ON q.no_permintaan=x.no_permintaan
        LEFT JOIN inventaris i ON i.no_inventaris=q.no_inventaris
        LEFT JOIN inventaris_barang b ON b.kode_barang=i.kode_barang
        LEFT JOIN petugas p ON p.nip=x.nip
        WHERE CONCAT_WS(' ',x.no_permintaan,q.no_inventaris,b.nama_barang,x.nip,p.nama,x.pelaksana,x.uraian_kegiatan,x.keterangan,x.status) LIKE @p0
          AND x.tanggal BETWEEN @p1 AND @p2
        ORDER BY x.tanggal DESC,x.no_permintaan DESC
        """,
        [("no_permintaan", "No. Permintaan"), ("tanggal", "Tgl. Perbaikan"), ("no_inventaris", "No. Inventaris"), ("nama_barang", "Nama Barang"),
         ("uraian_kegiatan", "Uraian Kegiatan"), ("petugas", "Petugas"), ("pelaksana", "Pelaksana"), ("biaya", "Biaya"), ("keterangan", "Keterangan"), ("status", "Hasil")])
    {
        Period = PeriodFilter.DateRange,
        BeforeSave = async (db, v, keys) =>
        {
            var no = await db.StrAsync(AsetPermintaan, v["no_permintaan"]);
            if (keys is not null && !Equals(keys["no_permintaan"], v["no_permintaan"])) throw new InvalidOperationException("Permintaan tidak bisa diganti; hapus lalu buat lagi.");
            await StatusAsync(db, no);
            await SetStatusAsync(db, no, Convert.ToString(v["status"]) == "Bisa Diperbaiki" ? "Ada" : "Rusak");
        },
        BeforeDelete = async (db, k) => await SetStatusAsync(db, await db.StrAsync(AsetPermintaan, k["no_permintaan"]), "Perbaikan"),
    };

    private static readonly MasterSpec Pemeliharaan = new(
        "Pemeliharaan Inventaris", "pemeliharaan_inventaris",
        [
            new("no_inventaris", "Inventaris", FieldKind.Lookup, LookupSql: Aset, Key: true),
            new("tanggal", "Tanggal", FieldKind.Date, Key: true),
            new("uraian_kegiatan", "Uraian Kegiatan", FieldKind.Memo, MaxLen: 255, Required: true),
            new("nip", "Petugas", FieldKind.Lookup, LookupSql: Petugas, Required: true),
            new("pelaksana", "Pelaksana", FieldKind.Choice, Choices: Pelaksana, Required: true),
            new("biaya", "Biaya", FieldKind.Number),
            new("jenis_pemeliharaan", "Jenis", FieldKind.Choice, Choices: ["Running Maintenance", "Shut Down Maintenance", "Emergency Maintenance"], Required: true),
        ],
        """
        SELECT x.no_inventaris,x.tanggal,b.nama_barang,r.nama_ruang,x.uraian_kegiatan,x.nip,p.nama AS petugas,x.pelaksana,x.biaya,x.jenis_pemeliharaan
        FROM pemeliharaan_inventaris x
        LEFT JOIN inventaris i ON i.no_inventaris=x.no_inventaris
        LEFT JOIN inventaris_barang b ON b.kode_barang=i.kode_barang
        LEFT JOIN inventaris_ruang r ON r.id_ruang=i.id_ruang
        LEFT JOIN petugas p ON p.nip=x.nip
        WHERE CONCAT_WS(' ',x.no_inventaris,b.nama_barang,r.nama_ruang,x.nip,p.nama,x.pelaksana,x.uraian_kegiatan,x.jenis_pemeliharaan) LIKE @p0
          AND x.tanggal BETWEEN @p1 AND @p2
        ORDER BY x.tanggal DESC,x.no_inventaris
        """,
        [("no_inventaris", "No. Inventaris"), ("tanggal", "Tanggal"), ("nama_barang", "Nama Barang"), ("nama_ruang", "Ruang"),
         ("uraian_kegiatan", "Uraian Kegiatan"), ("petugas", "Petugas"), ("pelaksana", "Pelaksana"), ("biaya", "Biaya"), ("jenis_pemeliharaan", "Jenis")])
    { Period = PeriodFilter.DateRange };

    private static readonly MasterSpec Pengajuan = new(
        "Pengajuan Aset/Inventaris", "pengajuan_inventaris",
        [
            new("no_pengajuan", "No. Pengajuan", Key: true, AutoKey: true, MaxLen: 20),
            new("tanggal", "Tanggal", FieldKind.Date, Required: true),
            new("nik", "Yang Mengajukan", FieldKind.Lookup, LookupSql: Pegawai, Required: true),
            new("urgensi", "Urgensi", FieldKind.Choice, Choices: ["Cito", "Emergensi", "Biasa"], Required: true),
            new("latar_belakang", "Latar Belakang", FieldKind.Memo, MaxLen: 200, Required: true),
            new("nama_barang", "Nama Barang", MaxLen: 70, Required: true),
            new("spesifikasi", "Spesifikasi", FieldKind.Memo, MaxLen: 200, Required: true),
            new("jumlah", "Jumlah", FieldKind.Number),
            new("harga", "Harga", FieldKind.Number),
            new("keterangan", "Keterangan", MaxLen: 70, Required: true),
            new("nik_pj", "P.J. Terkait", FieldKind.Lookup, LookupSql: Pegawai, Required: true),
        ],
        """
        SELECT x.no_pengajuan,x.tanggal,x.nik,p.nama AS pemohon,x.urgensi,x.latar_belakang,x.nama_barang,x.spesifikasi,x.jumlah,x.harga,x.total,
               x.keterangan,x.nik_pj,j.nama AS pj,x.status
        FROM pengajuan_inventaris x LEFT JOIN pegawai p ON p.nik=x.nik LEFT JOIN pegawai j ON j.nik=x.nik_pj
        WHERE CONCAT_WS(' ',x.no_pengajuan,p.nama,j.nama,x.nama_barang,x.spesifikasi,x.keterangan,x.status) LIKE @p0 AND x.tanggal BETWEEN @p1 AND @p2
        ORDER BY x.tanggal DESC,x.no_pengajuan DESC
        """,
        [("no_pengajuan", "No. Pengajuan"), ("tanggal", "Tanggal"), ("pemohon", "Pengaju"), ("urgensi", "Urgensi"), ("nama_barang", "Nama Barang"),
         ("jumlah", "Jumlah"), ("harga", "Harga"), ("total", "Total"), ("pj", "P.J. Terkait"), ("status", "Status"), ("keterangan", "Keterangan")],
        "SELECT IFNULL(MAX(CONVERT(RIGHT(no_pengajuan,3),SIGNED)),0) FROM pengajuan_inventaris WHERE tanggal=@p0", 3)
    {
        Period = PeriodFilter.DateRange,
        AutoKeyPrefix = "PI{0:yyyyMMdd}",
        AutoKeyDateField = "tanggal",
        ComputedColumns = ["total", "status"],
        BeforeSave = async (db, v, keys) =>
        {
            var jumlah = Convert.ToDouble(v["jumlah"]);
            var harga = Convert.ToDouble(v["harga"]);
            if (!(jumlah > 0) || harga < 0) throw new ArgumentException("Jumlah harus lebih dari 0 dan harga tidak boleh negatif.");
            v["total"] = jumlah * harga;
            var status = keys is null ? "Proses Pengajuan" : await db.StrAsync("SELECT status FROM pengajuan_inventaris WHERE no_pengajuan=@p0 FOR UPDATE", keys["no_pengajuan"]);
            if (status != "Proses Pengajuan") throw new InvalidOperationException($"Pengajuan sudah {status}; kembalikan ke proses dulu untuk mengubahnya.");
            v["status"] = status;
        },
        Actions = [StatusPengajuan("Setujui", "Disetujui"), StatusPengajuan("Tolak", "Ditolak"), StatusPengajuan("Kembalikan ke Proses", "Proses Pengajuan")],
    };

    // Java: status hanya boleh diubah Admin Utama atau P.J. terkait yang sedang login.
    private static MasterAction StatusPengajuan(string label, string status) => new(label, "", $"{label} pengajuan ini?", Handler: async (settings, k, petugas) =>
    {
        await using var db = await Db.OpenAsync(settings);
        var pj = await db.StrAsync("SELECT nik_pj FROM pengajuan_inventaris WHERE no_pengajuan=@p0", k["no_pengajuan"]);
        if (petugas != "Admin Utama" && petugas != pj) throw new InvalidOperationException("Harus oleh P.J. terkait sesuai user login.");
        await db.ExecAsync("UPDATE pengajuan_inventaris SET status=@p0 WHERE no_pengajuan=@p1", status, k["no_pengajuan"]);
    });

    public static readonly IReadOnlyDictionary<string, MasterSpec> Masters = new Dictionary<string, MasterSpec>
    {
        ["btnBarangInventaris"] = Barang,
        ["btnInventaris"] = Koleksi,
        ["btnSirkulasiInventaris"] = Sirkulasi,
        ["btnPermintaanPerbaikanInventaris"] = Permintaan,
        ["btnPerbaikanInventaris"] = Perbaikan,
        ["btnPemeliharaanInventaris"] = Pemeliharaan,
        ["btnPengajuanAsetInventaris"] = Pengajuan,
    };
}
