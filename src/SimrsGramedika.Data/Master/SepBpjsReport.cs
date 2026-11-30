namespace SimrsGramedika.Data.Master;

public static class SepBpjsReport
{
    public const string Izin = "bpjs_sep";
    public const string IzinKontrol = "bpjs_surat_kontrol";
    public const string IzinRujukan = "bpjs_rujukan_keluar";

    public static readonly ReportSpec SuratKontrol = new("Surat Kontrol BPJS", "",
        [("no_surat","No. Surat"),("no_sep","No. SEP"),("tgl_surat","Tgl. Surat"),
         ("tgl_rencana","Rencana Kontrol"),("nm_poli_bpjs","Poli"),("nm_dokter_bpjs","Dokter")],
        ReportPeriod.None, "Surat kontrol tersimpan untuk kunjungan ini.")
    {
        VisitSql = """
            SELECT k.no_surat,k.no_sep,k.tgl_surat,k.tgl_rencana,k.nm_poli_bpjs,k.nm_dokter_bpjs
            FROM bridging_surat_kontrol_bpjs k JOIN bridging_sep s ON s.no_sep=k.no_sep
            WHERE s.no_rawat=@p1 AND CONCAT_WS(' ',k.no_surat,k.no_sep,k.nm_poli_bpjs,k.nm_dokter_bpjs) LIKE @p0
            ORDER BY k.tgl_surat DESC,k.no_surat
            """,
    };

    public static readonly ReportSpec RujukanKeluar = new("Rujukan Keluar BPJS", "",
        [("no_rujukan","No. Rujukan"),("no_sep","No. SEP"),("tglRujukan","Tgl. Rujukan"),
         ("tglRencanaKunjungan","Rencana Kunjungan"),("nm_ppkDirujuk","Faskes Tujuan"),
         ("nama_poliRujukan","Poli Tujuan"),("tipeRujukan","Jenis Rujukan")],
        ReportPeriod.None, "Rujukan keluar BPJS tersimpan untuk kunjungan ini.")
    {
        VisitSql = """
            SELECT r.no_rujukan,r.no_sep,r.tglRujukan,r.tglRencanaKunjungan,r.nm_ppkDirujuk,r.nama_poliRujukan,r.tipeRujukan
            FROM bridging_rujukan_bpjs r JOIN bridging_sep s ON s.no_sep=r.no_sep
            WHERE s.no_rawat=@p1 AND CONCAT_WS(' ',r.no_rujukan,r.no_sep,r.nm_ppkDirujuk,r.nama_poliRujukan) LIKE @p0
            ORDER BY r.tglRujukan DESC,r.no_rujukan
            """,
    };

    public static readonly ReportSpec Kunjungan = new(
        "SEP BPJS",
        "",
        [("no_sep", "No. SEP"), ("tglsep", "Tgl. SEP"), ("layanan", "Layanan"),
         ("no_rujukan", "No. Rujukan"), ("nmpolitujuan", "Poli Tujuan"),
         ("nama_pasien", "Nama Pasien"), ("no_kartu", "No. Kartu BPJS")],
        ReportPeriod.None, "SEP yang sudah tersimpan pada kunjungan ini. Penerbitan SEP dilakukan di aplikasi bridging.")
    {
        VisitSql = """
            SELECT no_sep,tglsep,CASE jnspelayanan WHEN '1' THEN 'Rawat Inap' WHEN '2' THEN 'Rawat Jalan' ELSE '' END AS layanan,
                   no_rujukan,nmpolitujuan,nama_pasien,no_kartu
            FROM bridging_sep
            WHERE no_rawat=@p1 AND CONCAT_WS(' ',no_sep,no_rujukan,nmpolitujuan,nama_pasien,no_kartu) LIKE @p0
            ORDER BY tglsep DESC,no_sep
            """,
    };
}
