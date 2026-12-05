namespace SimrsGramedika.Data.Master;

public static class DashboardSpecs
{
    public static readonly ReportSpec BedBangsal = new("Info Bed per Bangsal", """
        SELECT b.nm_bangsal,COUNT(k.kd_kamar) AS total,
            SUM(CASE WHEN k.status='ISI' THEN 1 ELSE 0 END) AS isi,
            SUM(CASE WHEN k.status='KOSONG' THEN 1 ELSE 0 END) AS kosong
        FROM bangsal b LEFT JOIN kamar k ON k.kd_bangsal=b.kd_bangsal AND k.statusdata='1'
        WHERE b.status='1' AND EXISTS (SELECT 1 FROM kamar terdaftar WHERE terdaftar.kd_bangsal=b.kd_bangsal)
        GROUP BY b.kd_bangsal,b.nm_bangsal ORDER BY b.nm_bangsal
        """, [("nm_bangsal", "Bangsal"), ("total", "Total"), ("isi", "Terisi"), ("kosong", "Kosong")], ReportPeriod.None);

    public static readonly ReportSpec BedKelas = new("Info Bed per Kelas", """
        SELECT kelas,COUNT(*) AS total,SUM(CASE WHEN status='ISI' THEN 1 ELSE 0 END) AS isi,
            SUM(CASE WHEN status='KOSONG' THEN 1 ELSE 0 END) AS kosong
        FROM kamar WHERE statusdata='1' GROUP BY kelas ORDER BY kelas
        """, [("kelas", "Kelas"), ("total", "Total"), ("isi", "Terisi"), ("kosong", "Kosong")], ReportPeriod.None);

    public static readonly ReportSpec JadwalDokter = new("Info Jadwal Dokter Hari Ini", """
        SELECT d.nm_dokter,p.nm_poli,j.jam_mulai,j.jam_selesai
        FROM jadwal j JOIN dokter d ON d.kd_dokter=j.kd_dokter JOIN poliklinik p ON p.kd_poli=j.kd_poli
        WHERE j.hari_kerja=ELT(WEEKDAY(CURRENT_DATE)+1,'SENIN','SELASA','RABU','KAMIS','JUMAT','SABTU','AKHAD')
        ORDER BY j.jam_mulai,p.nm_poli,d.nm_dokter
        """, [("nm_dokter", "Dokter"), ("nm_poli", "Poli"), ("jam_mulai", "Mulai"), ("jam_selesai", "Selesai")], ReportPeriod.None);

    public static readonly ReportSpec JadwalOperasi = new("Jadwal Operasi Hari Ini", """
        SELECT b.no_rawat,CONCAT(r.umurdaftar,' ',r.sttsumur) AS umur,p.jk,b.jam_mulai,b.jam_selesai,
            b.status,o.nm_perawatan,d.nm_dokter,k.nm_ruang_ok
        FROM booking_operasi b JOIN reg_periksa r ON r.no_rawat=b.no_rawat
        JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis JOIN paket_operasi o ON o.kode_paket=b.kode_paket
        JOIN dokter d ON d.kd_dokter=b.kd_dokter JOIN ruang_ok k ON k.kd_ruang_ok=b.kd_ruang_ok
        WHERE b.tanggal=CURRENT_DATE ORDER BY b.jam_mulai,b.no_rawat
        """, [("no_rawat", "No. Rawat"), ("umur", "Umur"), ("jk", "JK"), ("jam_mulai", "Mulai"), ("jam_selesai", "Selesai"),
            ("status", "Status"), ("nm_perawatan", "Tindakan"), ("nm_dokter", "Dokter"), ("nm_ruang_ok", "Ruang OK")], ReportPeriod.None);

    public static readonly ReportSpec AntreanMobileJkn = new("Antrean Mobile JKN Hari Ini", """
        SELECT a.norm,a.nomorkartu,COALESCE((SELECT MIN(d.nm_dokter_bpjs) FROM maping_dokter_dpjpvclaim d
            WHERE d.kd_dokter_bpjs=a.kodedokter),a.kodedokter) AS dokter,
            a.jampraktek,a.jeniskunjungan,a.nomorreferensi,a.status,a.validasi,a.nobooking
        FROM referensi_mobilejkn_bpjs a WHERE a.tanggalperiksa=CURRENT_DATE
        ORDER BY a.validasi,a.nobooking
        """, [("norm", "No. RM"), ("nomorkartu", "No. Kartu"), ("dokter", "Dokter"), ("jampraktek", "Jam Praktik"),
            ("jeniskunjungan", "Jenis Kunjungan"), ("nomorreferensi", "No. Referensi"), ("status", "Status"),
            ("validasi", "Validasi"), ("nobooking", "Kode Booking")], ReportPeriod.None);
}
