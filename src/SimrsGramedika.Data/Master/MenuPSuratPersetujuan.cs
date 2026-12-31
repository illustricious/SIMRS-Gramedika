namespace SimrsGramedika.Data.Master;

/// <summary>
/// Surat persetujuan dan pernyataan pasien (Menu P) yang diisi dari kunjungan, seperti jendela <c>Surat*</c> di Khanza:
/// nomor otomatis prefiks + tanggal + urutan, simpan, ubah dan hapus. Dihasilkan dari DDL dan nomor otomatis Java.
/// Antrean tanda tangan ada di <see cref="AntreanTandaTangan"/>; fotonya diambil aplikasi web Khanza.
/// </summary>
public static class MenuPSuratPersetujuan
{
    private const string VisitLookup = """
        SELECT r.no_rawat AS kode, CONCAT(r.no_rawat,' - ',p.nm_pasien,' (',r.no_rkm_medis,')') AS nama
        FROM reg_periksa r JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
        WHERE r.tgl_registrasi>=CURDATE()-INTERVAL 90 DAY{0}
        ORDER BY r.tgl_registrasi DESC,r.jam_reg DESC LIMIT 3000
        """;

    private static MasterField Txt(string column, string label, int len, bool required = true) => new(column, label, MaxLen: len, Required: required);
    private static MasterField Dt(string column, string label) => new(column, label, FieldKind.Date);
    private static MasterField Pick(string column, string label, params string[] choices) =>
        new(column, label, FieldKind.Choice, Choices: choices, Required: true) { Default = choices[0] };
    private static MasterField Dr() => new("kd_dokter", "Dokter", FieldKind.Lookup, Required: true,
        LookupSql: "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter WHERE status='1' ORDER BY nm_dokter");
    private static MasterField Petugas() => new("nip", "Petugas", FieldKind.Lookup, Required: true,
        LookupSql: "SELECT nip AS kode,nama FROM petugas WHERE status='1' ORDER BY nama");
    private static MasterField Pegawai() => new("nik", "Pegawai", FieldKind.Lookup, Required: true,
        LookupSql: "SELECT nik AS kode,nama FROM pegawai WHERE stts_aktif<>'KELUAR' ORDER BY nama");
    private static MasterField Penolakan() => new("kode_penolakan", "Alasan Penolakan", FieldKind.Lookup, Required: true,
        LookupSql: "SELECT kode_penolakan AS kode,nama_penolakan AS nama FROM master_menolak_anjuran_medis ORDER BY nama_penolakan");
    private static MasterField Bangsal() => new("kd_bangsal", "Bangsal", FieldKind.Lookup, Required: true,
        LookupSql: "SELECT kd_bangsal AS kode,nm_bangsal AS nama FROM bangsal WHERE status='1' ORDER BY nm_bangsal");

    private static MasterSpec Consent(string title, string table, string key, string prefix, int digits, string date, bool dateTime,
        MasterField[] fields, (string Column, string Header)[] listColumns)
    {
        var visits = string.Format(VisitLookup, $" OR r.no_rawat IN (SELECT no_rawat FROM `{table}`)");
        var all = new List<MasterField>
        {
            new(key, "No. Surat", Key: true, AutoKey: true),
            new("no_rawat", "Pasien (kunjungan 90 hari terakhir)", FieldKind.Lookup, Required: true, LookupSql: visits),
            new(date, "Tanggal", dateTime ? FieldKind.DateTime : FieldKind.Date),
        };
        all.AddRange(fields);
        var list = $"""
            SELECT h.*,r.no_rkm_medis,p.nm_pasien FROM `{table}` h
            LEFT JOIN reg_periksa r ON r.no_rawat=h.no_rawat LEFT JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
            WHERE DATE(h.`{date}`) BETWEEN @p1 AND @p2
              AND CONCAT_WS(' ',h.`{key}`,h.no_rawat,r.no_rkm_medis,p.nm_pasien{string.Concat(listColumns.Select(c => ",h.`" + c.Column + "`"))}) LIKE @p0
            ORDER BY h.`{date}` DESC,h.`{key}` DESC
            """;
        return new(title, table, [.. all], list,
            [(key, "No. Surat"), (date, "Tanggal"), ("no_rawat", "No. Rawat"), ("no_rkm_medis", "No. RM"), ("nm_pasien", "Pasien"), .. listColumns],
            $"SELECT IFNULL(MAX(CONVERT(RIGHT(`{key}`,{digits}),SIGNED)),0) FROM `{table}` WHERE DATE(`{date}`)=@p0", digits)
        {
            Period = PeriodFilter.DateRange, AutoKeyPrefix = prefix + "{0:yyyyMMdd}", AutoKeyDateField = date,
            Actions = [AntreanTandaTangan.Untuk(table)],
            Hint = "Pilih kunjungan pasien, isi surat, lalu Simpan. Foto tanda tangan diambil di aplikasi web Khanza sesudah diantrekan; cetak masih di Khanza.",
        };
    }

