using SimrsGramedika.Config;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Layar daftar Menu L menurut tile.</summary>
public static class DaftarSpecs
{
    private static Col[] K(params string[] kolom) => kolom.Select(x => x.Split(':', 2)).Select(x => new Col(x[0], x[1])).ToArray();

    private static async Task<List<Row>> SqlAsync(DatabaseSettings s, string sql, params object?[] p)
    {
        await using var db = await Db.OpenAsync(s);
        return await db.QueryAsync(sql, p);
    }

    /// <summary>Database Duta Parking terpisah dari SIMRS (koneksiDBDutaParking).</summary>
    private static DatabaseSettings Parkir(DatabaseSettings s)
    {
        string Isi(string k) => s.KhanzaProperties.GetValueOrDefault(k + "DUTAPARKING", "").Trim();
        if (Isi("HOST").Length == 0 || Isi("DATABASE").Length == 0 || Isi("USER").Length == 0 || !int.TryParse(Isi("PORT"), out var port))
            throw new InvalidOperationException("Setelan database Duta Parking belum lengkap. Impor database.xml Khanza lewat Pengaturan Koneksi.");
        return new() { Host = Isi("HOST"), Port = port, Database = Isi("DATABASE"), User = Isi("USER"), Password = Isi("PAS") };
    }

    private static object Awal(DateOnly d) => d.ToDateTime(TimeOnly.MinValue);
    private static string Mirip(string cari) => "%" + cari.Trim() + "%";

    /// <summary>Referensi TACC PCare (isi cache/taccpcare.iyem Khanza).</summary>
    private static readonly (string Kode, string Nama, string Alasan)[] Tacc =
    [
        ("-1", "Tanpa TACC", ""), ("1", "Time", "< 3 Hari"), ("1", "Time", ">= 3 - 7 Hari"), ("1", "Time", ">= 7 Hari"),
        ("2", "Age", "< 1 Bulan"), ("2", "Age", ">= 1 Bulan s/d < 12 Bulan"), ("2", "Age", ">= 1 Tahun s/d < 5 Tahun"),
        ("2", "Age", ">= 5 Tahun s/d < 12 Tahun"), ("2", "Age", ">= 12 Tahun s/d < 55 Tahun"), ("2", "Age", ">= 55 Tahun"),
        ("3", "Complication", "A09 - Diarrhoea and gastroenteritis of presumed infectious origin"),
        ("4", "Comorbidity", "< 3 Hari"), ("4", "Comorbidity", ">= 3 - 7 Hari"), ("4", "Comorbidity", ">= 7 Hari"),
    ];

