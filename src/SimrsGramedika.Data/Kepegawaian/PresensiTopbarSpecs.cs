using SimrsGramedika.Data.Master;

namespace SimrsGramedika.Data.Kepegawaian;

public static class PresensiTopbarSpecs
{
    public static MasterSpec PengajuanSendiri(string nik)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nik);
        var spec = MenuCSpecs.Masters["btnPengajuanCuti"];
        return spec with
        {
            ListSql = spec.ListSql.Replace("WHERE c.tanggal", "WHERE c.nik=@p3 AND c.tanggal", StringComparison.Ordinal),
            ListParameters = [nik],
            Fields = spec.Fields.Where(f => f.Column is not ("nik" or "status"))
                .Select(f => f.Column is "alamat" or "kepentingan" or "nik_pj" ? f with { Required = true } : f).ToArray(),
            ComputedColumns = ["nik", "status"],
            BeforeSave = async (db, values, keys) =>
            {
                if (values.GetValueOrDefault("tanggal_awal") is not DateTime awal
                    || values.GetValueOrDefault("tanggal_akhir") is not DateTime akhir || akhir.Date < awal.Date
                    || Convert.ToInt64(values.GetValueOrDefault("jumlah")) <= 0)
                    throw new ArgumentException("Periksa tanggal dan jumlah hari cuti.");
                values["nik"] = nik;
                if (keys is null) values["status"] = "Proses Pengajuan";
                else await PastikanBisaDiubahAsync(db, nik, keys);
            },
            BeforeDelete = (db, keys) => PastikanBisaDiubahAsync(db, nik, keys),
        };
    }

    private static async Task PastikanBisaDiubahAsync(Sql.Db db, string nik, Dictionary<string, object?> keys)
    {
        var baris = await db.FirstAsync(
            "SELECT status FROM pengajuan_cuti WHERE no_pengajuan=@p0 AND nik=@p1 FOR UPDATE",
            keys["no_pengajuan"], nik);
        if (baris is null || baris.S("status") == "Disetujui")
            throw new InvalidOperationException("Pengajuan bukan milik pengguna atau sudah disetujui.");
    }

    public static readonly ReportSpec BelumDatang = new("Belum Datang", """
        SELECT p.nik,p.nama,p.jk,p.jbtn,p.jnj_jabatan,d.nama AS departemen,p.bidang
        FROM pegawai p JOIN departemen d ON d.dep_id=p.departemen
        WHERE p.stts_aktif<>'KELUAR'
          AND NOT EXISTS (SELECT 1 FROM temporary_presensi t WHERE t.id=p.id)
          AND CONCAT_WS(' ',p.nik,p.nama,p.jk,p.jbtn,p.jnj_jabatan,d.nama,p.bidang) LIKE @p0
        ORDER BY p.nik
        """,
        [("nik","NIK"),("nama","Nama"),("jk","Jenis Kelamin"),("jbtn","Jabatan"),
         ("jnj_jabatan","Jenjang"),("departemen","Departemen"),("bidang","Bidang")], ReportPeriod.None);

    public static readonly ReportSpec SudahPulang = new("Sudah Pulang", """
        SELECT p.nik,p.nama,r.shift,r.jam_datang,r.jam_pulang,r.status,r.keterlambatan,r.durasi,r.keterangan
        FROM pegawai p JOIN rekap_presensi r ON r.id=p.id
        WHERE p.stts_aktif<>'KELUAR' AND r.jam_datang>=CURRENT_DATE
          AND r.jam_datang<CURRENT_DATE+INTERVAL 1 DAY AND r.durasi<>''
          AND CONCAT_WS(' ',p.nik,p.nama,r.shift,r.jam_datang,r.jam_pulang,r.status,r.keterlambatan,r.keterangan) LIKE @p0
        ORDER BY r.jam_datang,p.nik
        """,
        [("nik","NIK"),("nama","Nama"),("shift","Shift"),("jam_datang","Datang"),("jam_pulang","Pulang"),
         ("status","Status"),("keterlambatan","Keterlambatan"),("durasi","Durasi"),("keterangan","Keterangan")], ReportPeriod.None);
}
