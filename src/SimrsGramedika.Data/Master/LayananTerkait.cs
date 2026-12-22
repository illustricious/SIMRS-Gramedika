using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Master;

/// <summary>Perpustakaan, booking, diet, pengaduan, aturan pakai, dan hapus berkas unggahan yang dibuka dari layar induknya.</summary>
public static class LayananTerkait
{
    private static object? V(Dictionary<string, object?> v, string k) => v.GetValueOrDefault(k);
    private static string T(Dictionary<string, object?> v, string k) => Convert.ToString(V(v, k))?.Trim() ?? "";

    private const string Anggota = "SELECT no_anggota AS kode,nama_anggota AS nama FROM perpustakaan_anggota ORDER BY nama_anggota";
    private const string Eksemplar = """
        SELECT i.no_inventaris AS kode,b.judul_buku AS nama FROM perpustakaan_inventaris i
        LEFT JOIN perpustakaan_buku b ON b.kode_buku=i.kode_buku ORDER BY b.judul_buku,i.no_inventaris
        """;

    public static readonly MasterSpec Sirkulasi = new("Peminjaman & Pengembalian", "perpustakaan_peminjaman",
        [
            new("no_anggota", "Anggota", FieldKind.Lookup, Key: true, LookupSql: Anggota),
            new("no_inventaris", "Eksemplar", FieldKind.Lookup, Key: true, LookupSql: Eksemplar),
            new("tgl_pinjam", "Tanggal Pinjam", FieldKind.Date, Key: true),
            new("nip", "Petugas", FieldKind.Lookup, Required: true, LookupSql: "SELECT nip AS kode,nama FROM petugas WHERE status='1' ORDER BY nama"),
        ],
        """
        SELECT p.*,a.nama_anggota,b.judul_buku FROM perpustakaan_peminjaman p
        LEFT JOIN perpustakaan_anggota a ON a.no_anggota=p.no_anggota LEFT JOIN perpustakaan_inventaris i ON i.no_inventaris=p.no_inventaris
        LEFT JOIN perpustakaan_buku b ON b.kode_buku=i.kode_buku
        WHERE CONCAT_WS(' ',p.no_anggota,a.nama_anggota,p.no_inventaris,b.judul_buku,p.status_pinjam) LIKE @p0
        ORDER BY p.status_pinjam,p.tgl_pinjam DESC LIMIT 1000
        """,
        [("tgl_pinjam", "Pinjam"), ("nama_anggota", "Anggota"), ("no_inventaris", "No.Inventaris"), ("judul_buku", "Judul"),
         ("tgl_kembali", "Kembali"), ("status_pinjam", "Status")])
    {
        CanEdit = false, ComputedColumns = ["status_pinjam"],
        BeforeSave = async (db, v, _) =>
        {
            var anggota = await db.FirstAsync("SELECT masa_berlaku FROM perpustakaan_anggota WHERE no_anggota=@p0", T(v, "no_anggota"))
                ?? throw new ArgumentException("Anggota tidak ditemukan.");
            if (anggota.Dt("masa_berlaku") is { } batas && batas.Date < DateTime.Today)
                throw new InvalidOperationException($"Keanggotaan sudah habis pada {batas:dd/MM/yyyy}.");
            var set = await db.FirstAsync("SELECT max_pinjam FROM perpustakaan_set_peminjaman LIMIT 1")
                ?? throw new InvalidOperationException("Pengaturan peminjaman belum diisi.");
            if (await db.CountAsync("SELECT COUNT(*) FROM perpustakaan_peminjaman WHERE no_anggota=@p0 AND status_pinjam='Masih Dipinjam'", T(v, "no_anggota")) >= (long)set.D("max_pinjam"))
                throw new InvalidOperationException($"Sudah mencapai batas {set.D("max_pinjam"):0} buku.");
            if (await db.ExecAsync("UPDATE perpustakaan_inventaris SET status_buku='Dipinjam' WHERE no_inventaris=@p0 AND status_buku='Ada'", T(v, "no_inventaris")) != 1)
                throw new InvalidOperationException("Eksemplar tidak tersedia.");
            v["status_pinjam"] = "Masih Dipinjam";
        },
        BeforeDelete = async (db, k) =>
        {
            if (await db.CountAsync("SELECT COUNT(*) FROM perpustakaan_peminjaman WHERE no_anggota=@p0 AND no_inventaris=@p1 AND tgl_pinjam=@p2 AND status_pinjam='Masih Dipinjam'",
                    k["no_anggota"], k["no_inventaris"], k["tgl_pinjam"]) > 0)
                throw new InvalidOperationException("Buku belum kembali; data belum bisa dihapus.");
        },
        Actions =
        [
            new("Kembalikan", "", "Tandai buku ini sudah dikembalikan hari ini?", Handler: async (settings, k, _) =>
            {
                await using var db = await Db.OpenAsync(settings);
                await db.BeginAsync();
                if (await db.ExecAsync("""
                        UPDATE perpustakaan_peminjaman SET tgl_kembali=CURRENT_DATE(),status_pinjam='Sudah Kembali'
                        WHERE no_anggota=@p0 AND no_inventaris=@p1 AND tgl_pinjam=@p2 AND status_pinjam='Masih Dipinjam'
                        """, k["no_anggota"], k["no_inventaris"], k["tgl_pinjam"]) != 1)
                    throw new InvalidOperationException("Buku sudah dikembalikan.");
                await db.ExecAsync("UPDATE perpustakaan_inventaris SET status_buku='Ada' WHERE no_inventaris=@p0", k["no_inventaris"]);
                await db.CommitAsync();
            }),
        ],
    };

