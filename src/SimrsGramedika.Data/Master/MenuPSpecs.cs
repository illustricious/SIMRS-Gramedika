namespace SimrsGramedika.Data.Master;

/// <summary>
/// Menu P (letters, consent forms, e-patient announcements). Letter registers and reference tables are editable.
/// Patient letters and consent forms are read-only lists: Khanza fills and prints them from the visit record.
/// </summary>
public static class MenuPSpecs
{
    private static MasterField Key(string column, string label, int len) => new(column, label, MaxLen: len, Key: true);
    private static MasterField Req(string column, string label, int len) => new(column, label, MaxLen: len, Required: true);
    private static MasterField Opt(string column, string label, int len) => new(column, label, MaxLen: len);
    private static MasterField Look(string column, string label, string table, string key, string name) =>
        new(column, label, FieldKind.Lookup, Required: true,
            LookupSql: $"SELECT {key} AS kode,{name} AS nama FROM {table} ORDER BY {name},{key}");

    private static MasterSpec Reference(string title, string table, string name, int codeLen = 5) => new(title, table,
        [Key("kd", "Kode", codeLen), Req(name, "Nama", 50)],
        $"SELECT kd,`{name}` FROM `{table}` WHERE CONCAT_WS(' ',kd,`{name}`) LIKE @p0 ORDER BY `{name}`,kd",
        [("kd", "Kode"), (name, "Nama")])
    { CanDelete = false, Hint = "Kode yang dipakai surat tidak dihapus dari layar ini." };

    private static MasterField[] LetterFields(bool incoming) =>
    [
        Key("no_urut", "No. Urut", 15), Req("no_surat", "No. Surat", 50),
        .. incoming ? [Req("asal", "Asal Surat", 300)] : Array.Empty<MasterField>(),
        Req("tujuan", "Tujuan", 300), new("tgl_surat", "Tanggal Surat", FieldKind.Date), Req("perihal", "Perihal", 300),
        new(incoming ? "tgl_terima" : "tgl_kirim", incoming ? "Tanggal Terima" : "Tanggal Kirim", FieldKind.Date),
        Look("kd_lemari", "Almari", "surat_lemari", "kd", "lemari"), Look("kd_rak", "Rak", "surat_rak", "kd", "rak"),
        Look("kd_map", "Map", "surat_map", "kd", "map"), Look("kd_ruang", "Ruang", "surat_ruang", "kd", "ruang"),
        Look("kd_sifat", "Sifat", "surat_sifat", "kd", "sifat"), Opt("lampiran", "Lampiran", 300), Opt("tembusan", "Tembusan", 300),
        new("tgl_deadline_balas", "Batas Balas", FieldKind.Date), Look("kd_balas", "Status Balas", "surat_balas", "kd", "balas"),
        Opt("keterangan", "Keterangan", 300), Look("kd_status", "Status", "surat_status", "kd", "status"),
        Look("kd_klasifikasi", "Klasifikasi", "surat_klasifikasi", "kd", "klasifikasi"), Opt("file_url", "Berkas (lokasi/URL)", 500),
    ];

    private static MasterSpec Register(string title, string table, bool incoming)
    {
        var party = incoming ? "h.asal,h.tujuan" : "h.tujuan";
        var dateColumn = incoming ? "tgl_terima" : "tgl_kirim";
        return new(title, table, LetterFields(incoming),
            $"""
            SELECT h.*,l.lemari,r.rak,m.map,u.ruang,s.sifat,b.balas,st.status,k.klasifikasi FROM `{table}` h
            LEFT JOIN surat_lemari l ON l.kd=h.kd_lemari LEFT JOIN surat_rak r ON r.kd=h.kd_rak LEFT JOIN surat_map m ON m.kd=h.kd_map
            LEFT JOIN surat_ruang u ON u.kd=h.kd_ruang LEFT JOIN surat_sifat s ON s.kd=h.kd_sifat LEFT JOIN surat_balas b ON b.kd=h.kd_balas
            LEFT JOIN surat_status st ON st.kd=h.kd_status LEFT JOIN surat_klasifikasi k ON k.kd=h.kd_klasifikasi
            WHERE CONCAT_WS(' ',h.no_urut,h.no_surat,{party},h.perihal,h.keterangan,s.sifat,st.status,k.klasifikasi) LIKE @p0
            ORDER BY h.tgl_surat DESC,h.no_urut DESC
            """,
            [("no_urut", "No. Urut"), ("no_surat", "No. Surat"), .. incoming ? [("asal", "Asal")] : Array.Empty<(string, string)>(),
             ("tujuan", "Tujuan"), ("tgl_surat", "Tgl. Surat"), (dateColumn, incoming ? "Tgl. Terima" : "Tgl. Kirim"), ("perihal", "Perihal"),
             ("sifat", "Sifat"), ("klasifikasi", "Klasifikasi"), ("status", "Status"), ("balas", "Balas"),
             ("tgl_deadline_balas", "Batas Balas"), ("lemari", "Almari"), ("rak", "Rak"), ("map", "Map"), ("ruang", "Ruang"),
             ("lampiran", "Lampiran"), ("keterangan", "Keterangan")])
        {
            CanDelete = false,
            Hint = "No. urut diisi manual. Penomoran otomatis per klasifikasi, disposisi, dan kendali surat dilakukan di Khanza.",
        };
    }