    private static DaftarView Reklasifikasi(string judul, string lanjut, DatabaseSettings s) => new(judul,
        K("no_rawat:No. Rawat", "no_rkm_medis:No. RM", "nm_pasien:Pasien", "tgl_registrasi:Tgl. Registrasi", "png_jawab:Penjamin",
          "tindakan:Tindakan", "laborat:Laborat", "radiologi:Radiologi", "operasi:Operasi", "obat:Obat", "kamar:Kamar", "lain:Lainnya",
          "total:Total", "diagnosa:ICD 10", "prosedur:ICD 9", "code_cbg:Kode CBG", "tarif:Tarif INA-CBG", "selisih:Selisih"),
        (dari, sampai, cari) => SqlAsync(s, """
            SELECT x.*,x.total-x.tindakan-x.laborat-x.radiologi-x.operasi-x.obat-x.kamar AS lain,
                   IF(x.tarif IS NULL,NULL,x.tarif-x.total) AS selisih
            FROM (SELECT r.no_rawat,r.no_rkm_medis,p.nm_pasien,r.tgl_registrasi,j.png_jawab,
                   COALESCE(SUM(IF(b.status LIKE 'Ralan%' OR b.status LIKE 'Ranap%',b.totalbiaya,0)),0) AS tindakan,
                   COALESCE(SUM(IF(b.status='Laborat',b.totalbiaya,0)),0) AS laborat,
                   COALESCE(SUM(IF(b.status='Radiologi',b.totalbiaya,0)),0) AS radiologi,
                   COALESCE(SUM(IF(b.status='Operasi',b.totalbiaya,0)),0) AS operasi,
                   COALESCE(SUM(IF(b.status IN ('Obat','Retur Obat','Resep Pulang'),b.totalbiaya,0)),0) AS obat,
                   COALESCE(SUM(IF(b.status='Kamar',b.totalbiaya,0)),0) AS kamar,
                   COALESCE(SUM(b.totalbiaya),0) AS total,
                   (SELECT GROUP_CONCAT(d.kd_penyakit ORDER BY d.prioritas) FROM diagnosa_pasien d WHERE d.no_rawat=r.no_rawat) AS diagnosa,
                   (SELECT GROUP_CONCAT(t.kode ORDER BY t.prioritas) FROM prosedur_pasien t WHERE t.no_rawat=r.no_rawat) AS prosedur,
                   (SELECT g.code_cbg FROM inacbg_grouping_stage1 g JOIN bridging_sep e ON e.no_sep=g.no_sep WHERE e.no_rawat=r.no_rawat LIMIT 1) AS code_cbg,
                   (SELECT g.tarif FROM inacbg_grouping_stage1 g JOIN bridging_sep e ON e.no_sep=g.no_sep WHERE e.no_rawat=r.no_rawat LIMIT 1) AS tarif
                  FROM reg_periksa r JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis JOIN penjab j ON j.kd_pj=r.kd_pj
                  LEFT JOIN billing b ON b.no_rawat=r.no_rawat
                  WHERE r.status_lanjut=@p0 AND r.tgl_registrasi BETWEEN @p1 AND @p2
                    AND CONCAT_WS(' ',r.no_rawat,r.no_rkm_medis,p.nm_pasien,j.png_jawab) LIKE @p3
                  GROUP BY r.no_rawat) x
            ORDER BY x.tgl_registrasi,x.no_rawat
            """, lanjut, Awal(dari), Awal(sampai), Mirip(cari)),
        keterangan: "Biaya dari tagihan yang sudah diproses (tabel billing).", settings: s);

