using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

/// <summary>
/// Keterangan kepala nota billing yang di Khanza disusun oleh DlgBilingRalan/DlgBilingRanap
/// (baris identitas, dokter, cara bayar), lebar nota dari set_nota dan penanda tangan kasir.
/// </summary>
public sealed record KasirNotaKepala
{
    /// <summary>Pasangan label dan isi, berurutan seperti nota Khanza. No.Nota tidak termasuk.</summary>
    public IReadOnlyList<(string Label, string Isi)> Identitas { get; init; } = [];
    public IReadOnlyList<string> Dokter { get; init; } = [];
    public string CaraBayar { get; init; } = "";
    /// <summary>set_nota.notaralan atau nota1ranap, misalnya "100%", "50%" atau "300".</summary>
    public string LebarNota { get; init; } = "100%";
    public string NamaPetugas { get; init; } = "Admin Utama";
    public string IdPetugas { get; init; } = "ADMIN";

    public static async Task<KasirNotaKepala> MuatAsync(DatabaseSettings settings, string noRawat, bool ranap, string kodePetugas)
    {
        await using var db = await Db.OpenAsync(settings);
        var reg = await db.FirstAsync("""
            SELECT r.no_rkm_medis,p.nm_pasien,CONCAT(r.umurdaftar,r.sttsumur) AS umur,
                   CONCAT(DATE_FORMAT(r.tgl_registrasi,'%Y-%m-%d'),' ',r.jam_reg) AS registrasi,
                   COALESCE(pj.png_jawab,'') AS carabayar,COALESCE(pl.nm_poli,'') AS poli,
                   CONCAT_WS(', ',p.alamat,kl.nm_kel,kc.nm_kec,kb.nm_kab) AS alamat
            FROM reg_periksa r
            JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
            LEFT JOIN penjab pj ON pj.kd_pj=r.kd_pj
            LEFT JOIN poliklinik pl ON pl.kd_poli=r.kd_poli
            LEFT JOIN kelurahan kl ON kl.kd_kel=p.kd_kel
            LEFT JOIN kecamatan kc ON kc.kd_kec=p.kd_kec
            LEFT JOIN kabupaten kb ON kb.kd_kab=p.kd_kab
            WHERE r.no_rawat=@p0
            """, noRawat) ?? throw new InvalidOperationException("Data registrasi untuk kepala nota tidak ditemukan.");

        var identitas = new List<(string, string)>();
        var dokter = new List<string>();
        if (ranap)
        {
            var kamar = await db.FirstAsync("""
                SELECT CONCAT(k.kd_kamar,', ',b.nm_bangsal) AS kamar,
                       CONCAT(DATE_FORMAT(ki.tgl_keluar,'%e %M %Y'),' ',ki.jam_keluar) AS keluar,
                       CONCAT(DATE_FORMAT(r.tgl_registrasi,'%e %M %Y'),' ',r.jam_reg) AS masuk,
                       (SELECT CAST(SUM(x.lama) AS CHAR) FROM kamar_inap x WHERE x.no_rawat=ki.no_rawat) AS lama
                FROM kamar_inap ki
                JOIN reg_periksa r ON r.no_rawat=ki.no_rawat
                JOIN kamar k ON k.kd_kamar=ki.kd_kamar
                JOIN bangsal b ON b.kd_bangsal=k.kd_bangsal
                WHERE ki.no_rawat=@p0 ORDER BY ki.tgl_keluar DESC LIMIT 1
                """, noRawat);
            identitas.Add(("Bangsal/Kamar", kamar?.S("kamar") ?? ""));
            identitas.Add(("Tgl.Perawatan", kamar is null ? "" : $"{kamar.S("masuk")} s.d. {kamar.S("keluar")} ( {kamar.S("lama")} Hari )"));
            identitas.Add(("No.R.M.", reg.S("no_rkm_medis")));
            identitas.Add(("Nama Pasien", $"{reg.S("nm_pasien")} ({reg.S("umur")})"));
            identitas.Add(("Alamat Pasien", reg.S("alamat")));

            foreach (var tabel in new[] { "rawat_inap_dr", "rawat_jl_dr" })
                foreach (var baris in await db.QueryAsync($"""
                    SELECT DISTINCT d.nm_dokter FROM {tabel} t JOIN dokter d ON d.kd_dokter=t.kd_dokter
                    WHERE t.no_rawat=@p0 ORDER BY d.nm_dokter
                    """, noRawat))
                    if (!dokter.Contains(baris.S("nm_dokter"))) dokter.Add(baris.S("nm_dokter"));
        }
        else
        {
            var rujukan = await db.QueryAsync("""
                SELECT p.nm_poli,d.nm_dokter FROM rujukan_internal_poli r
                JOIN poliklinik p ON p.kd_poli=r.kd_poli
                JOIN dokter d ON d.kd_dokter=r.kd_dokter
                WHERE r.no_rawat=@p0
                """, noRawat);
            identitas.Add(("Unit/Instansi", string.Join(", ", rujukan.Select(r => r.S("nm_poli")).Prepend(reg.S("poli")))));
            identitas.Add(("Tanggal & Jam", reg.S("registrasi")));
            identitas.Add(("No.RM", reg.S("no_rkm_medis")));
            identitas.Add(("Nama Pasien", $"{reg.S("nm_pasien")} ({reg.S("umur")})"));
            identitas.Add(("Alamat Pasien", reg.S("alamat")));

            var utama = await db.StrAsync("""
                SELECT d.nm_dokter FROM reg_periksa r JOIN dokter d ON d.kd_dokter=r.kd_dokter WHERE r.no_rawat=@p0
                """, noRawat);
            dokter.AddRange(rujukan.Select(r => r.S("nm_dokter")).Prepend(utama).Where(n => n.Length > 0));
        }

        var lebar = await db.StrAsync(ranap
            ? "SELECT nota1ranap FROM set_nota LIMIT 1"
            : "SELECT notaralan FROM set_nota LIMIT 1");
        var petugas = await db.StrAsync("SELECT nama FROM petugas WHERE nip=@p0", kodePetugas);

        return new()
        {
            Identitas = identitas,
            Dokter = dokter,
            CaraBayar = reg.S("carabayar"),
            LebarNota = lebar.Length > 0 ? lebar : "100%",
            NamaPetugas = petugas.Length > 0 ? petugas : "Admin Utama",
            IdPetugas = petugas.Length > 0 ? await TandaTanganSurat.IdAsync(db, kodePetugas) : "ADMIN",
        };
    }
}