    private const string VisitLookup = """
        SELECT r.no_rawat AS kode, CONCAT(r.no_rawat,' - ',p.nm_pasien,' (',r.no_rkm_medis,')') AS nama
        FROM reg_periksa r JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
        WHERE r.tgl_registrasi>=CURDATE()-INTERVAL 90 DAY
        ORDER BY r.tgl_registrasi DESC,r.jam_reg DESC LIMIT 3000
        """;

    /// <summary>Editable patient letter register, same numbering as Khanza: prefix + yyyyMMdd + 3 digits per document date.</summary>
    private static MasterSpec LetterForm(string title, string table, string prefix, string date, string dateLabel, MasterField[] extras,
        (string Column, string Header)[] extraColumns, string? autoKeySql = null)
    {
        var visits = VisitLookup.Replace("WHERE r.tgl_registrasi>=CURDATE()-INTERVAL 90 DAY",
            $"WHERE r.tgl_registrasi>=CURDATE()-INTERVAL 90 DAY OR r.no_rawat IN (SELECT no_rawat FROM `{table}`)");
        MasterField[] fields =
        [
            new("no_surat", "No. Surat", Key: true, AutoKey: true),
            new("no_rawat", "Pasien (kunjungan 90 hari terakhir)", FieldKind.Lookup, Required: true, LookupSql: visits),
            new(date, dateLabel, FieldKind.Date),
            .. extras,
        ];
        var list = $"""
            SELECT h.*,r.no_rkm_medis,p.nm_pasien FROM `{table}` h
            LEFT JOIN reg_periksa r ON r.no_rawat=h.no_rawat LEFT JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
            WHERE h.{date} BETWEEN @p1 AND @p2
              AND CONCAT_WS(' ',h.no_surat,h.no_rawat,r.no_rkm_medis,p.nm_pasien{string.Concat(extraColumns.Select(c => ",h." + c.Column))}) LIKE @p0
            ORDER BY h.{date} DESC,h.no_surat DESC
            """;
        return new(title, table, fields, list,
            [("no_surat", "No. Surat"), (date, dateLabel), ("no_rawat", "No. Rawat"), ("no_rkm_medis", "No. RM"), ("nm_pasien", "Pasien"), .. extraColumns],
            autoKeySql ?? $"SELECT IFNULL(MAX(CONVERT(RIGHT(no_surat,3),SIGNED)),0) FROM `{table}` WHERE `{date}`=@p0", 3)
        {
            Period = PeriodFilter.DateRange, AutoKeyPrefix = prefix + "{0:yyyyMMdd}", AutoKeyDateField = date,
            Hint = "Pilih kunjungan pasien, isi surat, lalu Simpan. Cetak surat tetap dilakukan di Khanza.",
        };
    }

    private const string DokterLookup = "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter WHERE status='1' ORDER BY nm_dokter";
    private const string PetugasLookup = "SELECT nip AS kode,nama FROM petugas WHERE status='1' ORDER BY nama";
    private static MasterField Txt(string column, string label, int len, bool required = true) => new(column, label, MaxLen: len, Required: required);
    private static MasterField Dr(string column = "kd_dokter") => new(column, "Dokter", FieldKind.Lookup, Required: true, LookupSql: DokterLookup);

