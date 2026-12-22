namespace SimrsGramedika.Data.Master;

/// <summary>
/// Rincian template pemeriksaan dokter (MasterTemplatePemeriksaanDokter): diagnosa, prosedur, permintaan penunjang,
/// tindakan dan resep yang ikut diisikan saat template dipakai. Dibuka dari tombol di layar template.
/// </summary>
public static class TemplateDokterRincian
{
    private const string Template = """
        SELECT no_template AS kode,CONCAT(no_template,' ',LEFT(IFNULL(keluhan,''),50)) AS nama
        FROM template_pemeriksaan_dokter ORDER BY no_template DESC
        """;
    private const string Obat = "SELECT kode_brng AS kode,nama_brng AS nama FROM databarang WHERE status='1' ORDER BY nama_brng";
    private const string Lab = "SELECT kd_jenis_prw AS kode,nm_perawatan AS nama FROM jns_perawatan_lab WHERE status='1' ORDER BY nm_perawatan";

    private static MasterField No => new("no_template", "Template", FieldKind.Lookup, Key: true, LookupSql: Template);

    /// <summary>Tabel rincian berkunci no_template, ditampilkan bersama nama dari tabel rujukannya.</summary>
    private static MasterSpec Buat(string judul, string tabel, MasterField[] isian, string gabung, string nama) =>
        new(judul, tabel, [No, .. isian],
            $"""
            SELECT x.*,{nama} AS nama FROM {tabel} x {gabung}
            WHERE CONCAT_WS(' ',x.no_template,{nama}) LIKE @p0 ORDER BY x.no_template DESC LIMIT 2000
            """,
            [("no_template", "Template"), ("nama", "Nama"), .. isian.Where(f => f.Column is "urut" or "jumlah" or "jml" or "aturan_pakai" or "no_racik" or "kandungan" or "jml_dr").Select(f => (f.Column, f.Label))]);

    public static readonly MasterSpec[] Semua =
    [
        Buat("Diagnosa Template", "template_pemeriksaan_dokter_penyakit",
            [new("kd_penyakit", "Kode ICD-10", MaxLen: 15, Key: true), new("urut", "Urutan", FieldKind.Integer, Required: true)],
            "LEFT JOIN penyakit r ON r.kd_penyakit=x.kd_penyakit", "r.nm_penyakit"),
        Buat("Prosedur Template", "template_pemeriksaan_dokter_prosedur",
            [new("kode", "Kode ICD-9", MaxLen: 8, Key: true), new("urut", "Urutan", FieldKind.Integer, Required: true), new("jumlah", "Jumlah", MaxLen: 3, Required: true)],
            "LEFT JOIN icd9 r ON r.kode=x.kode", "r.deskripsi_panjang"),
        Buat("Lab Template", "template_pemeriksaan_dokter_permintaan_lab",
            [new("kd_jenis_prw", "Pemeriksaan", FieldKind.Lookup, Key: true, LookupSql: Lab)],
            "LEFT JOIN jns_perawatan_lab r ON r.kd_jenis_prw=x.kd_jenis_prw", "r.nm_perawatan"),
        Buat("Rincian Lab Template", "template_pemeriksaan_dokter_detail_permintaan_lab",
            [
                new("kd_jenis_prw", "Pemeriksaan", FieldKind.Lookup, Key: true, LookupSql: Lab),
                new("id_template", "Rincian", FieldKind.Lookup, Key: true,
                    LookupSql: "SELECT id_template AS kode,CONCAT(Pemeriksaan,' (',kd_jenis_prw,')') AS nama FROM template_laboratorium ORDER BY kd_jenis_prw,urut"),
            ],
            "LEFT JOIN template_laboratorium r ON r.id_template=x.id_template", "r.Pemeriksaan"),
        Buat("Radiologi Template", "template_pemeriksaan_dokter_permintaan_radiologi",
            [new("kd_jenis_prw", "Pemeriksaan", FieldKind.Lookup, Key: true,
                LookupSql: "SELECT kd_jenis_prw AS kode,nm_perawatan AS nama FROM jns_perawatan_radiologi WHERE status='1' ORDER BY nm_perawatan")],
            "LEFT JOIN jns_perawatan_radiologi r ON r.kd_jenis_prw=x.kd_jenis_prw", "r.nm_perawatan"),
        Buat("Tindakan Template", "template_pemeriksaan_dokter_tindakan",
            [new("kd_jenis_prw", "Tindakan", FieldKind.Lookup, Key: true,
                LookupSql: "SELECT kd_jenis_prw AS kode,nm_perawatan AS nama FROM jns_perawatan WHERE status='1' ORDER BY nm_perawatan")],
            "LEFT JOIN jns_perawatan r ON r.kd_jenis_prw=x.kd_jenis_prw", "r.nm_perawatan"),
        Buat("Obat Template", "template_pemeriksaan_dokter_resep",
            [
                new("kode_brng", "Obat", FieldKind.Lookup, Key: true, LookupSql: Obat),
                new("jml", "Jumlah", FieldKind.Number, Required: true), new("aturan_pakai", "Aturan Pakai", MaxLen: 150, Required: true),
            ],
            "LEFT JOIN databarang r ON r.kode_brng=x.kode_brng", "r.nama_brng"),
        Buat("Racikan Template", "template_pemeriksaan_dokter_resep_racikan",
            [
                new("no_racik", "No.Racik", MaxLen: 2, Key: true), new("nama_racik", "Nama Racikan", MaxLen: 100, Required: true),
                new("kd_racik", "Metode", FieldKind.Lookup, Required: true, LookupSql: "SELECT kd_racik AS kode,nm_racik AS nama FROM metode_racik ORDER BY nm_racik"),
                new("jml_dr", "Jumlah", FieldKind.Integer, Required: true), new("aturan_pakai", "Aturan Pakai", MaxLen: 150, Required: true),
                new("keterangan", "Keterangan", MaxLen: 50),
            ],
            "", "x.nama_racik"),
        Buat("Bahan Racikan Template", "template_pemeriksaan_dokter_resep_racikan_detail",
            [
                new("no_racik", "No.Racik", MaxLen: 2, Key: true), new("kode_brng", "Obat", FieldKind.Lookup, Key: true, LookupSql: Obat),
                new("p1", "P1", FieldKind.Number), new("p2", "P2", FieldKind.Number), new("kandungan", "Kandungan", MaxLen: 10),
                new("jml", "Jumlah", FieldKind.Number, Required: true),
            ],
            "LEFT JOIN databarang r ON r.kode_brng=x.kode_brng", "r.nama_brng"),
    ];
}