    /// <summary>Denda keterlambatan: hari lewat lama pinjam x denda per hari, dari peminjaman terakhir eksemplar itu.</summary>
    public static readonly MasterSpec DendaHarian = new("Bayar Denda Keterlambatan", "perpustakaan_bayar_denda_harian",
        [
            new("tgl_denda", "Tanggal Bayar", FieldKind.Date, Key: true),
            new("no_anggota", "Anggota", FieldKind.Lookup, Key: true, LookupSql: Anggota),
            new("no_inventaris", "Eksemplar", FieldKind.Lookup, Key: true, LookupSql: Eksemplar),
        ],
        """
        SELECT d.*,a.nama_anggota FROM perpustakaan_bayar_denda_harian d LEFT JOIN perpustakaan_anggota a ON a.no_anggota=d.no_anggota
        WHERE CONCAT_WS(' ',d.no_anggota,a.nama_anggota,d.no_inventaris) LIKE @p0 ORDER BY d.tgl_denda DESC LIMIT 1000
        """,
        [("tgl_denda", "Tanggal"), ("nama_anggota", "Anggota"), ("no_inventaris", "No.Inventaris"), ("keterlambatan", "Hari Terlambat"), ("besar_denda", "Denda")])
    {
        CanEdit = false, ComputedColumns = ["keterlambatan", "besar_denda"],
        BeforeSave = async (db, v, _) =>
        {
            var set = await db.FirstAsync("SELECT lama_pinjam,denda_perhari FROM perpustakaan_set_peminjaman LIMIT 1")
                ?? throw new InvalidOperationException("Pengaturan peminjaman belum diisi.");
            var pinjam = await db.FirstAsync("""
                SELECT tgl_pinjam,tgl_kembali,status_pinjam FROM perpustakaan_peminjaman
                WHERE no_anggota=@p0 AND no_inventaris=@p1 ORDER BY tgl_pinjam DESC LIMIT 1
                """, T(v, "no_anggota"), T(v, "no_inventaris")) ?? throw new InvalidOperationException("Peminjaman tidak ditemukan.");
            var akhir = pinjam.S("status_pinjam") == "Sudah Kembali" && pinjam.Dt("tgl_kembali") is { } kembali ? kembali : Convert.ToDateTime(V(v, "tgl_denda"));
            var hari = (akhir.Date - pinjam.Dt("tgl_pinjam")!.Value.Date).Days - (int)set.D("lama_pinjam");
            if (hari <= 0) throw new InvalidOperationException("Peminjaman ini tidak terlambat.");
            v["keterlambatan"] = hari;
            v["besar_denda"] = hari * set.D("denda_perhari");
        },
    };