    private static string UmurText(DateTime born, DateTime today)
    {
        var years = today.Year - born.Year;
        if (born.AddYears(years) > today) years--;
        var afterYears = born.AddYears(years);
        var months = (today.Year - afterYears.Year) * 12 + today.Month - afterYears.Month;
        if (afterYears.AddMonths(months) > today) months--;
        var days = (today - afterYears.AddMonths(months)).Days;
        return $"{years} Th {months} Bl {days} Hr";
    }

    private static MasterField Dt(string column, string label) => new(column, label, FieldKind.Date);
    private static MasterField Pick(string column, string label, params string[] choices) =>
        new(column, label, FieldKind.Choice, Choices: choices, Required: true) { Default = choices[0] };

    private static string Roman(int month) => new[] { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII" }[month - 1];

    private static MasterSpec SakitPihak2()
    {
        var spec = LetterForm("Surat Keterangan Sakit Pihak 2", "suratsakitpihak2", "SKP", "tanggalawal", "Mulai",
        [Dt("tanggalakhir", "Sampai"), Txt("lamasakit", "Lama Sakit", 20), Txt("nama2", "Nama Pihak Ke 2", 50), Dt("tgl_lahir", "Tgl. Lahir Pihak Ke 2"),
         Pick("jk", "Jenis Kelamin", "Laki-laki", "Perempuan"), Txt("alamat", "Alamat Pihak Ke 2", 200),
         Pick("hubungan", "Hubungan", "Suami", "Istri", "Anak", "Ayah", "Saudara", "Keponakan"),
         Pick("pekerjaan", "Pekerjaan", "Karyawan Swasta", "PNS", "Wiraswasta", "Pelajar", "Mahasiswa", "Buruh", "Lain-lain"),
         Txt("instansi", "Instansi Pihak Ke 2", 50)],
        [("tanggalakhir", "Sampai"), ("lamasakit", "Lama Sakit"), ("nama2", "Nama Pihak 2"), ("hubungan", "Hubungan"), ("instansi", "Instansi")]);
        return spec with
        {
            // Java menyusun "yyyy/SKS-2/<bulan romawi>/NNN" tetapi urutannya tidak andal; di sini nomor disarankan dan dapat diubah.
            AutoKeySql = null, AutoKeyPrefix = null, AutoKeyDateField = null,
            Fields = [new("no_surat", "No. Surat", MaxLen: 20, Key: true) { DefaultFactory = () => $"{DateTime.Today:yyyy}/SKS-2/{Roman(DateTime.Today.Month)}/001" },
                      .. spec.Fields.Skip(1)],
            ComputedColumns = ["umur"],
            BeforeSave = (_, v, _) =>
            {
                // Seperti Java: umur pihak ke-2 dihitung dari tanggal lahir sampai hari ini ("n Th n Bl n Hr").
                v["umur"] = v.GetValueOrDefault("tgl_lahir") is DateTime born ? UmurText(born.Date, DateTime.Today) : "0 Th 0 Bl 0 Hr";
                return Task.CompletedTask;
            },
        };
    }

    public static readonly IReadOnlyDictionary<string, MasterSpec> Masters = new Dictionary<string, MasterSpec>
    {
        ["btnSuratKeteranganBerobat"] = LetterForm("Surat Keterangan Berobat", "surat_keterangan_berobat", "SKB", "tanggal_surat", "Tanggal Surat", [], []),
        ["btnSuratSakit"] = LetterForm("Surat Keterangan Sakit", "suratsakit", "SKS", "tanggalawal", "Mulai",
            [Dt("tanggalakhir", "Sampai"), new("lamasakit", "Lama Sakit", MaxLen: 20, Required: true)],
            [("tanggalakhir", "Sampai"), ("lamasakit", "Lama Sakit")]),
        ["btnSuratHamil"] = LetterForm("Surat Hamil", "surat_hamil", "SKH", "tanggalperiksa", "Tanggal Periksa",
            [Pick("hasilperiksa", "Hasil Pemeriksaan", "tidak ditemukan tanda-tanda kehamilan", "ditemukan tanda-tanda kehamilan")],
            [("hasilperiksa", "Hasil Pemeriksaan")]),
        ["btnSuratButaWarna"] = LetterForm("Surat Keterangan Buta Warna", "surat_buta_warna", "SBW", "tanggalperiksa", "Tanggal Periksa",
            [Pick("hasilperiksa", "Hasil Pemeriksaan", "Tidak Buta Warna", "Buta Warna")], [("hasilperiksa", "Hasil Pemeriksaan")]),
        ["btnSuratBebasTato"] = LetterForm("Surat Bebas Tato", "surat_bebas_tato", "SBT", "tanggalperiksa", "Tanggal Periksa",
            [Pick("hasilperiksa", "Hasil Pemeriksaan", "Bebas Tato", "Bertato"), new("keperluan", "Keperluan", MaxLen: 50)],
            [("hasilperiksa", "Hasil Pemeriksaan"), ("keperluan", "Keperluan")]),
        ["btnSuratKeteranganRawatInap"] = LetterForm("Surat Keterangan Rawat Inap", "surat_keterangan_rawat_inap", "SKR", "tanggalawal", "Mulai",
            [Dt("tanggalakhir", "Sampai")], [("tanggalakhir", "Sampai")]),
        ["btnSuratSakitPihak2"] = SakitPihak2(),
        ["btnSuratCutiHamil"] = LetterForm("Surat Cuti Hamil", "surat_cuti_hamil", "SCH", "terhitung_mulai", "Terhitung Mulai",
            [Txt("keterangan_hamil", "Dalam Keadaan Hamil", 25), Dt("perkiraan_lahir", "Perkiraan Lahir")],
            [("keterangan_hamil", "Keterangan"), ("perkiraan_lahir", "Perkiraan Lahir")],
            "SELECT IFNULL(MAX(CONVERT(RIGHT(s.no_surat,3),SIGNED)),0) FROM surat_cuti_hamil s JOIN reg_periksa r ON r.no_rawat=s.no_rawat WHERE r.tgl_registrasi=@p0")
            with
            {
                BeforeSave = async (db, v, original) =>
                {
                    // Tabel memakai no_rawat sebagai kunci utama: satu kunjungan hanya satu surat cuti hamil.
                    var rawat = v.GetValueOrDefault("no_rawat") as string ?? "";
                    var self = original?.GetValueOrDefault("no_surat") as string ?? "";
                    if (await db.CountAsync("SELECT COUNT(*) FROM surat_cuti_hamil WHERE no_rawat=@p0 AND IFNULL(no_surat,'')<>@p1", [rawat, self]) > 0)
                        throw new InvalidOperationException("Kunjungan ini sudah memiliki surat cuti hamil.");
                },
            },
        ["btnSuratBebasNarkoba"] = LetterForm("Surat Bebas Narkoba", "surat_skbn", "SKBN", "tanggalsurat", "Tanggal Surat",
            [Pick("kategori", "Kategori", "UMUM", "POLRI", "TNI"), Dr(), Txt("keperluan", "Keperluan", 300),
             Pick("opiat", "Opiat", "NEGATIF", "POSITIF"), Pick("ganja", "Ganja", "NEGATIF", "POSITIF"), Pick("amphetamin", "Amphetamin", "NEGATIF", "POSITIF"),
             Pick("methamphetamin", "Methamphetamin", "NEGATIF", "POSITIF"), Pick("benzodiazepin", "Benzodiazepin", "NEGATIF", "POSITIF"),
             Pick("cocain", "Cocain", "NEGATIF", "POSITIF")],
            [("kategori", "Kategori"), ("keperluan", "Keperluan"), ("opiat", "Opiat"), ("ganja", "Ganja"), ("amphetamin", "Amphetamin"),
             ("methamphetamin", "Methamphetamin"), ("benzodiazepin", "Benzodiazepin"), ("cocain", "Cocain")]),
        ["btnSuratKeteranganCovid"] = LetterForm("Surat Keterangan Covid", "surat_keterangan_covid", "SKRT", "berlakumulai", "Berlaku Mulai",
            [Dr(), new("nip", "Petugas", FieldKind.Lookup, Required: true, LookupSql: PetugasLookup),
             Pick("igm", "IgM", "NON REAKTIF", "REAKTIF"), Pick("igg", "IgG", "NON REAKTIF", "REAKTIF"),
             Pick("sehat", "Sehat (V/X)", "V", "X"), Pick("tidaksehat", "Tidak Sehat (V/X)", "X", "V"), Dt("berlakuselsai", "Berlaku Sampai")],
            [("igm", "IgM"), ("igg", "IgG"), ("sehat", "Sehat"), ("tidaksehat", "Tidak Sehat"), ("berlakuselsai", "Berlaku Sampai")]),
        ["btnSuratKeteranganSehat"] = LetterForm("Surat Keterangan Sehat", "surat_keterangan_sehat", "SKD", "tanggalsurat", "Tanggal Surat",
            [Txt("berat", "Berat Badan (kg)", 3), Txt("tinggi", "Tinggi Badan (cm)", 3), Txt("tensi", "Tensi", 8), Txt("suhu", "Suhu", 4),
             Pick("butawarna", "Buta Warna", "Tidak", "Ya"), Txt("keperluan", "Keperluan", 100), Pick("kesimpulan", "Kesimpulan", "Sehat", "Tidak Sehat")],
            [("berat", "BB"), ("tinggi", "TB"), ("tensi", "Tensi"), ("suhu", "Suhu"), ("butawarna", "Buta Warna"), ("keperluan", "Keperluan"), ("kesimpulan", "Kesimpulan")]),
        ["btnSuratBebasTBC"] = LetterForm("Surat Bebas TBC", "surat_bebas_tbc", "STBC", "tanggalsurat", "Tanggal Surat",
            [Dr(), Txt("keperluan", "Keperluan", 50)], [("keperluan", "Keperluan")]),
        ["btnSuratKeteranganLayakTerbang"] = LetterForm("Surat Keterangan Layak Terbang", "surat_keterangan_layak_terbang", "SKLT", "tanggal_periksa", "Tanggal Periksa",
            [Txt("kehamilan", "Kehamilan", 4)], [("kehamilan", "Kehamilan")]),
        ["btnSuratKewaspadaanKesehatan"] = LetterForm("Surat Kewaspadaan Kesehatan", "surat_kewaspadaan_kesehatan", "SKK", "tanggalperiksa", "Tanggal Periksa",
            [Txt("keluhan_saat_ini", "Keluhan Saat Ini", 50, false), Txt("keperluan", "Keperluan", 50, false)],
            [("keluhan_saat_ini", "Keluhan"), ("keperluan", "Keperluan")]),
        ["btnSuratIndeks"] = Reference("Indeks Surat", "surat_indeks", "indeks"),
        ["btnSuratMap"] = Reference("Map Surat", "surat_map", "map"),
        ["btnSuratAlmari"] = Reference("Almari Surat", "surat_lemari", "lemari"),
        ["btnSuratRak"] = Reference("Rak Surat", "surat_rak", "rak"),
        ["btnSuratRuang"] = Reference("Ruang Surat", "surat_ruang", "ruang"),
        ["btnSuratKlasifikasi"] = Reference("Klasifikasi Surat", "surat_klasifikasi", "klasifikasi"),
        ["btnSuratStatus"] = Reference("Status Surat", "surat_status", "status"),
        ["btnSuratSifat"] = Reference("Sifat Surat", "surat_sifat", "sifat"),
        ["btnSuratBalas"] = Reference("Stts Balas Surat", "surat_balas", "balas"),
        ["btnSuratMasuk"] = Register("Surat Masuk", "surat_masuk", true),
        ["btnSuratKeluar"] = Register("Surat Keluar", "surat_keluar", false),
        ["btnMasterMenolakAnjuranMedis"] = new("Master Menolak Anjuran Medis", "master_menolak_anjuran_medis",
            [Key("kode_penolakan", "Kode", 3), Req("nama_penolakan", "Alasan Penolakan", 40)],
            "SELECT kode_penolakan,nama_penolakan FROM master_menolak_anjuran_medis WHERE CONCAT_WS(' ',kode_penolakan,nama_penolakan) LIKE @p0 ORDER BY nama_penolakan",
            [("kode_penolakan", "Kode"), ("nama_penolakan", "Alasan Penolakan")])
        { CanDelete = false },
        ["btnTemplatePersetujuanPenolakanTindakan"] = new("Template Persetujuan Penolakan Tindakan", "template_persetujuan_penolakan_tindakan",
            [
                Key("kode_template", "Kode", 3), Req("diagnosa", "Diagnosa", 200), Req("tindakan", "Tindakan", 200),
                Req("indikasi_tindakan", "Indikasi Tindakan", 200), Req("tata_cara", "Tata Cara", 400), Req("tujuan", "Tujuan", 200),
                Req("risiko", "Risiko", 200), Req("komplikasi", "Komplikasi", 200), Req("prognosis", "Prognosis", 200),
                Req("alternatif_dan_risikonya", "Alternatif dan Risikonya", 200), Req("lain_lain", "Lain-lain", 200),
                MenuKSpecs.Money("biaya", "Biaya"),
            ],
            """
            SELECT * FROM template_persetujuan_penolakan_tindakan
            WHERE CONCAT_WS(' ',kode_template,diagnosa,tindakan,indikasi_tindakan,tujuan) LIKE @p0 ORDER BY tindakan,kode_template
            """,
            [("kode_template", "Kode"), ("diagnosa", "Diagnosa"), ("tindakan", "Tindakan"), ("indikasi_tindakan", "Indikasi"),
             ("tujuan", "Tujuan"), ("risiko", "Risiko"), ("komplikasi", "Komplikasi"), ("prognosis", "Prognosis"), ("biaya", "Biaya")])
        {
            CanDelete = false,
            BeforeSave = (_, v, _) =>
            {
                if (MenuKSpecs.D(v, "biaya") < 0) throw new ArgumentException("Biaya harus nol atau lebih.");
                return Task.CompletedTask;
            },
        },
        ["btnPengumumanEPasien"] = new("Pengumuman E-Pasien", "pengumuman_epasien",
            [
                new("nik", "Pegawai (NIK)", FieldKind.Lookup, Key: true, Required: true, LookupSql: MasterLookups.PegawaiNik),
                new("tanggal", "Tanggal", FieldKind.DateTime, Key: true) { DefaultFactory = () => DateTime.Now },
                Req("pengumuman", "Pengumuman", 150),
            ],
            """
            SELECT a.nik,p.nama,a.tanggal,a.pengumuman FROM pengumuman_epasien a LEFT JOIN pegawai p ON p.nik=a.nik
            WHERE CONCAT_WS(' ',a.nik,p.nama,a.pengumuman) LIKE @p0 ORDER BY a.tanggal DESC
            """,
            [("tanggal", "Tanggal"), ("nik", "NIK"), ("nama", "Pegawai"), ("pengumuman", "Pengumuman")])
        { Hint = "Pengumuman tampil di aplikasi e-pasien. Tanggal menjadi bagian kunci." },
    };

    private static (string Expr, string Alias, string Header) X(string column, string header) => ($"h.{column}", column, header);

    private static ReportSpec Letter(string title, string table, string doc, string date, bool doctor, params (string Expr, string Alias, string Header)[] extras)
    {
        var select = string.Join(",", extras.Select(e => $"{e.Expr} AS {e.Alias}"));
        var search = string.Join(",", extras.Select(e => e.Expr));
        var doctorSelect = doctor ? ",d.nm_dokter AS dokter" : "";
        var doctorJoin = doctor ? "LEFT JOIN dokter d ON d.kd_dokter=h.kd_dokter" : "";
        var doctorSearch = doctor ? ",d.nm_dokter" : "";
        var sql = $"""
            SELECT h.{doc} AS dokumen,h.{date} AS tanggal,h.no_rawat,r.no_rkm_medis,p.nm_pasien{(extras.Length > 0 ? "," + select : "")}{doctorSelect}
            FROM `{table}` h LEFT JOIN reg_periksa r ON r.no_rawat=h.no_rawat LEFT JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis {doctorJoin}
            WHERE h.{date} BETWEEN @p1 AND @p2
              AND CONCAT_WS(' ',h.{doc},h.no_rawat,r.no_rkm_medis,p.nm_pasien{(extras.Length > 0 ? "," + search : "")}{doctorSearch}) LIKE @p0
            ORDER BY h.{date} DESC,h.{doc}
            """;
        (string, string)[] columns =
        [
            ("dokumen", "No. Surat"), ("tanggal", "Tanggal"), ("no_rawat", "No. Rawat"), ("no_rkm_medis", "No. RM"), ("nm_pasien", "Pasien"),
            .. extras.Select(e => (e.Alias, e.Header)), .. doctor ? [("dokter", "Dokter")] : Array.Empty<(string, string)>(),
        ];
        return MenuKSpecs.Report(title, sql, columns, ReportPeriod.DateRange,
            "Daftar hanya-baca. Surat diisi dan dicetak di Khanza dari data kunjungan pasien.", []);
    }

    private static (string, string, string) Guardian() => X("nama_pj", "Penanggung Jawab");

    public static readonly IReadOnlyDictionary<string, ReportSpec> Reports = new Dictionary<string, ReportSpec>
    {
        ["btnSKDPBPJS"] = MenuKSpecs.Report("Surat Kontrol", """
            SELECT k.tahun,k.no_antrian,k.tanggal_rujukan,k.tanggal_datang,k.no_rkm_medis,p.nm_pasien,d.nm_dokter,k.diagnosa,k.terapi,
                   CONCAT_WS(' / ',NULLIF(k.alasan1,''),NULLIF(k.alasan2,'')) AS alasan,CONCAT_WS(' / ',NULLIF(k.rtl1,''),NULLIF(k.rtl2,'')) AS rtl,k.status
            FROM skdp_bpjs k LEFT JOIN pasien p ON p.no_rkm_medis=k.no_rkm_medis LEFT JOIN dokter d ON d.kd_dokter=k.kd_dokter
            WHERE k.tanggal_rujukan BETWEEN @p1 AND @p2
              AND CONCAT_WS(' ',k.no_antrian,k.no_rkm_medis,p.nm_pasien,d.nm_dokter,k.diagnosa,k.status) LIKE @p0
            ORDER BY k.tanggal_rujukan DESC,k.no_antrian
            """,
            [("tahun", "Tahun"), ("no_antrian", "No. Antrian"), ("tanggal_rujukan", "Tgl. Surat"), ("tanggal_datang", "Tgl. Kontrol"),
             ("no_rkm_medis", "No. RM"), ("nm_pasien", "Pasien"), ("nm_dokter", "Dokter"), ("diagnosa", "Diagnosa"), ("terapi", "Terapi"),
             ("alasan", "Alasan"), ("rtl", "Rencana Tindak Lanjut"), ("status", "Status")], ReportPeriod.DateRange,
            "Daftar hanya-baca. Surat kontrol dibuat di Khanza.", []),
        ["btnPersetujuanPenolakanTindakan"] = Letter("Persetujuan/Penolakan Tindakan", "persetujuan_penolakan_tindakan", "no_pernyataan", "tanggal", true,
            X("diagnosa", "Diagnosa"), X("tindakan", "Tindakan"), X("tujuan", "Tujuan"), X("risiko", "Risiko"),
            X("penerima_informasi", "Penerima Informasi"), X("hubungan_penerima_informasi", "Hubungan"), X("pernyataan", "Pernyataan"),
            X("saksi_keluarga", "Saksi Keluarga")),
        ["btnPersetujuanPulangAtasPermintanSendiri"] = Letter("Pulang Atas Permintaan Sendiri", "surat_pulang_atas_permintaan_sendiri", "no_surat", "tgl_pulang", false,
            X("rs_pilihan", "RS Pilihan"), Guardian(), X("hubungan", "Hubungan"), X("saksi_keluarga", "Saksi Keluarga")),
        ["btnPernyataanPasienUmum"] = Letter("Pernyataan Pasien Umum", "surat_pernyataan_pasien_umum", "no_surat", "tanggal", false,
            Guardian(), X("hubungan", "Hubungan"), X("no_telp", "Telepon")),
        ["btnPersetujuanUmum"] = Letter("Persetujuan Umum", "surat_persetujuan_umum", "no_surat", "tanggal", false,
            X("pengobatan_kepada", "Pengobatan Kepada"), X("nilai_kepercayaan", "Nilai Kepercayaan"), Guardian(),
            X("bertindak_atas", "Bertindak Atas"), X("no_telp", "Telepon")),
        ["btnPersetujuanRawatInap"] = Letter("Persetujuan Rawat Inap", "surat_persetujuan_rawat_inap", "no_surat", "tanggal", false,
            Guardian(), X("hubungan", "Hubungan"), X("ruang", "Ruang"), X("kelas", "Kelas"), X("hak_kelas", "Hak Kelas"), X("bayar_secara", "Bayar Secara")),
        ["btnPersetujuanPenundaanPelayanan"] = Letter("Persetujuan Penundaan Pelayanan", "persetujuan_penundaan_pelayanan", "no_surat", "tanggal", true,
            Guardian(), X("hubungan", "Hubungan"), X("ruang", "Ruang"), X("pelayanan_dilakukan", "Pelayanan"), X("ditunda_karena", "Ditunda Karena"),
            X("keterangan_ditunda", "Keterangan")),
        ["btnPenolakanAnjuranMedis"] = Letter("Penolakan Anjuran Medis", "surat_penolakan_anjuran_medis", "no_surat", "tanggal", false,
            Guardian(), X("hubungan", "Hubungan"), X("alasan_penolakan", "Alasan"), X("informasi_risiko_penolakan", "Informasi Risiko")),
        ["btnPersetujuanPemeriksaanHIV"] = Letter("Persetujuan Pemeriksaan HIV", "surat_persetujuan_pemeriksaan_hiv", "no_surat", "tanggal", false,
            X("nik", "NIK Petugas")),
        ["btnSuratPernyataanMemilihDPJP"] = Letter("Surat Pernyataan Memilih DPJP", "surat_pernyataan_memilih_dpjp", "no_pernyataan", "tanggal", true,
            X("pembuat_pernyataan", "Pembuat Pernyataan"), X("hubungan_pembuat_pernyataan", "Hubungan"), X("saksi_keluarga", "Saksi Keluarga")),
        ["btnSuratSerahTerimaBarangAnggotaTubuh"] = Letter("Serah Terima Anggota Tubuh/Barang", "surat_serah_terima_barang_anggota_tubuh", "no_pernyataan", "tanggal", false,
            X("jenis_barang", "Jenis"), X("uraian_barang", "Uraian"), X("jumlah_barang", "Jumlah"), X("kondisi_barang", "Kondisi"),
            Guardian(), X("hubungan", "Hubungan")),
        ["btnSuratPermintaanBinrohtal"] = Letter("Persetujuan Bimbingan Rohani & Mental", "permintaan_binrohtal", "no_surat", "tanggal", true,
            X("jns_permintaan", "Jenis Permintaan"), X("agama", "Agama"), X("jns_pelayanan", "Jenis Pelayanan"), X("respon", "Respon"),
            X("keterangan", "Keterangan")),
        ["btnSuratPermintaanPerlindunganDariKekerasan"] = Letter("Permintaan Perlindungan Diri Dari Kekerasan", "surat_perlindungan_dari_kekerasan", "no_surat", "tanggal", false,
            Guardian(), X("hubungan", "Hubungan"), X("no_telp", "Telepon")),
        ["btnSuratPermohonanPrivasi"] = Letter("Surat Permohonan Privasi", "surat_permohonan_privasi", "no_surat", "tanggal", false,
            X("kategori_privasi", "Kategori"), X("alasan", "Alasan"), Guardian(), X("bertindak_atas", "Bertindak Atas")),
        ["btnSuratPermintaanSecondOpinion"] = Letter("Surat Permintaan Second Opinion", "surat_permintaan_second_opinion", "no_pernyataan", "tanggal", true,
            X("pembuat_pernyataan", "Pembuat Pernyataan"), X("hubungan_pembuat_pernyataan", "Hubungan"), X("saksi_keluarga", "Saksi Keluarga")),
        ["btnSuratPenolakanResusitasi"] = Letter("Surat Penolakan Resusitasi", "surat_penolakan_resusitasi", "no_pernyataan", "tanggal", true,
            X("pembuat_pernyataan", "Pembuat Pernyataan"), X("hubungan_pembuat_pernyataan", "Hubungan"), X("saksi_keluarga", "Saksi Keluarga")),
        ["btnSuratPengajuanCutiPerawatan"] = Letter("Surat Pengajuan Cuti Perawatan", "surat_pengajuan_cuti_pasien", "no_surat", "tanggal", true,
            X("pembuat_pengajuan", "Pembuat Pengajuan"), X("hubungan_pembuat_pengajuan", "Hubungan"), X("alasan_cuti", "Alasan"),
            X("mulai_cuti", "Mulai Cuti"), X("kembali_dari_cuti", "Kembali")),
    };
}
