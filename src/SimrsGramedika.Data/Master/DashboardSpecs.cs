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

    public static readonly ReportSpec PerjalananPasien = new("Perjalanan Pasien Hari Ini dan Rawat Inap Aktif", """
        SELECT r.tgl_registrasi,r.jam_reg,r.no_rawat,r.no_rkm_medis,p.nm_pasien,
            r.status_lanjut AS jenis_rawat,
            CASE WHEN r.status_lanjut='Ralan' THEN COALESCE(pol.nm_poli,'-')
                 ELSE COALESCE((SELECT CONCAT(ki.kd_kamar,' / ',b.nm_bangsal)
                     FROM kamar_inap ki JOIN kamar k ON k.kd_kamar=ki.kd_kamar
                     JOIN bangsal b ON b.kd_bangsal=k.kd_bangsal
                     WHERE ki.no_rawat=r.no_rawat AND ki.stts_pulang='-'
                     ORDER BY ki.tgl_masuk DESC,ki.jam_masuk DESC LIMIT 1),'Belum masuk kamar') END AS lokasi,
            COALESCE(d.nm_dokter,'-') AS dokter,COALESCE(r.stts,'-') AS status_kunjungan,
            CASE WHEN (r.status_lanjut='Ralan' AND EXISTS(SELECT 1 FROM pemeriksaan_ralan x WHERE x.no_rawat=r.no_rawat))
                       OR (r.status_lanjut='Ranap' AND EXISTS(SELECT 1 FROM pemeriksaan_ranap x WHERE x.no_rawat=r.no_rawat))
                 THEN 'Ada catatan' ELSE 'Belum tercatat' END AS catatan_klinis,
            CONCAT(
                (SELECT COUNT(*) FROM permintaan_lab x WHERE x.no_rawat=r.no_rawat) +
                (SELECT COUNT(*) FROM permintaan_labpa x WHERE x.no_rawat=r.no_rawat) +
                (SELECT COUNT(*) FROM permintaan_labmb x WHERE x.no_rawat=r.no_rawat),
                ' order; ',
                (SELECT COUNT(*) FROM permintaan_lab x WHERE x.no_rawat=r.no_rawat AND (x.tgl_hasil='0000-00-00' OR x.tgl_hasil IS NULL)) +
                (SELECT COUNT(*) FROM permintaan_labpa x WHERE x.no_rawat=r.no_rawat AND (x.tgl_hasil='0000-00-00' OR x.tgl_hasil IS NULL)) +
                (SELECT COUNT(*) FROM permintaan_labmb x WHERE x.no_rawat=r.no_rawat AND (x.tgl_hasil='0000-00-00' OR x.tgl_hasil IS NULL)),
                ' belum hasil') AS laboratorium,
            CONCAT((SELECT COUNT(*) FROM permintaan_radiologi x WHERE x.no_rawat=r.no_rawat),
                ' order; ',
                (SELECT COUNT(*) FROM permintaan_radiologi x WHERE x.no_rawat=r.no_rawat AND (x.tgl_hasil='0000-00-00' OR x.tgl_hasil IS NULL)),
                ' belum hasil') AS radiologi,
            CONCAT((SELECT COUNT(*) FROM resep_obat x WHERE x.no_rawat=r.no_rawat),
                ' resep; ',
                (SELECT COUNT(*) FROM resep_obat x WHERE x.no_rawat=r.no_rawat AND x.tgl_penyerahan='0000-00-00'),
                ' belum diserahkan') AS farmasi,
            r.status_bayar
        FROM reg_periksa r
        JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
        LEFT JOIN poliklinik pol ON pol.kd_poli=r.kd_poli
        LEFT JOIN dokter d ON d.kd_dokter=r.kd_dokter
        WHERE COALESCE(r.stts,'')<>'Batal'
          AND ((r.status_lanjut='Ralan' AND r.tgl_registrasi=CURRENT_DATE)
               OR (r.status_lanjut='Ranap' AND EXISTS(
                   SELECT 1 FROM kamar_inap aktif WHERE aktif.no_rawat=r.no_rawat AND aktif.stts_pulang='-')))
        ORDER BY CASE WHEN r.status_lanjut='Ranap' AND EXISTS(
                     SELECT 1 FROM kamar_inap aktif WHERE aktif.no_rawat=r.no_rawat AND aktif.stts_pulang='-') THEN 0 ELSE 1 END,
                 r.tgl_registrasi DESC,r.jam_reg,r.no_rawat
        """, [
            ("tgl_registrasi", "Tgl Daftar"), ("jam_reg", "Jam"), ("no_rawat", "No. Rawat"),
            ("no_rkm_medis", "No. RM"), ("nm_pasien", "Pasien"), ("jenis_rawat", "Jenis"),
            ("lokasi", "Poli / Kamar"), ("dokter", "Dokter"), ("status_kunjungan", "Status Kunjungan"),
            ("catatan_klinis", "Catatan Klinis"), ("laboratorium", "Laboratorium"),
            ("radiologi", "Radiologi"), ("farmasi", "Farmasi"), ("status_bayar", "Pembayaran"),
        ], ReportPeriod.None, "Rawat jalan hari ini dan pasien rawat inap yang masih menempati kamar. Indikator hanya membaca catatan/status yang tersimpan; konfirmasi klinis tetap dilakukan di modul pelayanan.");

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