    public static readonly MasterSpec DendaLain = new("Bayar Denda Lain", "perpustakaan_bayar_denda",
        [
            new("tgl_denda", "Tanggal Bayar", FieldKind.Date, Key: true),
            new("no_anggota", "Anggota", FieldKind.Lookup, Key: true, LookupSql: Anggota),
            new("no_inventaris", "Eksemplar", FieldKind.Lookup, Key: true, LookupSql: Eksemplar),
            new("kode_denda", "Jenis Denda", FieldKind.Lookup, Key: true, LookupSql: "SELECT kode_denda AS kode,jenis_denda AS nama FROM perpustakaan_denda ORDER BY jenis_denda"),
            new("keterangan_denda", "Keterangan", MaxLen: 50),
        ],
        """
        SELECT d.*,a.nama_anggota,j.jenis_denda FROM perpustakaan_bayar_denda d LEFT JOIN perpustakaan_anggota a ON a.no_anggota=d.no_anggota
        LEFT JOIN perpustakaan_denda j ON j.kode_denda=d.kode_denda
        WHERE CONCAT_WS(' ',d.no_anggota,a.nama_anggota,d.no_inventaris,j.jenis_denda,d.keterangan_denda) LIKE @p0 ORDER BY d.tgl_denda DESC LIMIT 1000
        """,
        [("tgl_denda", "Tanggal"), ("nama_anggota", "Anggota"), ("no_inventaris", "No.Inventaris"), ("jenis_denda", "Jenis"), ("besar_denda", "Denda")])
    {
        CanEdit = false, ComputedColumns = ["besar_denda"],
        BeforeSave = async (db, v, _) =>
        {
            var d = await db.FirstAsync("SELECT besar_denda FROM perpustakaan_denda WHERE kode_denda=@p0", T(v, "kode_denda"))
                ?? throw new ArgumentException("Jenis denda tidak ditemukan.");
            v["besar_denda"] = d.D("besar_denda");
        },
    };

    public static readonly MasterSpec SisaDiet = new("Input Sisa Diet", "sisa_diet_pasien",
        [
            new("no_rawat", "No.Rawat", MaxLen: 17, Key: true),
            new("kd_kamar", "Kamar", FieldKind.Lookup, Key: true, LookupSql: "SELECT kd_kamar AS kode,kd_kamar AS nama FROM kamar ORDER BY kd_kamar"),
            new("tanggal", "Tanggal", FieldKind.Date, Key: true),
            new("waktu", "Waktu", FieldKind.Choice, Key: true,
                Choices: ["Pagi", "Pagi2", "Pagi3", "Siang", "Siang2", "Siang3", "Sore", "Sore2", "Sore3", "Malam", "Malam2", "Malam3"]),
            new("karbohidrat", "Karbohidrat (%)", FieldKind.Integer), new("hewani", "Protein Hewani (%)", FieldKind.Integer),
            new("nabati", "Protein Nabati (%)", FieldKind.Integer), new("sayur", "Sayur (%)", FieldKind.Integer), new("buah", "Buah (%)", FieldKind.Integer),
        ],
        """
        SELECT s.*,p.nm_pasien FROM sisa_diet_pasien s LEFT JOIN reg_periksa r ON r.no_rawat=s.no_rawat LEFT JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
        WHERE s.tanggal BETWEEN @p1 AND @p2 AND CONCAT_WS(' ',s.no_rawat,s.kd_kamar,p.nm_pasien) LIKE @p0 ORDER BY s.tanggal DESC,s.waktu LIMIT 2000
        """,
        [("tanggal", "Tanggal"), ("waktu", "Waktu"), ("no_rawat", "No.Rawat"), ("nm_pasien", "Pasien"), ("karbohidrat", "Karbo"), ("hewani", "Hewani"),
         ("nabati", "Nabati"), ("sayur", "Sayur"), ("buah", "Buah")])
    {
        Period = PeriodFilter.DateRange,
        BeforeSave = async (db, v, _) =>
        {
            if (await db.CountAsync("SELECT COUNT(*) FROM reg_periksa WHERE no_rawat=@p0", T(v, "no_rawat")) == 0)
                throw new ArgumentException("No.Rawat tidak ditemukan.");
        },
    };

