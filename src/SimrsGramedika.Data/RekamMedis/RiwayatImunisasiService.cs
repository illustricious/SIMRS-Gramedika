using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.RekamMedis;

public sealed record RiwayatImunisasi(string Kode, string Nama, IReadOnlyList<int> Dosis);

/// <summary>Riwayat imunisasi pasien, terpisah dari catatan kunjungan seperti pada Khanza.</summary>
public sealed class RiwayatImunisasiService(DatabaseSettings settings)
{
    public async Task<IReadOnlyList<(string Kode, string Nama)>> MasterAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT kode_imunisasi,nama_imunisasi FROM master_imunisasi ORDER BY kode_imunisasi"))
            .Select(r => (r.S("kode_imunisasi"), r.S("nama_imunisasi"))).ToArray();
    }

    public async Task<IReadOnlyList<RiwayatImunisasi>> MuatAsync(string noRm)
    {
        await using var db = await Db.OpenAsync(settings);
        var baris = await db.QueryAsync("SELECT m.kode_imunisasi,m.nama_imunisasi,r.no_imunisasi FROM master_imunisasi m " +
            "JOIN riwayat_imunisasi r ON r.kode_imunisasi=m.kode_imunisasi WHERE r.no_rkm_medis=@p0 ORDER BY m.kode_imunisasi,r.no_imunisasi", noRm);
        return baris.GroupBy(r => (Kode: r.S("kode_imunisasi"), Nama: r.S("nama_imunisasi")))
            .Select(g => new RiwayatImunisasi(g.Key.Kode, g.Key.Nama, g.Select(r => int.TryParse(r.S("no_imunisasi"), out var n) ? n : 0).ToArray()))
            .ToArray();
    }

    public async Task TambahAsync(string noRm, string kode, int dosis)
    {
        if (string.IsNullOrWhiteSpace(noRm) || string.IsNullOrWhiteSpace(kode) || dosis is < 1 or > 6)
            throw new InvalidOperationException("Pilih imunisasi dan dosis 1–6.");
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("INSERT INTO riwayat_imunisasi(no_rkm_medis,kode_imunisasi,no_imunisasi) VALUES(@p0,@p1,@p2)", noRm, kode, dosis);
    }

    public async Task HapusAsync(string noRm, string kode, int dosis)
    {
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("DELETE FROM riwayat_imunisasi WHERE no_rkm_medis=@p0 AND kode_imunisasi=@p1 AND no_imunisasi=@p2", noRm, kode, dosis);
    }
}
