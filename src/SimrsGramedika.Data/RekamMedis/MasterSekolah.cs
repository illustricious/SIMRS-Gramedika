using SimrsGramedika.Data.Master;

namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Master sekolah untuk skrining merokok usia sekolah.</summary>
public static class MasterSekolah
{
    public static readonly MasterSpec Spec = new(
        "Master Sekolah", "master_sekolah",
        [new MasterField("kd_sekolah", "Kode", MaxLen: 5, Key: true, Required: true) { SuggestKey = true },
         new("nm_sekolah", "Nama Sekolah", MaxLen: 40, Required: true)],
        "SELECT kd_sekolah, nm_sekolah FROM master_sekolah WHERE kd_sekolah LIKE @p0 OR nm_sekolah LIKE @p0 ORDER BY kd_sekolah",
        [("kd_sekolah", "Kode"), ("nm_sekolah", "Nama Sekolah")],
        AutoKeySql: "SELECT COALESCE(MAX(CAST(kd_sekolah AS UNSIGNED)), 0) FROM master_sekolah WHERE kd_sekolah REGEXP '^[0-9]+$'",
        AutoKeyLen: 3)
    {
        BeforeSave = (_, values, _) =>
        {
            if (Convert.ToString(values["kd_sekolah"])!.Length > 5 || Convert.ToString(values["nm_sekolah"])!.Length > 40)
                throw new ArgumentException("Kode maksimal 5 karakter dan nama sekolah maksimal 40 karakter.");
            return Task.CompletedTask;
        },
        BeforeDelete = async (db, keys) =>
        {
            var kode = keys["kd_sekolah"];
            await db.ScalarAsync("SELECT kd_sekolah FROM master_sekolah WHERE kd_sekolah=@p0 FOR UPDATE", kode);
            if (await db.CountAsync("SELECT COUNT(*) FROM skrining_perilaku_merokok_sekolah_remaja WHERE kd_sekolah=@p0", kode) > 0)
                throw new InvalidOperationException("Sekolah sudah digunakan pada skrining dan tidak dapat dihapus.");
        }
    };
}