    /// <summary>Seperti Java: dokter yang dipilih pada surat DPJP dan second opinion ikut dicatat sebagai DPJP rawat inap.</summary>
    private static MasterSpec DenganDpjp(MasterSpec spec, string key) => spec with
    {
        BeforeSave = async (db, v, original) =>
        {
            var rawat = v.GetValueOrDefault("no_rawat") as string ?? "";
            var dokter = v.GetValueOrDefault("kd_dokter") as string ?? "";
            if (original is not null && original.GetValueOrDefault("no_rawat") is string lamaRawat && original.GetValueOrDefault("kd_dokter") is string lamaDokter
                && (lamaRawat != rawat || lamaDokter != dokter))
                await db.ExecAsync("DELETE FROM dpjp_ranap WHERE no_rawat=@p0 AND kd_dokter=@p1", lamaRawat, lamaDokter);
            if (await db.CountAsync("SELECT COUNT(*) FROM dpjp_ranap WHERE no_rawat=@p0 AND kd_dokter=@p1", rawat, dokter) == 0)
                await db.ExecAsync("INSERT INTO dpjp_ranap(no_rawat,kd_dokter) VALUES(@p0,@p1)", rawat, dokter);
        },
        BeforeDelete = async (db, keys) =>
        {
            var row = await db.FirstAsync($"SELECT no_rawat,kd_dokter FROM `{spec.Table}` WHERE `{key}`=@p0", keys[key]);
            if (row is not null) await db.ExecAsync("DELETE FROM dpjp_ranap WHERE no_rawat=@p0 AND kd_dokter=@p1", row.S("no_rawat"), row.S("kd_dokter"));
        },
    };