    public static readonly MasterSpec Balasan = new("Balas Pengaduan", "balasan_pengaduan",
        [
            new("id_pengaduan", "Pengaduan", FieldKind.Lookup, Key: true,
                LookupSql: "SELECT id AS kode,pesan AS nama FROM pengaduan ORDER BY tanggal DESC LIMIT 500"),
            new("pesan_balasan", "Balasan", MaxLen: 50, Required: true),
        ],
        """
        SELECT b.id_pengaduan,a.tanggal,a.pesan,b.pesan_balasan FROM balasan_pengaduan b LEFT JOIN pengaduan a ON a.id=b.id_pengaduan
        WHERE CONCAT_WS(' ',b.id_pengaduan,a.pesan,b.pesan_balasan) LIKE @p0 ORDER BY a.tanggal DESC LIMIT 500
        """,
        [("tanggal", "Tanggal"), ("pesan", "Pengaduan"), ("pesan_balasan", "Balasan")]);

    public static readonly MasterSpec HapusPengaduan = new("Hapus Pengaduan", "pengaduan",
        [new("id", "Id", Key: true)],
        """
        SELECT a.id,a.tanggal,a.no_rkm_medis,p.nm_pasien,a.pesan FROM pengaduan a LEFT JOIN pasien p ON p.no_rkm_medis=a.no_rkm_medis
        WHERE CONCAT_WS(' ',a.id,p.nm_pasien,a.pesan) LIKE @p0 ORDER BY a.tanggal DESC LIMIT 500
        """,
        [("tanggal", "Tanggal"), ("nm_pasien", "Pasien"), ("pesan", "Pengaduan")])
    { CanInsert = false, CanEdit = false };

    public static readonly MasterSpec AturanPakai = new("Aturan Pakai", "master_aturan_pakai",
        [new("aturan", "Aturan Pakai", MaxLen: 150, Key: true)],
        "SELECT aturan FROM master_aturan_pakai WHERE aturan LIKE @p0 ORDER BY aturan",
        [("aturan", "Aturan Pakai")]);

    public static readonly MasterSpec Iterasi = new("Resep Iterasi", "antrianiterasi",
        [
            new("no_resep", "No.Resep", FieldKind.Lookup, Key: true, LookupSql: """
                SELECT o.no_resep AS kode,CONCAT(p.nm_pasien,' ',o.tgl_peresepan) AS nama FROM resep_obat o JOIN reg_periksa r ON r.no_rawat=o.no_rawat
                JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis ORDER BY o.tgl_peresepan DESC,o.no_resep DESC LIMIT 500
                """),
            new("status", "Iterasi", FieldKind.Choice, Choices: ["1. Iterasi 1x", "2. Iterasi 2x"], Required: true),
        ],
        "SELECT no_resep,status FROM antrianiterasi WHERE CONCAT_WS(' ',no_resep,status) LIKE @p0 ORDER BY no_resep DESC LIMIT 500",
        [("no_resep", "No.Resep"), ("status", "Iterasi")]);

