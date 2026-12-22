namespace SimrsGramedika.Data.Master;

/// <summary>Pengkajian risiko pra konstruksi (PCRAICRAPengkajianRisikoPraKonstruksi): kepala pengkajian dan tujuh daftar pilihannya.</summary>
public static class PraKonstruksiSpecs
{
    private const string Pegawai = "SELECT nik AS kode,nama FROM pegawai WHERE stts_aktif<>'KELUAR' ORDER BY nama";
    private static string Rujukan(string tabel, string kode, string nama) => $"SELECT {kode} AS kode,{nama} AS nama FROM {tabel} ORDER BY {nama}";

    public static readonly MasterSpec Pengkajian = new("Input Pengkajian Pra Konstruksi", "pcra_icra_pengkajian_risiko_prakonstruksi",
        [
            new("no_pcra", "No.PCRA", MaxLen: 20, Key: true, AutoKey: true),
            new("tanggal_pengkajian", "Tanggal Pengkajian", FieldKind.DateTime),
            new("no_proyek", "No.Proyek", MaxLen: 20, Required: true),
            new("nama_proyek", "Nama Proyek", MaxLen: 150, Required: true),
            new("lokasi_proyek", "Lokasi Proyek", MaxLen: 150),
            new("mulai_proyek", "Mulai", FieldKind.Date), new("perkiraan_selesai", "Perkiraan Selesai", FieldKind.Date),
            new("deskripsi_pekerjaan", "Deskripsi Pekerjaan", FieldKind.Memo, MaxLen: 250),
            new("penangung_jawab_proyek", "Penanggung Jawab", MaxLen: 70), new("pelaksana_proyek", "Pelaksana", MaxLen: 70),
            new("kode_aktivitas", "Jenis Aktivitas", FieldKind.Lookup, Required: true,
                LookupSql: Rujukan("pcra_icra_jenis_aktivitas_proyek", "kode_aktivitas", "nama_aktivitas")),
            new("deskripsi_lokasi_proyek", "Deskripsi Lokasi", FieldKind.Memo, MaxLen: 1000),
            new("penyebab_risiko_lainnya", "Penyebab Risiko Lainnya", FieldKind.Memo, MaxLen: 500),
            new("kode_kelas_risiko", "Kelas Risiko", FieldKind.Lookup, Required: true,
                LookupSql: Rujukan("pcra_icra_kelas_risiko_pencegahan", "kode_kelas", "nama_kelas")),
            new("dibutuhkan_icra", "Dibutuhkan ICRA", FieldKind.Choice, Choices: ["Tidak", "Ya"]),
            new("rekomendasi_selama_pengerjaan", "Rekomendasi Selama Pengerjaan", FieldKind.Memo, MaxLen: 300),
            new("rekomendasi_setelah_pengerjaan", "Rekomendasi Setelah Pengerjaan", FieldKind.Memo, MaxLen: 300),
            new("hal_yang_perlu_dimonitor", "Perlu Dimonitor", FieldKind.Memo, MaxLen: 500),
            new("catatan_tim_ppi_k3_lainnya", "Catatan Tim PPI/K3", FieldKind.Memo, MaxLen: 500),
            new("nik_timk3", "Tim K3", FieldKind.Lookup, Required: true, LookupSql: Pegawai),
            new("nik_pjproyek", "PJ Proyek", FieldKind.Lookup, Required: true, LookupSql: Pegawai),
            new("nik_manajer", "Manajer", FieldKind.Lookup, Required: true, LookupSql: Pegawai),
            new("nik_direktur", "Direktur", FieldKind.Lookup, Required: true, LookupSql: Pegawai),
        ],
        """
        SELECT h.* FROM pcra_icra_pengkajian_risiko_prakonstruksi h
        WHERE h.tanggal_pengkajian>=@p1 AND h.tanggal_pengkajian<DATE_ADD(@p2,INTERVAL 1 DAY)
          AND CONCAT_WS(' ',h.no_pcra,h.no_proyek,h.nama_proyek,h.lokasi_proyek) LIKE @p0
        ORDER BY h.tanggal_pengkajian DESC LIMIT 1000
        """,
        [("tanggal_pengkajian", "Tanggal"), ("no_pcra", "No.PCRA"), ("no_proyek", "No.Proyek"), ("nama_proyek", "Nama Proyek"), ("lokasi_proyek", "Lokasi")],
        "SELECT IFNULL(MAX(CONVERT(RIGHT(no_pcra,3),SIGNED)),0) FROM pcra_icra_pengkajian_risiko_prakonstruksi WHERE DATE(tanggal_pengkajian)=@p0", 3)
    { Period = PeriodFilter.DateRange, AutoKeyPrefix = "PCRA{0:yyyyMMdd}", AutoKeyDateField = "tanggal_pengkajian" };

    private static MasterSpec Daftar(string judul, string bagian, string kolom, string master, string nama) =>
        new(judul, "pcra_icra_pengkajian_risiko_prakonstruksi_" + bagian,
            [
                new("no_pcra", "No.PCRA", FieldKind.Lookup, Key: true,
                    LookupSql: "SELECT no_pcra AS kode,CONCAT(no_pcra,' ',IFNULL(nama_proyek,'')) AS nama FROM pcra_icra_pengkajian_risiko_prakonstruksi ORDER BY no_pcra DESC"),
                new(kolom, judul, FieldKind.Lookup, Key: true, LookupSql: Rujukan(master, kolom, nama)),
            ],
            $"""
            SELECT x.no_pcra,x.{kolom},m.{nama} AS nama FROM pcra_icra_pengkajian_risiko_prakonstruksi_{bagian} x
            LEFT JOIN {master} m ON m.{kolom}=x.{kolom}
            WHERE CONCAT_WS(' ',x.no_pcra,m.{nama}) LIKE @p0 ORDER BY x.no_pcra DESC LIMIT 2000
            """,
            [("no_pcra", "No.PCRA"), ("nama", judul)]);

    public static readonly MasterSpec[] Semua =
    [
        Pengkajian,
        Daftar("Kelompok Area", "kelompok_area", "kode_area", "pcra_icra_lokasi_kelompok_risiko_area", "nama_area"),
        Daftar("Risiko Infeksi", "infeksi", "kode_risiko", "pcra_icra_identifkasi_risiko_infeksi", "nama_risiko"),
        Daftar("Risiko Kebakaran", "kebakaran", "kode_risiko", "pcra_icra_identifkasi_risiko_kebakaran", "nama_risiko"),
        Daftar("Risiko Keselamatan", "keselamatan", "kode_risiko", "pcra_icra_identifkasi_risiko_keselamatan", "nama_risiko"),
        Daftar("Risiko Utilitas", "utilitas", "kode_risiko", "pcra_icra_identifkasi_risiko_utilitas", "nama_risiko"),
        Daftar("Tindakan Pengendalian", "pengendalian", "kode_pengendalian", "pcra_icra_tindakan_pengendalian", "nama_pengendalian"),
        Daftar("Persyaratan", "persyaratan", "kode_persyaratan", "pcra_icra_persyaratan_harus_dipenuhi", "nama_persyaratan"),
    ];
}
