using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

/// <summary>
/// Tabel alergi_pasien Khanza terbaru: satu alergi per nomor rekam medis, dipakai bersama SOAPIE dan penilaian medis.
/// Database yang belum di-upgrade tidak punya tabelnya; di sana baca menghasilkan kosong dan simpan dilewati.
/// </summary>
public static class AlergiPasien
{
    public static async Task<string> BacaAsync(DatabaseSettings settings, string noRawat)
    {
        await using var db = await Db.OpenAsync(settings);
        try
        {
            return await db.StrAsync(
                "SELECT a.alergi FROM reg_periksa r JOIN alergi_pasien a ON a.no_rkm_medis=r.no_rkm_medis WHERE r.no_rawat=@p0", noRawat);
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.NoSuchTable) { return ""; }
    }

    /// <summary>Seperti Khanza: isian kosong tidak menghapus alergi yang sudah tercatat.</summary>
    internal static async Task SimpanAsync(Db db, string noRawat, string alergi)
    {
        if (string.IsNullOrWhiteSpace(alergi)) return;
        try
        {
            await db.ExecAsync("""
                INSERT INTO alergi_pasien (no_rkm_medis,alergi)
                SELECT no_rkm_medis,@p1 FROM reg_periksa WHERE no_rawat=@p0
                ON DUPLICATE KEY UPDATE alergi=@p1
                """, noRawat, alergi.Trim());
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.NoSuchTable) { }
    }
}