    public static readonly MasterSpec BookingTerima = new("Terima Booking (pasien lama)", "booking_periksa_diterima",
        [
            new("no_booking", "Booking", FieldKind.Lookup, Key: true,
                LookupSql: "SELECT no_booking AS kode,CONCAT(nama,' ',tanggal) AS nama FROM booking_periksa WHERE status='Belum Dibalas' ORDER BY tanggal"),
            new("no_rkm_medis", "No.RM Pasien", MaxLen: 15, Required: true),
            new("kd_dokter", "Dokter", FieldKind.Lookup, Required: true, LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter WHERE status='1' ORDER BY nm_dokter"),
            new("kd_pj", "Cara Bayar", FieldKind.Lookup, Required: true, LookupSql: "SELECT kd_pj AS kode,png_jawab AS nama FROM penjab WHERE status='1' ORDER BY png_jawab"),
        ],
        """
        SELECT d.no_booking,b.tanggal,b.nama,d.no_rkm_medis,p.nm_pasien FROM booking_periksa_diterima d
        LEFT JOIN booking_periksa b ON b.no_booking=d.no_booking LEFT JOIN pasien p ON p.no_rkm_medis=d.no_rkm_medis
        WHERE CONCAT_WS(' ',d.no_booking,b.nama,p.nm_pasien) LIKE @p0 ORDER BY b.tanggal DESC LIMIT 500
        """,
        [("no_booking", "No.Booking"), ("tanggal", "Tanggal Periksa"), ("nama", "Nama Booking"), ("no_rkm_medis", "No.RM"), ("nm_pasien", "Pasien")])
    {
        CanEdit = false, CanDelete = false, ComputedColumns = [],
        // kd_dokter dan kd_pj bukan kolom tabel diterima: dipakai untuk membuat booking registrasi lalu dibuang.
        BeforeSave = async (db, v, _) =>
        {
            var b = await db.FirstAsync("SELECT tanggal,kd_poli,status FROM booking_periksa WHERE no_booking=@p0 FOR UPDATE", T(v, "no_booking"))
                ?? throw new ArgumentException("Booking tidak ditemukan.");
            if (b.S("status") != "Belum Dibalas") throw new InvalidOperationException("Booking sudah dibalas.");
            var rm = T(v, "no_rkm_medis");
            if (await db.CountAsync("SELECT COUNT(*) FROM pasien WHERE no_rkm_medis=@p0", rm) == 0) throw new ArgumentException("Pasien tidak ditemukan.");
            var tanggal = b.Dt("tanggal")!.Value.Date;
            if (await db.CountAsync("SELECT COUNT(*) FROM booking_registrasi WHERE no_rkm_medis=@p0 AND tanggal_periksa=@p1", rm, tanggal) > 0)
                throw new InvalidOperationException("Pasien sudah punya booking pada tanggal itu.");
            var urut = await db.CountAsync("SELECT IFNULL(MAX(CONVERT(no_reg,SIGNED)),0) FROM booking_registrasi WHERE kd_dokter=@p0 AND kd_poli=@p1 AND tanggal_periksa=@p2",
                T(v, "kd_dokter"), b.S("kd_poli"), tanggal);
            await db.ExecAsync("""
                INSERT INTO booking_registrasi(tanggal_booking,jam_booking,no_rkm_medis,tanggal_periksa,kd_dokter,kd_poli,no_reg,kd_pj,limit_reg,waktu_kunjungan,status)
                VALUES(CURRENT_DATE(),CURRENT_TIME(),@p0,@p1,@p2,@p3,@p4,@p5,0,@p1,'Belum')
                """, rm, tanggal, T(v, "kd_dokter"), b.S("kd_poli"), (urut + 1).ToString("000"), T(v, "kd_pj"));
            await db.ExecAsync("UPDATE booking_periksa SET status='Diterima' WHERE no_booking=@p0", T(v, "no_booking"));
            v.Remove("kd_dokter");
            v.Remove("kd_pj");
        },
    };

    public static readonly MasterSpec BookingBalas = new("Balas/Tolak/Hapus Booking", "booking_periksa",
        [new("no_booking", "No.Booking", Key: true)],
        """
        SELECT b.no_booking,b.tanggal,b.nama,b.no_telp,b.status,x.balasan FROM booking_periksa b LEFT JOIN booking_periksa_balasan x ON x.no_booking=b.no_booking
        WHERE CONCAT_WS(' ',b.no_booking,b.nama,b.no_telp,b.status) LIKE @p0 ORDER BY b.tanggal DESC LIMIT 500
        """,
        [("no_booking", "No.Booking"), ("tanggal", "Tanggal"), ("nama", "Nama"), ("no_telp", "Telepon"), ("status", "Status"), ("balasan", "Balasan")])
    {
        CanInsert = false, CanEdit = false,
        Actions = [new("Tolak", "UPDATE booking_periksa SET status='Ditolak' WHERE no_booking=@p0 AND status='Belum Dibalas'", "Tolak booking ini?")],
    };

    public static readonly MasterSpec BookingBalasan = new("Pesan Balasan Booking", "booking_periksa_balasan",
        [
            new("no_booking", "Booking", FieldKind.Lookup, Key: true,
                LookupSql: "SELECT no_booking AS kode,CONCAT(nama,' ',tanggal) AS nama FROM booking_periksa ORDER BY tanggal DESC LIMIT 500"),
            new("balasan", "Balasan", MaxLen: 200, Required: true),
        ],
        "SELECT no_booking,balasan FROM booking_periksa_balasan WHERE CONCAT_WS(' ',no_booking,balasan) LIKE @p0 ORDER BY no_booking DESC LIMIT 500",
        [("no_booking", "No.Booking"), ("balasan", "Balasan")]);

    /// <summary>Berkas diunggah lewat web Khanza; di desktop Khanza hanya bisa menghapus tautannya.</summary>
    private static MasterSpec Berkas(string judul, string tabel, string kunci) =>
        new(judul, tabel,
            [new(kunci, kunci, Key: true)],
            $"SELECT {kunci},photo FROM `{tabel}` WHERE CONCAT_WS(' ',{kunci},photo) LIKE @p0 ORDER BY {kunci} DESC LIMIT 1000",
            [(kunci, kunci == "no_rawat" ? "No.Rawat" : "Nomor"), ("photo", "Berkas")])
        { CanInsert = false, CanEdit = false, Hint = "Menghapus tautan berkas. Unggah berkas tetap lewat web Khanza." };

    public static readonly MasterSpec BuktiMedis = Berkas("Hapus Bukti Penerimaan", "bukti_pemesanan", "no_faktur");

    private static readonly (string Tile, string Tabel)[] Gambar =
    [
        ("btnHasilEndoskopiFaringLaring", "hasil_endoskopi_faring_laring_gambar"), ("btnHasilEndoskopiHidung", "hasil_endoskopi_hidung_gambar"),
        ("btnHasilEndoskopiTelinga", "hasil_endoskopi_telinga_gambar"), ("btnHasilPemeriksaanEKG", "hasil_pemeriksaan_ekg_gambar"),
        ("btnHasilPemeriksaanECHO", "hasil_pemeriksaan_echo_gambar"), ("btnHasilPemeriksaanECHOPediatrik", "hasil_pemeriksaan_echo_pediatrik_gambar"),
        ("btnHasilPemeriksaanOCT", "hasil_pemeriksaan_oct_gambar"), ("btnHasilPemeriksaanSlitLamp", "hasil_pemeriksaan_slit_lamp_gambar"),
        ("btnHasilPemeriksaanTreadmill", "hasil_pemeriksaan_treadmill_gambar"), ("btnHasilPemeriksaanUSG", "hasil_pemeriksaan_usg_gambar"),
        ("btnHasilUSGAbdomen", "hasil_pemeriksaan_usg_abdomen_gambar"), ("btnHasilUSGGynecologi", "hasil_pemeriksaan_usg_gynecologi_gambar"),
        ("btnHasilUSGNeonatus", "hasil_pemeriksaan_usg_neonatus_gambar"), ("btnHasilUSGUrologi", "hasil_pemeriksaan_usg_urologi_gambar"),
    ];

    public static IEnumerable<KeyValuePair<string, MasterSpec[]>> BerkasTiles =>
        Gambar.Select(g => new KeyValuePair<string, MasterSpec[]>(g.Tile, [Berkas("Hapus Gambar Hasil", g.Tabel, "no_rawat")]))
        .Concat(
        [
            new("btnLayananKedokteranFisikRehabilitasi", [Berkas("Hapus Bukti Layanan", "bukti_layanan_kedokteran_fisik_rehabilitasi", "no_rawat")]),
            new("btnPenagihanPiutangPasien", [Berkas("Hapus Bukti Penagihan", "bukti_penagihan_piutang", "no_tagihan")]),
            new("btnPenerimaanNonMedis", [Berkas("Hapus Bukti Penerimaan", "bukti_pemesanan_logistik", "no_faktur")]),
            new("btnPenerimaanBarangDapur", [Berkas("Hapus Bukti Penerimaan", "bukti_pemesanan_dapur", "no_faktur")]),
            new("btnPenerimaanAset", [Berkas("Hapus Bukti Penerimaan", "inventaris_bukti_pemesanan", "no_faktur")]),
        ]);
}