    public static readonly IReadOnlyDictionary<string, Func<DatabaseSettings, DaftarView>> Tiles =
        new Dictionary<string, Func<DatabaseSettings, DaftarView>>
    {
        ["btnReklasifikasiRalan"] = s => Reklasifikasi("Reklasifikasi Ralan", "Ralan", s),
        ["btnReklasifikasiRanap"] = s => Reklasifikasi("Reklasifikasi Ranap", "Ranap", s),
        ["btnCekPCareTACC"] = s => new("Referensi TACC PCare", K("kode:Kode", "nama:Nama TACC", "alasan:Alasan TACC"),
            (_, _, cari) => Task.FromResult(Tacc.Where(t => $"{t.Nama} {t.Alasan}".Contains(cari.Trim(), StringComparison.OrdinalIgnoreCase))
                .Select(t => new Row(new() { ["kode"] = t.Kode, ["nama"] = t.Nama, ["alasan"] = t.Alasan })).ToList()),
            pakaiTanggal: false, settings: s),
        ["btnCekInhealthPoli"] = s => new("Referensi Poli Inhealth", K("KDPOLI:Kode", "NMPOLI:Nama"),
            (_, _, cari) => cari.Trim().Length == 0 ? Task.FromResult(new List<Row>()) : new InhealthService(s).PoliAsync(cari),
            pakaiTanggal: false, labelCari: "Nama Poli", settings: s),
        ["btnCekInhealthFaskes"] = s => new("Referensi Faskes Inhealth", K("KDPROVIDER:Kode", "NMPROVIDER:Nama", "LOKASI:Lokasi"),
            (_, _, cari) => cari.Trim().Length == 0 ? Task.FromResult(new List<Row>()) : new InhealthService(s).FaskesAsync(cari),
            pakaiTanggal: false, labelCari: "Nama Faskes", settings: s),
        ["btnKirimTagihanInheath"] = s => new("Tagihan Inhealth",
            K("no_sjp:No. SJP", "no_rawat:No. Rawat", "tglsep:Tgl. SJP", "nomr:No. RM", "nama_pasien:Pasien", "no_kartu:No. Kartu",
              "nmpolitujuan:Poli", "diagawal:Diagnosa", "total:Total Tagihan"),
            (dari, sampai, cari) => SqlAsync(s, """
                SELECT i.*,(SELECT COALESCE(SUM(b.totalbiaya),0) FROM billing b WHERE b.no_rawat=i.no_rawat) AS total
                FROM bridging_inhealth i WHERE i.tglsep>=@p0 AND i.tglsep<@p1
                  AND CONCAT_WS(' ',i.no_sjp,i.no_rawat,i.nomr,i.nama_pasien) LIKE @p2 ORDER BY i.tglsep
                """, Awal(dari), Awal(sampai.AddDays(1)), Mirip(cari)),
            settings: s),
        ["btnBPJSResepObatApotek"] = s =>
        {
            var apotek = new ApotekService(s);
            return new("Resep Obat Apotek BPJS",
                K("NOAPOTIK:No. SEP Apotek", "NOSEP_KUNJUNGAN:No. SEP Kunjungan", "NORESEP:No. Resep", "NOKARTU:No. Kartu", "NAMA:Peserta",
                  "KDJNSOBAT:Jenis", "TGLENTRY:Tgl. Entry", "TGLRESEP:Tgl. Resep", "TGLPELRSP:Tgl. Pelayanan", "BYTAGRSP:Tagihan", "BYVERRSP:Verifikasi"),
                (dari, sampai, cari) => apotek.ResepAsync("0", dari, sampai, cari),
                aksi: [new("Hapus Resep", r => $"Hapus resep {r.S("NORESEP")} milik {r.S("NAMA")} dari Apotek BPJS?", apotek.HapusResepAsync)],
                settings: s);
        },
        ["btnBPJSDaftarPelayananObatApotek"] = s =>
        {
            var apotek = new ApotekService(s);
            return new("Daftar Pelayanan Obat Apotek BPJS",
                K("noSepApotek:No. SEP Apotek", "noSepAsal:No. SEP Asal", "noresep:No. Resep", "nmpst:Peserta", "tglpelayanan:Tgl. Pelayanan",
                  "kodeobat:Kode Obat", "namaobat:Nama Obat", "tipeobat:Tipe", "signa1:Signa 1", "signa2:Signa 2", "hari:Hari",
                  "jumlah:Jumlah", "harga:Harga"),
                (_, _, cari) => apotek.PelayananAsync(cari), pakaiTanggal: false, labelCari: "No. SEP Apotek",
                aksi: [new("Hapus Obat", r => $"Hapus {r.S("namaobat")} dari pelayanan {r.S("noSepApotek")}?", apotek.HapusObatAsync)],
                settings: s);
        },
        ["btnObatApolApotekBPJS"] = s => new("Obat ApOL Apotek BPJS",
            K("no_sep:No. SEP", "no_sep_apotek:No. SEP Apotek", "tgl_sep:Tgl. SEP", "nama_pasien:Pasien", "kdjenis:Jenis", "no_resep:No. Resep",
              "tgl_resep:Tgl. Resep", "tgl_pelayanan:Tgl. Pelayanan", "iterasi:Iterasi"),
            (dari, sampai, cari) => SqlAsync(s, """
                SELECT a.*,e.nama_pasien FROM bridging_resep_apotek_bpjs a JOIN bridging_sep e ON e.no_sep=a.no_sep
                WHERE a.tgl_resep>=@p0 AND a.tgl_resep<@p1
                  AND CONCAT_WS(' ',a.no_sep,a.no_sep_apotek,a.no_resep,e.nama_pasien) LIKE @p2 ORDER BY a.tgl_resep
                """, Awal(dari), Awal(sampai.AddDays(1)), Mirip(cari)),
            keterangan: "Hanya melihat data yang sudah dikirim.", settings: s),
        ["btnPermintaanResepIterasiApotekBPJS"] = s => new("Permintaan Resep Iterasi Apotek BPJS",
            K("no_sep:No. SEP", "no_rawat:No. Rawat", "nomr:No. RM", "nama_pasien:Pasien", "no_kartu:No. Kartu", "no_resep_awal:Resep Awal",
              "tgl_resep_awal:Tgl. Resep Awal", "no_resep:No. Resep", "status_iter:Iterasi", "nmdpdjp:DPJP", "tgl_peresepan:Tgl. Peresepan",
              "tgl_penyerahan:Tgl. Penyerahan"),
            (dari, sampai, cari) => SqlAsync(s, """
                SELECT a.no_sep,e.no_rawat,e.nomr,e.nama_pasien,e.no_kartu,i.no_resep_awal,a.tgl_resep AS tgl_resep_awal,i.no_resep,i.status_iter,
                       e.nmdpdjp,o.tgl_peresepan,IF(o.tgl_penyerahan='0000-00-00','',o.tgl_penyerahan) AS tgl_penyerahan
                FROM bridging_resep_apotek_bpjs a JOIN bridging_sep e ON e.no_sep=a.no_sep
                JOIN permintaan_resep_iterasi_bpjs i ON i.no_resep_awal=a.no_resep JOIN resep_obat o ON o.no_resep=i.no_resep
                WHERE a.tgl_resep>=@p0 AND a.tgl_resep<@p1
                  AND CONCAT_WS(' ',a.no_sep,e.no_rawat,e.nama_pasien,e.nomr,i.no_resep_awal,i.no_resep,i.status_iter,e.nmdpdjp) LIKE @p2
                ORDER BY o.tgl_peresepan
                """, Awal(dari), Awal(sampai.AddDays(1)), Mirip(cari)),
            settings: s),
        ["btnPCareBeriObat"] = s =>
        {
            var pcare = new PcareService(s);
            return new("Pemberian Obat PCare",
                K("no_rawat:No. Rawat", "noKunjungan:No. Kunjungan", "kdObatSK:Kode PCare", "tgl_perawatan:Tanggal", "jam:Jam",
                  "kode_brng:Kode Obat", "nama_brng:Nama Obat", "no_batch:No. Batch", "no_faktur:No. Faktur"),
                (dari, sampai, cari) => SqlAsync(s, """
                    SELECT o.*,d.nama_brng FROM pcare_obat_diberikan o JOIN databarang d ON d.kode_brng=o.kode_brng
                    WHERE o.tgl_perawatan BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',o.no_rawat,o.noKunjungan,d.nama_brng) LIKE @p2
                    ORDER BY o.tgl_perawatan,o.jam
                    """, Awal(dari), Awal(sampai), Mirip(cari)),
                keterangan: "Hapus hanya membatalkan di PCare. Tagihan dan stok dibatalkan lewat Pemberian Obat.",
                aksi: [new("Hapus di PCare", r => $"Hapus {r.S("nama_brng")} dari kunjungan PCare {r.S("noKunjungan")}?", pcare.HapusObatAsync)],
                settings: s);
        },
        ["btnPCareBeriTindakan"] = s =>
        {
            var pcare = new PcareService(s);
            return new("Pemberian Tindakan PCare",
                K("asal:Asal", "no_rawat:No. Rawat", "noKunjungan:No. Kunjungan", "kdTindakanSK:Kode PCare", "tgl_perawatan:Tanggal",
                  "jam:Jam", "kd_jenis_prw:Kode Tindakan", "biaya_rawat:Biaya"),
                (dari, sampai, cari) => SqlAsync(s, """
                    SELECT * FROM (
                        SELECT 'Ralan' AS asal,no_rawat,noKunjungan,kdTindakanSK,tgl_perawatan,jam,kd_jenis_prw,biaya_rawat FROM pcare_tindakan_ralan_diberikan
                        UNION ALL
                        SELECT 'Ranap',no_rawat,noKunjungan,kdTindakanSK,tgl_perawatan,jam,kd_jenis_prw,biaya_rawat FROM pcare_tindakan_ranap_diberikan) t
                    WHERE t.tgl_perawatan BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',t.no_rawat,t.noKunjungan,t.kd_jenis_prw) LIKE @p2
                    ORDER BY t.tgl_perawatan,t.jam
                    """, Awal(dari), Awal(sampai), Mirip(cari)),
                keterangan: "Hapus hanya membatalkan di PCare. Tagihan dibatalkan lewat layar tindakan.",
                aksi: [new("Hapus di PCare", r => $"Hapus tindakan {r.S("kd_jenis_prw")} dari kunjungan PCare {r.S("noKunjungan")}?", pcare.HapusTindakanAsync)],
                settings: s);
        },
        ["btnPCarePesertaKegiatanKelompok"] = s =>
        {
            var pcare = new PcareService(s);
            return new("Peserta Kegiatan Kelompok PCare",
                K("eduId:Edu ID", "namaClub:Club", "tglPelayanan:Tanggal", "materi:Materi", "no_rkm_medis:No. RM", "nm_pasien:Pasien", "no_peserta:No. Kartu"),
                (_, _, cari) => pcare.PesertaKegiatanAsync(cari), pakaiTanggal: false,
                aksi: [new("Hapus Peserta", r => $"Hapus {r.S("nm_pasien")} dari kegiatan {r.S("eduId")} di PCare?", pcare.HapusPesertaAsync)],
                settings: s);
        },
        ["btnPasienCorona"] = s => new("Pasien Corona",
            K("no_pengenal:No. Pengenal", "no_rkm_medis:No. RM", "nama_lengkap:Nama", "tgl_masuk:Tgl. Masuk", "nama_jk:J.K.",
              "nama_statusrawat:Status Rawat", "nama_statusisolasi:Isolasi", "nama_statuskeluar:Status Keluar"),
            (dari, sampai, cari) => SqlAsync(s, """
                SELECT * FROM pasien_corona WHERE tgl_masuk BETWEEN @p0 AND @p1
                  AND CONCAT_WS(' ',no_pengenal,no_rkm_medis,nama_lengkap) LIKE @p2 ORDER BY tgl_masuk
                """, Awal(dari), Awal(sampai), Mirip(cari)),
            keterangan: "Data lokal. Pengiriman ke layanan COVID-19 Kemenkes tidak dibuat.", settings: s),
        ["btnDiagnosaPasienCorona"] = s => new("Diagnosa Pasien Corona",
            K("no_rkm_medis:No. RM", "kode_icd:ICD", "nama_penyakit:Penyakit", "status:Status"),
            (_, _, cari) => SqlAsync(s, """
                SELECT * FROM diagnosa_corona WHERE CONCAT_WS(' ',no_rkm_medis,kode_icd,nama_penyakit) LIKE @p0 ORDER BY no_rkm_medis
                """, Mirip(cari)),
            pakaiTanggal: false, keterangan: "Data lokal. Pengiriman ke layanan COVID-19 Kemenkes tidak dibuat.", settings: s),
        ["btnRekapKeluarDutaParking"] = s => new("Rekap Keluar Duta Parking",
            K("kode:Kode", "nopol:No. Polisi", "masuk:Masuk", "keluar:Keluar", "durasi:Durasi", "pintum:Pintu Masuk", "pintuk:Pintu Keluar",
              "jenisk:Jenis", "tarif:Tarif"),
            async (dari, sampai, cari) => await SqlAsync(Parkir(s), """
                SELECT * FROM keluar WHERE masuk>=@p0 AND masuk<@p1
                  AND CONCAT_WS(' ',kode,nopol,jenisk,paket,rfid,petugas,shif,tipe) LIKE @p2 ORDER BY masuk
                """, Awal(dari), Awal(sampai.AddDays(1)), Mirip(cari)),
            settings: s),
    };
}
