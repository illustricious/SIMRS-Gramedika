using SimrsGramedika.Config;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.Data.Utd;

namespace SimrsGramedika.Data.Master;

/// <summary>
/// Data rujukan dan "Data Sampah" yang di Khanza dibuka dari jendela induknya. Kunci = tile induk; layar induk menampilkan
/// satu tombol per spesifikasi. Beda dari Java: hapus permanen ditolak bila data masih dirujuk tabel lain (Java ikut
/// menghapus datanya lewat CASCADE).
/// </summary>
public static class ReferensiTerkait
{
    /// <summary>Tolak bila ada baris di tabel mana pun yang merujuk nilai ini lewat foreign key.</summary>
    public static async Task TolakBilaDirujukAsync(Db db, string tabel, string kolom, object? nilai)
    {
        var rujukan = await db.QueryAsync("""
            SELECT TABLE_NAME AS t,COLUMN_NAME AS c FROM information_schema.KEY_COLUMN_USAGE
            WHERE TABLE_SCHEMA=DATABASE() AND REFERENCED_TABLE_NAME=@p0 AND REFERENCED_COLUMN_NAME=@p1
            """, tabel, kolom);
        foreach (var r in rujukan)
            if (await db.CountAsync($"SELECT COUNT(*) FROM `{r.S("t")}` WHERE `{r.S("c")}`=@p0", nilai) > 0)
                throw new InvalidOperationException($"Data masih dipakai di {r.S("t")} dan tidak dapat dihapus.");
    }

    private static Func<Db, Dictionary<string, object?>, Task> Aman(string tabel, string kolom) =>
        (db, keys) => TolakBilaDirujukAsync(db, tabel, kolom, keys[kolom]);

    private static MasterSpec Sampah(string judul, string tabel, string kunci, string nama, string status = "status") =>
        new(judul, tabel,
            [new(kunci, "Kode", Key: true), new(nama, "Nama")],
            $"SELECT {kunci},{nama} FROM `{tabel}` WHERE {status}='0' AND CONCAT_WS(' ',{kunci},{nama}) LIKE @p0 ORDER BY {nama},{kunci}",
            [(kunci, "Kode"), (nama, "Nama")])
        {
            CanInsert = false, CanEdit = false,
            BeforeDelete = async (db, keys) =>
            {
                if (await db.CountAsync($"SELECT COUNT(*) FROM `{tabel}` WHERE {kunci}=@p0 AND {status}='0' FOR UPDATE", keys[kunci]) != 1)
                    throw new InvalidOperationException("Data sudah aktif kembali atau sudah dihapus.");
                await TolakBilaDirujukAsync(db, tabel, kunci, keys[kunci]);
            },
            Actions = [new("Pulihkan", $"UPDATE `{tabel}` SET {status}='1' WHERE {kunci}=@p0 AND {status}='0'", "Pulihkan data terpilih?")],
            Hint = "Data yang sudah dinonaktifkan. Hapus bersifat permanen.",
        };

    private static MasterSpec Sederhana(string judul, string tabel, string kunci, int panjang, string nama, int panjangNama) =>
        new(judul, tabel,
            [new(kunci, "Kode", MaxLen: panjang, Key: true), new(nama, "Nama", MaxLen: panjangNama, Required: true)],
            $"SELECT {kunci},{nama} FROM `{tabel}` WHERE CONCAT_WS(' ',{kunci},{nama}) LIKE @p0 ORDER BY {nama},{kunci}",
            [(kunci, "Kode"), (nama, "Nama")])
        { BeforeDelete = Aman(tabel, kunci), Hint = "Data yang masih dipakai tidak dapat dihapus." };

    private static MasterSpec Wilayah(string judul, string tabel, string kunci, string nama) =>
        new(judul, tabel,
            [new(kunci, "Kode", Key: true), new(nama, "Nama")],
            $"SELECT {kunci},{nama} FROM `{tabel}` WHERE {nama} LIKE @p0 ORDER BY {nama} LIMIT 500",
            [(kunci, "Kode"), (nama, "Nama")])
        { CanInsert = false, CanEdit = false, BeforeDelete = Aman(tabel, kunci), Hint = "Hanya wilayah yang tidak dipakai data mana pun yang dapat dihapus." };