    public static readonly IReadOnlyDictionary<string, MasterSpec> All = new Dictionary<string, MasterSpec>
    {
        ["btnSuratPernyataanBersediaDirujuk"] = Consent("Surat Pernyataan Bersedia Dirujuk", "surat_pernyataan_bersedia_dirujuk", "no_surat", "PBD", 3, "tanggal", false,
            [Txt("nama_pj", "Pembuat Pernyataan", 50),
             Txt("no_ktppj", "No. KTP PJ", 20),
             Txt("tempat_lahirpj", "Tempat Lahir PJ", 20),
             Dt("lahirpj", "Tgl Lahir PJ"),
             Pick("jkpj", "Jenis Kelamin PJ", "L", "P"),
             Txt("alamatpj", "Alamat PJ", 100),
             Pick("hubungan", "Hubungan", "Diri Sendiri", "Suami", "Istri", "Anak", "Ayah", "Ibu", "Saudara", "Keponakan"),
             Txt("no_telp", "Telepon", 30),
             Petugas()],
            [("nama_pj", "Pembuat Pernyataan"), ("hubungan", "Hubungan"), ("no_telp", "Telepon")]),
        ["btnSuratPernyataanBersediaMenungguDiIGD"] = Consent("Surat Bersedia Menunggu Di IGD/UGD", "surat_kesediaan_menunggu_igd", "no_surat", "KMI", 3, "tanggal", false,
            [Txt("nama_pj", "Pembuat Pernyataan", 50),
             Txt("no_ktppj", "No. KTP PJ", 20),
             Txt("tempat_lahirpj", "Tempat Lahir PJ", 20),
             Dt("lahirpj", "Tgl Lahir PJ"),
             Pick("jkpj", "Jenis Kelamin PJ", "L", "P"),
             Txt("alamatpj", "Alamat PJ", 100),
             Pick("hubungan", "Hubungan", "Diri Sendiri", "Suami", "Istri", "Anak", "Ayah", "Ibu", "Saudara", "Keponakan"),
             Txt("no_telp", "Telepon", 30),
             Petugas()],
            [("nama_pj", "Pembuat Pernyataan"), ("hubungan", "Hubungan"), ("no_telp", "Telepon")]),
        ["btnSuratPengajuanCutiPerawatan"] = Consent("Surat Pengajuan Cuti Perawatan", "surat_pengajuan_cuti_pasien", "no_surat", "PCP", 4, "tanggal", true,
            [Bangsal(),
             Txt("pembuat_pengajuan", "Pembuat Pengajuan", 50, true),
             Txt("alamat_pembuat_pengajuan", "Alamat Pembuat Pengajuan", 100, true),
             Dt("tgl_lahir_pembuat_pengajuan", "Tgl Lahir Pembuat Pengajuan"),
             Pick("jk_pembuat_pengajuan", "Jk Pembuat Pengajuan", "L", "P"),
             Pick("hubungan_pembuat_pengajuan", "Hubungan Pembuat Pengajuan", "Diri Sendiri", "Istri", "Suami", "Kerabat", "Orang Tua", "Anak", "Saudara Kandung", "Teman", "Lain-lain"),
             Txt("notelp", "Notelp", 30, true),
             Txt("alasan_cuti", "Alasan Cuti", 100, true),
             new("mulai_cuti", "Mulai Cuti", FieldKind.DateTime),
             Txt("alamat_selama_cuti", "Alamat Selama Cuti", 100, true),
             new("kembali_dari_cuti", "Kembali Dari Cuti", FieldKind.DateTime),
             Petugas(),
             Dr()],
            [("pembuat_pengajuan", "Pembuat Pengajuan"), ("alamat_pembuat_pengajuan", "Alamat Pembuat Pengajuan"), ("jk_pembuat_pengajuan", "Jk Pembuat Pengajuan"), ("hubungan_pembuat_pengajuan", "Hubungan Pembuat Pengajuan"), ("notelp", "Notelp")]),
        ["btnPenolakanAnjuranMedis"] = Consent("Penolakan Anjuran Medis", "surat_penolakan_anjuran_medis", "no_surat", "PAM", 3, "tanggal", true,
            [Pick("hubungan", "Hubungan", "Suami", "Istri", "Anak", "Ayah", "Ibu", "Saudara", "Keponakan", "Adik", "Kakak", "Orang Tua", "Diri Sendiri", "-"),
             Txt("nama_pj", "Penanggung Jawab", 50, true),
             Txt("umur_pj", "Umur PJ", 3, true),
             Txt("no_ktppj", "No. KTP PJ", 20, true),
             Pick("jkpj", "Jenis Kelamin PJ", "L", "P"),
             Txt("no_telp", "Telepon", 30, true),
             Penolakan(),
             Txt("alasan_penolakan", "Alasan Penolakan", 60, false),
             Txt("informasi_risiko_penolakan", "Informasi Risiko Penolakan", 100, false),
             Pegawai()],
            [("hubungan", "Hubungan"), ("nama_pj", "Penanggung Jawab"), ("umur_pj", "Umur PJ"), ("no_ktppj", "No. KTP PJ"), ("jkpj", "Jenis Kelamin PJ")]),
        ["btnSuratPenolakanResusitasi"] = Consent("Surat Penolakan Resusitasi", "surat_penolakan_resusitasi", "no_pernyataan", "DNR", 3, "tanggal", false,
            [Dr(),
             Petugas(),
             Txt("pembuat_pernyataan", "Pembuat Pernyataan", 50, true),
             Txt("alamat_pembuat_pernyataan", "Alamat Pembuat Pernyataan", 100, true),
             Dt("tgl_lahir_pembuat_pernyataan", "Tgl Lahir Pembuat Pernyataan"),
             Pick("jk_pembuat_pernyataan", "Jk Pembuat Pernyataan", "L", "P"),
             Pick("hubungan_pembuat_pernyataan", "Hubungan Pembuat Pernyataan", "Istri", "Suami", "Kerabat", "Orang Tua", "Anak", "Saudara Kandung", "Teman", "Lain-lain"),
             Txt("saksi_keluarga", "Saksi Keluarga", 50, true)],
            [("kd_dokter", "Dokter"), ("pembuat_pernyataan", "Pembuat Pernyataan"), ("alamat_pembuat_pernyataan", "Alamat Pembuat Pernyataan"), ("jk_pembuat_pernyataan", "Jk Pembuat Pernyataan"), ("hubungan_pembuat_pernyataan", "Hubungan Pembuat Pernyataan")]),
        ["btnSuratPermintaanBinrohtal"] = Consent("Persetujuan Bimbingan Rohani & Mental", "permintaan_binrohtal", "no_surat", "PB", 4, "tanggal", true,
            [Bangsal(),
             Pick("jns_permintaan", "Jns Permintaan", "Pasien Meminta Sendiri", "Keluarga Meminta", "Rekomendasi Petugas"),
             Txt("agama", "Agama", 12, true),
             Pick("jns_pelayanan", "Jns Pelayanan", "Konseling Rohani", "Doa / Pendampingan Spiritual", "Ibadah Khusus", "Pendampingan Menjelang Tindakan Medis", "Pendampingan Pasien Kritis / Akhir Hayat", "Lainnya"),
             Txt("ket_pelayanan", "Ket Pelayanan", 50, true),
             Pick("respon", "Respon", "Tenang", "Cemas Berkurang", "Kooperatif", "Menolak", "Lainnya"),
             Txt("ket_respon", "Ket Respon", 50, true),
             Txt("keterangan", "Keterangan", 100, true),
             Petugas(),
             Dr()],
            [("jns_permintaan", "Jns Permintaan"), ("agama", "Agama"), ("jns_pelayanan", "Jns Pelayanan"), ("ket_pelayanan", "Ket Pelayanan"), ("respon", "Respon")]),
        ["btnSuratPermintaanPerlindunganDariKekerasan"] = Consent("Permintaan Perlindungan Diri Dari Kekerasan", "surat_perlindungan_dari_kekerasan", "no_surat", "PDK", 3, "tanggal", false,
            [Txt("nama_pj", "Penanggung Jawab", 50, true),
             Txt("no_ktppj", "No. KTP PJ", 20, true),
             Txt("tempat_lahirpj", "Tempat Lahirpj", 20, true),
             Dt("lahirpj", "Lahirpj"),
             Pick("jkpj", "Jenis Kelamin PJ", "L", "P"),
             Txt("alamatpj", "Alamatpj", 100, true),
             Pick("hubungan", "Hubungan", "Suami", "Istri", "Anak", "Ayah", "Ibu", "Saudara", "Keponakan"),
             Txt("no_telp", "Telepon", 30, true),
             Petugas()],
            [("nama_pj", "Penanggung Jawab"), ("no_ktppj", "No. KTP PJ"), ("tempat_lahirpj", "Tempat Lahirpj"), ("jkpj", "Jenis Kelamin PJ"), ("alamatpj", "Alamatpj")]),
        ["btnSuratPermintaanSecondOpinion"] = DenganDpjp(Consent("Surat Permintaan Second Opinion", "surat_permintaan_second_opinion", "no_pernyataan", "SO", 3, "tanggal", false,
            [Dr(),
             Petugas(),
             Txt("pembuat_pernyataan", "Pembuat Pernyataan", 50, true),
             Txt("alamat_pembuat_pernyataan", "Alamat Pembuat Pernyataan", 100, true),
             Dt("tgl_lahir_pembuat_pernyataan", "Tgl Lahir Pembuat Pernyataan"),
             Pick("jk_pembuat_pernyataan", "Jk Pembuat Pernyataan", "L", "P"),
             Pick("hubungan_pembuat_pernyataan", "Hubungan Pembuat Pernyataan", "Diri Sendiri", "Istri", "Suami", "Kerabat", "Orang Tua", "Anak", "Saudara Kandung", "Teman", "Lain-lain"),
             Txt("saksi_keluarga", "Saksi Keluarga", 50, true)],
            [("kd_dokter", "Dokter"), ("pembuat_pernyataan", "Pembuat Pernyataan"), ("alamat_pembuat_pernyataan", "Alamat Pembuat Pernyataan"), ("jk_pembuat_pernyataan", "Jk Pembuat Pernyataan"), ("hubungan_pembuat_pernyataan", "Hubungan Pembuat Pernyataan")]), "no_pernyataan"),
        ["btnSuratPermohonanPrivasi"] = Consent("Surat Permohonan Privasi", "surat_permohonan_privasi", "no_surat", "SPV", 3, "tanggal", false,
            [Pick("kategori_privasi", "Kategori Privasi", "Identitas Diri", "Informasi Medis", "Batasan Pengunjung", "Ruangan", "Akses Media", "Administrasi", "Khusus", "Lainnya"),
             Txt("alasan", "Alasan", 200, false),
             Txt("nama_pj", "Penanggung Jawab", 50, true),
             Txt("umur_pj", "Umur PJ", 7, true),
             Txt("no_ktppj", "No. KTP PJ", 20, true),
             Pick("jkpj", "Jenis Kelamin PJ", "L", "P"),
             Pick("bertindak_atas", "Bertindak Atas", "Suami", "Istri", "Anak", "Ayah", "Saudara", "Keponakan", "Cucu", "Kakek", "Nenek", "Kakak", "Adik", "Diri Sendiri", "Ibu"),
             Txt("no_telp", "Telepon", 30, true),
             Txt("alamatpj", "Alamatpj", 70, true),
             Petugas()],
            [("kategori_privasi", "Kategori Privasi"), ("alasan", "Alasan"), ("nama_pj", "Penanggung Jawab"), ("umur_pj", "Umur PJ"), ("no_ktppj", "No. KTP PJ")]),
        ["btnSuratPernyataanMemilihDPJP"] = DenganDpjp(Consent("Surat Pernyataan Memilih DPJP", "surat_pernyataan_memilih_dpjp", "no_pernyataan", "DPJP", 3, "tanggal", false,
            [Dr(),
             Petugas(),
             Txt("pembuat_pernyataan", "Pembuat Pernyataan", 50, true),
             Txt("alamat_pembuat_pernyataan", "Alamat Pembuat Pernyataan", 100, true),
             Dt("tgl_lahir_pembuat_pernyataan", "Tgl Lahir Pembuat Pernyataan"),
             Pick("jk_pembuat_pernyataan", "Jk Pembuat Pernyataan", "L", "P"),
             Pick("hubungan_pembuat_pernyataan", "Hubungan Pembuat Pernyataan", "Diri Sendiri", "Istri", "Suami", "Kerabat", "Orang Tua", "Anak", "Saudara Kandung", "Teman", "Lain-lain"),
             Txt("saksi_keluarga", "Saksi Keluarga", 50, true)],
            [("kd_dokter", "Dokter"), ("pembuat_pernyataan", "Pembuat Pernyataan"), ("alamat_pembuat_pernyataan", "Alamat Pembuat Pernyataan"), ("jk_pembuat_pernyataan", "Jk Pembuat Pernyataan"), ("hubungan_pembuat_pernyataan", "Hubungan Pembuat Pernyataan")]), "no_pernyataan"),
        ["btnPernyataanPasienUmum"] = Consent("Pernyataan Pasien Umum", "surat_pernyataan_pasien_umum", "no_surat", "PPU", 3, "tanggal", false,
            [Txt("nama_pj", "Penanggung Jawab", 50, true),
             Txt("no_ktppj", "No. KTP PJ", 20, true),
             Txt("tempat_lahirpj", "Tempat Lahirpj", 20, true),
             Dt("lahirpj", "Lahirpj"),
             Pick("jkpj", "Jenis Kelamin PJ", "L", "P"),
             Txt("alamatpj", "Alamatpj", 100, true),
             Pick("hubungan", "Hubungan", "Suami", "Istri", "Anak", "Ayah", "Ibu", "Saudara", "Keponakan"),
             Txt("no_telp", "Telepon", 30, true),
             Petugas()],
            [("nama_pj", "Penanggung Jawab"), ("no_ktppj", "No. KTP PJ"), ("tempat_lahirpj", "Tempat Lahirpj"), ("jkpj", "Jenis Kelamin PJ"), ("alamatpj", "Alamatpj")]),
        ["btnPersetujuanPemeriksaanHIV"] = Consent("Persetujuan Pemeriksaan HIV", "surat_persetujuan_pemeriksaan_hiv", "no_surat", "PPHIV", 3, "tanggal", false,
            [Pegawai()],
            [("nik", "Nik")]),
        ["btnPersetujuanPenolakanTindakan"] = Consent("Persetujuan/Penolakan Tindakan", "persetujuan_penolakan_tindakan", "no_pernyataan", "PM", 3, "tanggal", false,
            [Txt("diagnosa", "Diagnosa", 200, false),
             Pick("diagnosa_konfirmasi", "Diagnosa (konfirmasi)", "true", "false"),
             Txt("tindakan", "Tindakan", 200, false),
             Pick("tindakan_konfirmasi", "Tindakan (konfirmasi)", "true", "false"),
             Txt("indikasi_tindakan", "Indikasi Tindakan", 200, false),
             Pick("indikasi_tindakan_konfirmasi", "Indikasi Tindakan (konfirmasi)", "true", "false"),
             Txt("tata_cara", "Tata Cara", 400, false),
             Pick("tata_cara_konfirmasi", "Tata Cara (konfirmasi)", "true", "false"),
             Txt("tujuan", "Tujuan", 200, false),
             Pick("tujuan_konfirmasi", "Tujuan (konfirmasi)", "true", "false"),
             Txt("risiko", "Risiko", 200, false),
             Pick("risiko_konfirmasi", "Risiko (konfirmasi)", "true", "false"),
             Txt("komplikasi", "Komplikasi", 200, false),
             Pick("komplikasi_konfirmasi", "Komplikasi (konfirmasi)", "true", "false"),
             Txt("prognosis", "Prognosis", 200, false),
             Pick("prognosis_konfirmasi", "Prognosis (konfirmasi)", "true", "false"),
             Txt("alternatif_dan_risikonya", "Alternatif Dan Risikonya", 200, false),
             Pick("alternatif_konfirmasi", "Alternatif (konfirmasi)", "true", "false"),
             new("biaya", "Biaya", FieldKind.Number),
             Pick("biaya_konfirmasi", "Biaya (konfirmasi)", "true", "false"),
             Txt("lain_lain", "Lain Lain", 200, false),
             Pick("lain_lain_konfirmasi", "Lain Lain (konfirmasi)", "true", "false"),
             Dr(),
             Petugas(),
             Txt("penerima_informasi", "Penerima Informasi", 50, true),
             Txt("alasan_diwakilkan_penerima_informasi", "Alasan Diwakilkan Penerima Informasi", 40, true),
             Pick("jk_penerima_informasi", "Jk Penerima Informasi", "L", "P"),
             Dt("tanggal_lahir_penerima_informasi", "Tanggal Lahir Penerima Informasi"),
             Txt("umur_penerima_informasi", "Umur Penerima Informasi", 30, true),
             Txt("alamat_penerima_informasi", "Alamat Penerima Informasi", 100, true),
             Txt("no_hp", "No. HP", 40, true),
             Pick("hubungan_penerima_informasi", "Hubungan Penerima Informasi", "Diri Sendiri", "Orang Tua", "Anak", "Saudara Kandung", "Teman", "Lain-lain"),
             Pick("pernyataan", "Pernyataan", "Belum Dikonfirmasi", "Persetujuan", "Penolakan"),
             Txt("saksi_keluarga", "Saksi Keluarga", 50, true)],
            [("diagnosa", "Diagnosa"), ("tindakan", "Tindakan"), ("indikasi_tindakan", "Indikasi Tindakan"), ("tata_cara", "Tata Cara"), ("tujuan", "Tujuan")]),
        ["btnPersetujuanPenundaanPelayanan"] = Consent("Persetujuan Penundaan Pelayanan", "persetujuan_penundaan_pelayanan", "no_surat", "PPP", 3, "tanggal", true,
            [Txt("nama_pj", "Penanggung Jawab", 50, true),
             Txt("umur_pj", "Umur PJ", 3, true),
             Txt("no_ktppj", "No. KTP PJ", 20, true),
             Txt("alamatpj", "Alamatpj", 100, true),
             Txt("no_telppj", "No Telppj", 30, true),
             Pick("hubungan", "Hubungan", "Suami", "Istri", "Anak", "Ayah", "Ibu", "Saudara", "Keponakan", "Diri Sendiri"),
             Txt("ruang", "Ruang", 40, false),
             Txt("dokter_pengirim", "Dokter Pengirim", 40, false),
             Txt("pelayanan_dilakukan", "Pelayanan Dilakukan", 120, false),
             Pick("ditunda_karena", "Ditunda Karena", "Kerusakan Alat", "Kondisi Umum Pasien", "Penundaan Penjadwalan", "Pemadaman Instalasi Listrik", "Lain-lain"),
             Txt("keterangan_ditunda", "Keterangan Ditunda", 50, false),
             Pick("alternatif_diberikan", "Alternatif Diberikan", "Dijadwalkan Ulang", "Dirujuk Ke Layanan Kesehatan Lain", "Dikembalikan Kepada Dokter Pengirim", "Lain-lain"),
             Txt("keterangan_alternatif_diberikan", "Keterangan Alternatif Diberikan", 50, true),
             Petugas(),
             Dr()],
            [("nama_pj", "Penanggung Jawab"), ("umur_pj", "Umur PJ"), ("no_ktppj", "No. KTP PJ"), ("alamatpj", "Alamatpj"), ("no_telppj", "No Telppj")]),
        ["btnPersetujuanRawatInap"] = Consent("Persetujuan Rawat Inap", "surat_persetujuan_rawat_inap", "no_surat", "PRI", 3, "tanggal", false,
            [Txt("nama_pj", "Penanggung Jawab", 50, true),
             Txt("no_ktppj", "No. KTP PJ", 20, true),
             Pick("pendidikan_pj", "Pendidikan Pj", "TS", "TK", "SD", "SMP", "SMA", "SLTA/SEDERAJAT", "D1", "D2", "D3", "D4", "S1", "S2", "S3", "-"),
             Txt("alamatpj", "Alamatpj", 100, true),
             Txt("no_telppj", "No Telppj", 30, true),
             Txt("ruang", "Ruang", 40, false),
             Pick("kelas", "Kelas", "Kelas 1", "Kelas 2", "Kelas 3", "Kelas Utama", "Kelas VIP", "Kelas VVIP"),
             Pick("hubungan", "Hubungan", "Suami", "Istri", "Anak", "Ayah", "Ibu", "Saudara", "Keponakan", "Diri Saya"),
             Pick("hak_kelas", "Hak Kelas", "Kelas 1", "Kelas 2", "Kelas 3", "Kelas Utama", "Kelas VIP", "Kelas VVIP", "-"),
             Txt("nama_alamat_keluarga_terdekat", "Nama Alamat Keluarga Terdekat", 130, false),
             Txt("bayar_secara", "Bayar Secara", 30, false),
             Petugas()],
            [("nama_pj", "Penanggung Jawab"), ("no_ktppj", "No. KTP PJ"), ("pendidikan_pj", "Pendidikan Pj"), ("alamatpj", "Alamatpj"), ("no_telppj", "No Telppj")]),
        ["btnPersetujuanUmum"] = Consent("Persetujuan Umum", "surat_persetujuan_umum", "no_surat", "PSU", 3, "tanggal", false,
            [Pick("pengobatan_kepada", "Pengobatan Kepada", "Suami", "Istri", "Anak", "Ayah", "Ibu", "Saudara", "Keponakan", "Adik", "Kakak", "Orang Tua", "Diri Sendiri", "-"),
             Txt("nilai_kepercayaan", "Nilai Kepercayaan", 50, true),
             Txt("nama_pj", "Penanggung Jawab", 50, true),
             Txt("umur_pj", "Umur PJ", 7, true),
             Txt("no_ktppj", "No. KTP PJ", 20, true),
             Pick("jkpj", "Jenis Kelamin PJ", "L", "P"),
             Pick("bertindak_atas", "Bertindak Atas", "Suami", "Istri", "Anak", "Ayah", "Saudara", "Keponakan", "Cucu", "Kakek", "Nenek", "Kakak", "Adik", "Diri Sendiri", "Ibu"),
             Txt("no_telp", "Telepon", 30, true),
             Petugas()],
            [("pengobatan_kepada", "Pengobatan Kepada"), ("nilai_kepercayaan", "Nilai Kepercayaan"), ("nama_pj", "Penanggung Jawab"), ("umur_pj", "Umur PJ"), ("no_ktppj", "No. KTP PJ")]),
        ["btnPersetujuanPulangAtasPermintanSendiri"] = Consent("Pulang Atas Permintaan Sendiri", "surat_pulang_atas_permintaan_sendiri", "no_surat", "APS", 3, "tgl_pulang", false,
            [Txt("rs_pilihan", "Rs Pilihan", 50, true),
             Txt("nama_pj", "Penanggung Jawab", 50, true),
             Dt("lahir", "Lahir"),
             Txt("umur", "Umur", 3, true),
             Pick("jkpj", "Jenis Kelamin PJ", "L", "P"),
             Txt("alamat", "Alamat", 100, true),
             Pick("hubungan", "Hubungan", "Suami", "Istri", "Anak", "Ayah", "Ibu", "Saudara", "Keponakan"),
             Txt("saksi_keluarga", "Saksi Keluarga", 50, true),
             Petugas()],
            [("rs_pilihan", "Rs Pilihan"), ("nama_pj", "Penanggung Jawab"), ("umur", "Umur"), ("jkpj", "Jenis Kelamin PJ"), ("alamat", "Alamat")]),
        ["btnSuratSerahTerimaBarangAnggotaTubuh"] = Consent("Serah Terima Anggota Tubuh/Barang", "surat_serah_terima_barang_anggota_tubuh", "no_pernyataan", "STB", 3, "tanggal", false,
            [Pick("jenis_barang", "Jenis Barang", "Barang Pasien", "Anggota Tubuh"),
             Txt("uraian_barang", "Uraian Barang", 100, false),
             Txt("jumlah_barang", "Jumlah Barang", 30, false),
             Txt("kondisi_barang", "Kondisi Barang", 100, false),
             Txt("wadah_label", "Wadah Label", 50, false),
             Txt("nama_pj", "Penanggung Jawab", 50, true),
             Txt("no_ktppj", "No. KTP PJ", 20, true),
             Txt("alamatpj", "Alamatpj", 100, true),
             Txt("no_telppj", "No Telppj", 30, true),
             Pick("hubungan", "Hubungan", "Suami", "Istri", "Anak", "Ayah", "Ibu", "Saudara", "Keponakan", "Diri Sendiri", "Teman"),
             Petugas()],
            [("jenis_barang", "Jenis Barang"), ("uraian_barang", "Uraian Barang"), ("jumlah_barang", "Jumlah Barang"), ("kondisi_barang", "Kondisi Barang"), ("wadah_label", "Wadah Label")]),
    };
}