    private static readonly string[] Aktif = ["1", "0"];

    private static readonly MasterSpec Bangsal = new("Bangsal/Ruang", "bangsal",
        [new("kd_bangsal", "Kode", MaxLen: 5, Key: true), new("nm_bangsal", "Nama Bangsal", MaxLen: 30, Required: true),
         new("status", "Aktif (1/0)", FieldKind.Choice, Choices: Aktif, Required: true) { Default = "1" }],
        "SELECT kd_bangsal,nm_bangsal,status FROM bangsal WHERE CONCAT_WS(' ',kd_bangsal,nm_bangsal) LIKE @p0 ORDER BY status DESC,nm_bangsal",
        [("kd_bangsal", "Kode"), ("nm_bangsal", "Bangsal"), ("status", "Aktif")])
    { CanDelete = false, Hint = "Bangsal tidak dihapus dari sini; ubah Aktif menjadi 0, lalu kelola di Data Sampah." };

    private static readonly MasterSpec Poliklinik = new("Poliklinik", "poliklinik",
        [new("kd_poli", "Kode", MaxLen: 5, Key: true), new("nm_poli", "Nama Poli", MaxLen: 50, Required: true),
         new("registrasi", "Biaya Registrasi Baru", FieldKind.Number), new("registrasilama", "Biaya Registrasi Lama", FieldKind.Number),
         new("status", "Aktif (1/0)", FieldKind.Choice, Choices: Aktif, Required: true) { Default = "1" }],
        "SELECT kd_poli,nm_poli,registrasi,registrasilama,status FROM poliklinik WHERE CONCAT_WS(' ',kd_poli,nm_poli) LIKE @p0 ORDER BY status DESC,nm_poli",
        [("kd_poli", "Kode"), ("nm_poli", "Poliklinik"), ("registrasi", "Reg. Baru"), ("registrasilama", "Reg. Lama"), ("status", "Aktif")])
    { CanDelete = false };

    private static readonly MasterSpec KategoriPenyakit = new("Kategori Penyakit", "kategori_penyakit",
        [new("kd_ktg", "Kode", MaxLen: 8, Key: true), new("nm_kategori", "Nama Kategori", MaxLen: 30, Required: true), new("ciri_umum", "Ciri Umum", FieldKind.Memo, MaxLen: 200)],
        "SELECT kd_ktg,nm_kategori,ciri_umum FROM kategori_penyakit WHERE CONCAT_WS(' ',kd_ktg,nm_kategori,ciri_umum) LIKE @p0 ORDER BY nm_kategori",
        [("kd_ktg", "Kode"), ("nm_kategori", "Kategori"), ("ciri_umum", "Ciri Umum")])
    { BeforeDelete = Aman("kategori_penyakit", "kd_ktg") };

    private static readonly MasterSpec ObatOperasi = new("Obat/BHP Operasi", "obatbhp_ok",
        [new("kd_obat", "Kode", MaxLen: 15, Key: true), new("nm_obat", "Nama Obat/BHP", MaxLen: 50, Required: true),
         new("kode_sat", "Satuan", FieldKind.Lookup, Required: true, LookupSql: "SELECT kode_sat AS kode,satuan AS nama FROM kodesatuan ORDER BY satuan"),
         new("hargasatuan", "Harga Satuan", FieldKind.Number)],
        "SELECT kd_obat,nm_obat,kode_sat,hargasatuan FROM obatbhp_ok WHERE CONCAT_WS(' ',kd_obat,nm_obat) LIKE @p0 ORDER BY nm_obat",
        [("kd_obat", "Kode"), ("nm_obat", "Obat/BHP"), ("kode_sat", "Satuan"), ("hargasatuan", "Harga")])
    { CanDelete = false };

    private const string Rekening = "SELECT kd_rek AS kode,nm_rek AS nama FROM rekening ORDER BY kd_rek";

    private static readonly MasterSpec SubRekening = new("Sub Rekening", "subrekening",
        [new("kd_rek2", "Rekening Anak", FieldKind.Lookup, Key: true, LookupSql: Rekening),
         new("kd_rek", "Rekening Induk", FieldKind.Lookup, Required: true, LookupSql: Rekening)],
        """
        SELECT s.kd_rek2,a.nm_rek AS anak,s.kd_rek,i.nm_rek AS induk FROM subrekening s
        LEFT JOIN rekening a ON a.kd_rek=s.kd_rek2 LEFT JOIN rekening i ON i.kd_rek=s.kd_rek
        WHERE CONCAT_WS(' ',s.kd_rek2,a.nm_rek,s.kd_rek,i.nm_rek) LIKE @p0 ORDER BY s.kd_rek,s.kd_rek2
        """,
        [("kd_rek", "Kode Induk"), ("induk", "Induk"), ("kd_rek2", "Kode Anak"), ("anak", "Anak")])
    {
        CanEdit = false,
        BeforeSave = (_, v, _) => Equals(v["kd_rek"], v["kd_rek2"])
            ? throw new ArgumentException("Induk dan anak tidak boleh sama.") : Task.CompletedTask,
    };

    private const string Penjab = "SELECT kd_pj AS kode,png_jawab AS nama FROM penjab ORDER BY png_jawab";

    private static readonly MasterSpec Kerjasama = new("Dokumen Kerja Sama Asuransi", "penjab_dokumen_kerjasama",
        [new("kd_pj", "Cara Bayar", FieldKind.Lookup, Key: true, LookupSql: Penjab), new("kerjasama_berakhir", "Berakhir", FieldKind.Date, Required: true),
         new("photo", "Alamat Berkas", MaxLen: 500)],
        """
        SELECT d.kd_pj,p.png_jawab,d.kerjasama_berakhir,d.photo FROM penjab_dokumen_kerjasama d LEFT JOIN penjab p ON p.kd_pj=d.kd_pj
        WHERE CONCAT_WS(' ',d.kd_pj,p.png_jawab) LIKE @p0 ORDER BY d.kerjasama_berakhir
        """,
        [("kd_pj", "Kode"), ("png_jawab", "Cara Bayar"), ("kerjasama_berakhir", "Berakhir"), ("photo", "Berkas")]);

    // Sandi portal perusahaan disimpan terenkripsi dengan kunci yang sama seperti Khanza, supaya tetap terbaca di sana.
    private static readonly MasterSpec SandiPerusahaan = new("Password Perusahaan", "password_perusahaan_pasien",
        [new("kode_perusahaan", "Perusahaan", FieldKind.Lookup, Key: true,
             LookupSql: "SELECT kode_perusahaan AS kode,nama_perusahaan AS nama FROM perusahaan_pasien ORDER BY nama_perusahaan"),
         new("password", "Password Baru", MaxLen: 100, Required: true)],
        """
        SELECT s.kode_perusahaan,p.nama_perusahaan,'' AS password FROM password_perusahaan_pasien s
        LEFT JOIN perusahaan_pasien p ON p.kode_perusahaan=s.kode_perusahaan
        WHERE CONCAT_WS(' ',s.kode_perusahaan,p.nama_perusahaan) LIKE @p0 ORDER BY p.nama_perusahaan
        """,
        [("kode_perusahaan", "Kode"), ("nama_perusahaan", "Perusahaan")])
    {
        BeforeSave = async (db, v, _) => v["password"] = await db.ScalarAsync("SELECT AES_ENCRYPT(@p0,'windi')", v["password"]),
    };

    private static readonly MasterSpec Instansi = new("Identitas Instansi", "setting",
        [new("nama_instansi", "Nama Instansi", MaxLen: 60, Key: true), new("alamat_instansi", "Alamat", MaxLen: 150),
         new("kabupaten", "Kabupaten", MaxLen: 30), new("propinsi", "Provinsi", MaxLen: 30), new("kontak", "Kontak", MaxLen: 50, Required: true),
         new("email", "Email", MaxLen: 50, Required: true), new("aktifkan", "Aktifkan", FieldKind.Choice, Choices: ["Yes", "No"], Required: true),
         new("kode_ppk", "Kode PPK", MaxLen: 15), new("kode_ppkinhealth", "Kode PPK Inhealth", MaxLen: 15), new("kode_ppkkemenkes", "Kode PPK Kemenkes", MaxLen: 15)],
        """
        SELECT nama_instansi,alamat_instansi,kabupaten,propinsi,kontak,email,aktifkan,kode_ppk,kode_ppkinhealth,kode_ppkkemenkes FROM setting
        WHERE nama_instansi LIKE @p0 ORDER BY nama_instansi
        """,
        [("nama_instansi", "Instansi"), ("alamat_instansi", "Alamat"), ("kabupaten", "Kabupaten"), ("aktifkan", "Aktif")])
    {
        // Kolom logo wajib di skema: instansi baru diberi logo kosong, saat ubah tidak disentuh.
        ComputedColumns = ["logo"],
        BeforeSave = (_, v, keys) =>
        {
            if (keys is null) v["logo"] = Array.Empty<byte>();
            return Task.CompletedTask;
        },
        Hint = "Logo dan wallpaper tidak diubah dari layar ini. Instansi baru dibuat dengan logo kosong.",
    };

    // Pengaturan rekening jurnal: satu baris per tabel set_akun*, seperti tab di DlgPengaturanRekening.
    private static MasterSpec Akun(string judul, string tabel)
    {
        var kolom = MenuKAccountColumns.Tables.Single(t => t.Table == tabel).Columns;
        return new(judul, tabel,
            [.. kolom.Select(c => new MasterField(c, c.Replace('_', ' '), FieldKind.Lookup, LookupSql: Rekening))],
            $"SELECT * FROM `{tabel}` LIMIT 2", [])
        {
            Singleton = true,
            BeforeSave = async (db, v, _) =>
            {
                var wajib = (await db.QueryAsync(
                        "SELECT COLUMN_NAME AS c FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME=@p0 AND IS_NULLABLE='NO'", tabel))
                    .Select(r => r.S("c")).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var c in kolom)
                {
                    if (v.GetValueOrDefault(c) is string s && s.Trim().Length > 0) continue;
                    if (wajib.Contains(c)) throw new ArgumentException($"{c.Replace('_', ' ')} wajib diisi.");
                    v[c] = null;
                }
            },
            Hint = "Rekening yang dipakai jurnal otomatis. Perubahan berlaku untuk transaksi berikutnya.",
        };
    }

    private static readonly string[] KolomMatrik =
    [
        "pendapatan_tindakan", "beban_jasa_dokter", "utang_jasa_dokter", "beban_jasa_paramedis", "utang_jasa_paramedis", "beban_kso", "utang_kso",
        "hpp_persediaan", "persediaan_bhp", "beban_jasa_sarana", "utang_jasa_sarana", "beban_menejemen", "utang_menejemen",
    ];

    private static MasterSpec Matrik(string judul, string tabel, string tindakan) =>
        new(judul, tabel,
            [new("kd_jenis_prw", "Tindakan", FieldKind.Lookup, Key: true,
                 LookupSql: $"SELECT kd_jenis_prw AS kode,nm_perawatan AS nama FROM `{tindakan}` WHERE status='1' ORDER BY nm_perawatan"),
             .. KolomMatrik.Select(c => new MasterField(c, c.Replace('_', ' '), FieldKind.Lookup, Required: true, LookupSql: Rekening))],
            $"""
            SELECT m.*,t.nm_perawatan FROM `{tabel}` m LEFT JOIN `{tindakan}` t ON t.kd_jenis_prw=m.kd_jenis_prw
            WHERE CONCAT_WS(' ',m.kd_jenis_prw,t.nm_perawatan) LIKE @p0 ORDER BY t.nm_perawatan LIMIT 500
            """,
            [("kd_jenis_prw", "Kode"), ("nm_perawatan", "Tindakan"), ("pendapatan_tindakan", "Rek. Pendapatan")])
        { Hint = "Rekening khusus per tindakan." };

    private static MasterSpec Template(string judul, string tabel, string tindakan, MasterField[] isi, string[] bagian) =>
        new(judul, tabel,
            [new("id_template", "No. Template", Key: true, AutoKey: true),
             new("kd_jenis_prw", "Pemeriksaan Induk", FieldKind.Lookup, Required: true,
                 LookupSql: $"SELECT kd_jenis_prw AS kode,nm_perawatan AS nama FROM `{tindakan}` WHERE status='1' ORDER BY nm_perawatan"),
             .. isi, .. bagian.Select(b => new MasterField(b, b.Replace('_', ' '), FieldKind.Number)), new("urut", "Urutan", FieldKind.Number)],
            $"""
            SELECT m.*,t.nm_perawatan FROM `{tabel}` m LEFT JOIN `{tindakan}` t ON t.kd_jenis_prw=m.kd_jenis_prw
            WHERE CONCAT_WS(' ',m.kd_jenis_prw,t.nm_perawatan,m.pemeriksaan) LIKE @p0 ORDER BY t.nm_perawatan,m.urut LIMIT 1000
            """,
            [("nm_perawatan", "Pemeriksaan Induk"), ("pemeriksaan", "Item"), ("urut", "Urut"), ("biaya_item", "Biaya Item")],
            AutoKeySql: $"SELECT IFNULL(MAX(id_template),0) FROM `{tabel}`", AutoKeyLen: 1, TotalColumn: "biaya_item", TotalOf: bagian)
        {
            BeforeDelete = Aman(tabel, "id_template"),
            Hint = "Biaya item = jumlah seluruh bagian. Item yang sudah dipakai hasil pemeriksaan tidak dapat dihapus.",
        };

    private static readonly MasterSpec TemplateLab = Template("Template Pemeriksaan Lab", "template_laboratorium", "jns_perawatan_lab",
        [new("Pemeriksaan", "Item Pemeriksaan", MaxLen: 200, Required: true), new("satuan", "Satuan", MaxLen: 20),
         new("nilai_rujukan_ld", "Rujukan Lk Dewasa", MaxLen: 30), new("nilai_rujukan_la", "Rujukan Lk Anak", MaxLen: 30),
         new("nilai_rujukan_pd", "Rujukan Pr Dewasa", MaxLen: 30), new("nilai_rujukan_pa", "Rujukan Pr Anak", MaxLen: 30),
         new("method", "Metode", MaxLen: 30)],
        ["bagian_rs", "bhp", "bagian_perujuk", "bagian_dokter", "bagian_laborat", "kso", "menejemen"]);

    private static readonly MasterSpec TemplateUtd = Template("Template Pemeriksaan UTD", "template_utd", "jns_perawatan_utd",
        [new("pemeriksaan", "Item Pemeriksaan", MaxLen: 200, Required: true), new("nilai_rujukan", "Nilai Rujukan", MaxLen: 30)],
        ["bagian_rs", "bhp", "bagian_perujuk", "bagian_dokter", "petugas_utd", "kso", "menejemen"]);

    private static readonly MasterSpec ModalPayment = new("Modal Awal Payment Point", "set_modal_payment",
        [new("modal_awal", "Modal Awal", FieldKind.Number)], "SELECT * FROM set_modal_payment LIMIT 2", [])
    { Singleton = true };

    // Daftar transaksi dengan tombol Batalkan, seperti jendela DlgCari* yang dibuka dari layar inputnya.
    private static MasterSpec Batal(string judul, string tabel, string[] kunci, string sql, (string, string)[] kolom, string konfirmasi,
        Func<DatabaseSettings, Dictionary<string, object?>, string, Task> aksi, string label = "Batalkan Transaksi") =>
        new(judul, tabel, [.. kunci.Select(k => new MasterField(k, k, Key: true))], sql, kolom)
        {
            Period = PeriodFilter.DateRange, CanInsert = false, CanEdit = false, CanDelete = false,
            Actions = [new(label, "", konfirmasi, Handler: aksi)],
        };

    private static readonly MasterSpec BatalPengadaan = Batal("Batalkan Pengadaan", "pembelian", ["no_faktur"],
        """
        SELECT h.no_faktur,h.tgl_beli,s.nama_suplier,h.tagihan FROM pembelian h LEFT JOIN datasuplier s ON s.kode_suplier=h.kode_suplier
        WHERE h.tgl_beli BETWEEN @p1 AND @p2 AND CONCAT_WS(' ',h.no_faktur,s.nama_suplier) LIKE @p0 ORDER BY h.tgl_beli DESC,h.no_faktur DESC LIMIT 1000
        """,
        [("no_faktur", "No.Faktur"), ("tgl_beli", "Tanggal"), ("nama_suplier", "Suplier"), ("tagihan", "Tagihan")],
        "Batalkan pengadaan ini? Stok ditarik kembali dan jurnal dibalik.", FarmasiBatalService.PengadaanAsync);

    private static readonly MasterSpec BatalPenerimaan = Batal("Batalkan Penerimaan", "pemesanan", ["no_faktur"],
        """
        SELECT h.no_faktur,h.tgl_pesan,s.nama_suplier,h.tagihan,h.status FROM pemesanan h LEFT JOIN datasuplier s ON s.kode_suplier=h.kode_suplier
        WHERE h.tgl_pesan BETWEEN @p1 AND @p2 AND CONCAT_WS(' ',h.no_faktur,h.no_order,s.nama_suplier,h.status) LIKE @p0 ORDER BY h.tgl_pesan DESC,h.no_faktur DESC LIMIT 1000
        """,
        [("no_faktur", "No.Faktur"), ("tgl_pesan", "Tanggal"), ("nama_suplier", "Suplier"), ("tagihan", "Tagihan"), ("status", "Status")],
        "Batalkan penerimaan ini? Stok ditarik kembali dan jurnal dibalik.", FarmasiBatalService.PenerimaanAsync);

    private static readonly MasterSpec BatalPenjualan = Batal("Batalkan Penjualan", "penjualan", ["nota_jual"],
        """
        SELECT h.nota_jual,h.tgl_jual,h.nm_pasien,h.status,(SELECT SUM(d.total) FROM detailjual d WHERE d.nota_jual=h.nota_jual) AS total
        FROM penjualan h WHERE h.tgl_jual BETWEEN @p1 AND @p2 AND CONCAT_WS(' ',h.nota_jual,h.nm_pasien,h.status) LIKE @p0
        ORDER BY h.tgl_jual DESC,h.nota_jual DESC LIMIT 1000
        """,
        [("nota_jual", "Nota"), ("tgl_jual", "Tanggal"), ("nm_pasien", "Pembeli"), ("total", "Total"), ("status", "Status")],
        "Batalkan penjualan ini? Stok dikembalikan dan jurnal dibalik.", FarmasiBatalService.PenjualanAsync);

    private static readonly MasterSpec BatalStokKeluar = Batal("Batalkan Stok Keluar", "pengeluaran_obat_bhp", ["no_keluar"],
        """
        SELECT h.no_keluar,h.tanggal,b.nm_bangsal,h.keterangan FROM pengeluaran_obat_bhp h LEFT JOIN bangsal b ON b.kd_bangsal=h.kd_bangsal
        WHERE h.tanggal BETWEEN @p1 AND @p2 AND CONCAT_WS(' ',h.no_keluar,b.nm_bangsal,h.keterangan) LIKE @p0 ORDER BY h.tanggal DESC,h.no_keluar DESC LIMIT 1000
        """,
        [("no_keluar", "No.Keluar"), ("tanggal", "Tanggal"), ("nm_bangsal", "Lokasi"), ("keterangan", "Keterangan")],
        "Batalkan stok keluar ini? Stok dikembalikan dan jurnal dibalik.", FarmasiBatalService.StokKeluarAsync);

    private static readonly MasterSpec HapusPermintaan = Batal("Hapus Permintaan", "permintaan_medis", ["no_permintaan"],
        """
        SELECT h.no_permintaan,h.tanggal,a.nm_bangsal AS peminta,t.nm_bangsal AS tujuan,h.status FROM permintaan_medis h
        LEFT JOIN bangsal a ON a.kd_bangsal=h.kd_bangsal LEFT JOIN bangsal t ON t.kd_bangsal=h.kd_bangsaltujuan
        WHERE h.tanggal BETWEEN @p1 AND @p2 AND CONCAT_WS(' ',h.no_permintaan,a.nm_bangsal,t.nm_bangsal,h.status) LIKE @p0 ORDER BY h.tanggal DESC,h.no_permintaan DESC LIMIT 1000
        """,
        [("no_permintaan", "No.Permintaan"), ("tanggal", "Tanggal"), ("peminta", "Peminta"), ("tujuan", "Tujuan"), ("status", "Status")],
        "Hapus permintaan ini?", FarmasiBatalService.PermintaanAsync, "Hapus Permintaan");

    private static readonly MasterSpec BatalMutasi = Batal("Batalkan Mutasi", "mutasibarang",
        ["kode_brng", "kd_bangsaldari", "kd_bangsalke", "tanggal", "no_batch", "no_faktur"],
        """
        SELECT m.*,b.nama_brng,a.nm_bangsal AS dari,t.nm_bangsal AS ke FROM mutasibarang m LEFT JOIN databarang b ON b.kode_brng=m.kode_brng
        LEFT JOIN bangsal a ON a.kd_bangsal=m.kd_bangsaldari LEFT JOIN bangsal t ON t.kd_bangsal=m.kd_bangsalke
        WHERE m.tanggal>=@p1 AND m.tanggal<DATE_ADD(@p2,INTERVAL 1 DAY) AND CONCAT_WS(' ',m.kode_brng,b.nama_brng,a.nm_bangsal,t.nm_bangsal,m.keterangan) LIKE @p0
        ORDER BY m.tanggal DESC LIMIT 1000
        """,
        [("tanggal", "Waktu"), ("nama_brng", "Barang"), ("jml", "Jumlah"), ("dari", "Dari"), ("ke", "Ke"), ("no_batch", "No.Batch"), ("keterangan", "Keterangan")],
        "Batalkan mutasi ini? Barang kembali ke lokasi asal.", FarmasiBatalService.MutasiAsync);

    private static readonly Dictionary<string, MasterSpec[]> Induk = new()
    {
        ["btnKamar"] = [Bangsal, Sampah("Data Sampah Bangsal", "bangsal", "kd_bangsal", "nm_bangsal"),
            Sampah("Data Sampah Kamar", "kamar", "kd_kamar", "kelas", "statusdata")],
        ["btnTindakanRalan"] = [Sederhana("Kategori Perawatan", "kategori_perawatan", "kd_kategori", 5, "nm_kategori", 30), Poliklinik,
            Sampah("Data Sampah Poliklinik", "poliklinik", "kd_poli", "nm_poli"), Sampah("Data Sampah Tarif Ralan", "jns_perawatan", "kd_jenis_prw", "nm_perawatan")],
        ["btnTindakanRanap"] = [Sampah("Data Sampah Tarif Ranap", "jns_perawatan_inap", "kd_jenis_prw", "nm_perawatan")],
        ["btnTarifLab"] = [TemplateLab, Sampah("Data Sampah Tarif Lab", "jns_perawatan_lab", "kd_jenis_prw", "nm_perawatan")],
        ["btnTarifRadiologi"] = [Sampah("Data Sampah Tarif Radiologi", "jns_perawatan_radiologi", "kd_jenis_prw", "nm_perawatan")],
        ["btnPaketOperasi"] = [ObatOperasi, Sampah("Data Sampah Tarif Operasi", "paket_operasi", "kode_paket", "nm_perawatan")],
        ["btnTarifUtd"] = [TemplateUtd, Sampah("Data Sampah Tarif UTD", "jns_perawatan_utd", "kd_jenis_prw", "nm_perawatan")],
        ["btnCaraBayar"] = [Kerjasama, Sampah("Data Sampah Cara Bayar", "penjab", "kd_pj", "png_jawab")],
        ["btnBarangIpsrs"] = [Sampah("Data Sampah Barang Non Medis", "ipsrsbarang", "kode_brng", "nama_brng")],
        ["btnBarangDapur"] = [Sampah("Data Sampah Barang Dapur", "dapurbarang", "kode_brng", "nama_brng")],
        ["btnBarangToko"] = [Sampah("Data Sampah Barang Toko", "tokobarang", "kode_brng", "nama_brng")],
        ["btnPemberiHutangLain"] = [Sampah("Data Sampah Pemberi Hutang", "pemberi_hutang_lain", "kode_pemberi_hutang", "nama_pemberi_hutang")],
        ["btnPeminjamPiutang"] = [Sampah("Data Sampah Peminjam Piutang", "peminjampiutang", "kode_peminjam", "nama_peminjam")],
        ["btnPerusahaan"] = [SandiPerusahaan],
        ["btnRekening"] = [SubRekening],
        ["btnDokter"] = [Sederhana("Spesialis", "spesialis", "kd_sps", 5, "nm_sps", 30)],
        ["btnPegawai"] = [Sederhana("Jabatan", "jabatan", "kd_jbtn", 4, "nm_jbtn", 25)],
        ["btnJamDietPasien"] = [Sederhana("Jenis Diet", "diet", "kd_diet", 3, "nama_diet", 50)],
        ["btnDiagnosa"] = [KategoriPenyakit],
        ["btnPasien"] = [Wilayah("Kelurahan", "kelurahan", "kd_kel", "nm_kel"), Wilayah("Kecamatan", "kecamatan", "kd_kec", "nm_kec"),
            Wilayah("Kabupaten", "kabupaten", "kd_kab", "nm_kab")],
        ["btnSetupAplikasi"] = [Instansi],
        ["btnPembelian"] = [BatalPengadaan],
        ["btnPemesanan"] = [BatalPenerimaan],
        ["btnPenjualan"] = [BatalPenjualan],
        ["btnStokKeluarMedis"] = [BatalStokKeluar],
        ["btnPermintaanMedis"] = [HapusPermintaan],
        ["btnMutasiBarang"] = [BatalMutasi],
        ["btnPengambilanUTD"] = [UtdPengambilanSpecs.Medis],
        ["btnPengambilanUTD2"] = [UtdPengambilanSpecs.Medis],
        ["btnPengambilanPenunjangUTD"] = [UtdPengambilanSpecs.Penunjang],
        ["btnPengambilanPenunjangUTD2"] = [UtdPengambilanSpecs.Penunjang],
        ["btnPaymentPoint"] = [ModalPayment],
        ["btnPengaturanRekening"] = [Akun("Akun Umum", "set_akun"), Akun("Akun Umum 2", "set_akun2"), Akun("Akun Ralan", "set_akun_ralan"),
            Akun("Akun Ranap", "set_akun_ranap"), Akun("Akun Ranap 2", "set_akun_ranap2"),
            Matrik("Akun per Tindakan Ralan", "matrik_akun_jns_perawatan", "jns_perawatan"),
            Matrik("Akun per Tindakan Ranap", "matrik_akun_jns_perawatan_inap", "jns_perawatan_inap")],
    };

    private static readonly (string Tile, MasterSpec[] Specs)[] Layanan =
    [
        ("btnPeminjamanPerpustakaan", [LayananTerkait.Sirkulasi]),
        ("btnBayarDendaPerpustakaan", [LayananTerkait.DendaHarian, LayananTerkait.DendaLain]),
        ("btnSisaDietPasien", [LayananTerkait.SisaDiet]),
        ("btnPengaduan", [LayananTerkait.Balasan, LayananTerkait.HapusPengaduan]),
        ("btnMetodeRacik", [LayananTerkait.AturanPakai]),
        ("btnLaporanMESO", [MesoSpecs.Obat]),
        ("btnMasterTemplatePemeriksaanDokter", TemplateDokterRincian.Semua),
        ("btnPCRAICRAPengkajianRisikoPraKonstruksi", PraKonstruksiSpecs.Semua),
        ("btnTelaahResep", [LayananTerkait.Iterasi]),
        ("btnBookingPeriksa", [LayananTerkait.BookingTerima, LayananTerkait.BookingBalas, LayananTerkait.BookingBalasan]),
    ];

    /// <summary>Semua tombol tambahan per tile induk. Ditaruh paling akhir agar semua spesifikasi di atas sudah terbentuk.</summary>
    public static readonly IReadOnlyDictionary<string, MasterSpec[]> Tiles = Induk.Select(p => (Tile: p.Key, Specs: p.Value))
        .Concat(Layanan).Concat(LayananTerkait.BerkasTiles.Select(p => (Tile: p.Key, Specs: p.Value)))
        .Concat([(Tile: "btnPemesanan", Specs: new[] { LayananTerkait.BuktiMedis })])
        .GroupBy(x => x.Tile).ToDictionary(g => g.Key, g => g.SelectMany(x => x.Specs).ToArray());
}
