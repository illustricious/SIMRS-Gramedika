using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

public sealed record AntreanPoliPilihan(string Kode, string Nama)
{
    public override string ToString() => $"{Kode} · {Nama}";
}
public sealed record AntreanPoliPasien(string NoRawat, string Nomor, string NoRm, string Nama, string Dokter, string Jam);

/// <summary>Antrean tiga unit pada KhanzaAntrianPoli; status kunjungan disimpan di reg_periksa.</summary>
public sealed class AntreanUnitRepository(DatabaseSettings settings)
{
    public async Task<IReadOnlyList<AntreanPoliPilihan>> PilihanAsync(bool dokter)
    {
        await using var db = await Db.OpenAsync(settings);
        var sql = dokter ? "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter ORDER BY nm_dokter" :
            "SELECT kd_poli AS kode,nm_poli AS nama FROM poliklinik ORDER BY nm_poli";
        return (await db.QueryAsync(sql)).Select(r => new AntreanPoliPilihan(r.S("kode"), r.S("nama"))).ToList();
    }

    private const string Query = """
        SELECT r.no_rawat,r.no_reg,r.no_rkm_medis,p.nm_pasien,d.nm_dokter,CAST(r.jam_reg AS CHAR) AS jam
        FROM reg_periksa r JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
        JOIN dokter d ON d.kd_dokter=r.kd_dokter
        WHERE r.tgl_registrasi=CURRENT_DATE AND r.kd_poli=@p0 AND r.kd_dokter=@p1 AND r.stts='Belum'
        ORDER BY r.jam_reg,r.no_rawat LIMIT 10
        """;
    private static AntreanPoliPasien Baca(Row r) => new(r.S("no_rawat"), r.S("no_reg"), r.S("no_rkm_medis"), r.S("nm_pasien"), r.S("nm_dokter"), r.S("jam"));

    public async Task<IReadOnlyList<AntreanPoliPasien>> DaftarAsync(string poli, string dokter)
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync(Query, poli, dokter)).Select(Baca).ToList();
    }

    public async Task<AntreanPoliPasien> PanggilAsync(string poli, string dokter)
    {
        if (string.IsNullOrWhiteSpace(poli) || string.IsNullOrWhiteSpace(dokter)) throw new ArgumentException("Pilih unit dan dokter.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var r = await db.FirstAsync(Query + " FOR UPDATE", poli, dokter)
            ?? throw new InvalidOperationException("Tidak ada pasien yang menunggu.");
        var pasien = Baca(r);
        if (await db.ExecAsync("UPDATE reg_periksa SET stts='Sudah' WHERE no_rawat=@p0 AND stts='Belum'", pasien.NoRawat) != 1)
            throw new InvalidOperationException("Antrean telah berubah. Muat ulang.");
        await db.CommitAsync();
        return pasien;
    }

    public async Task KembalikanAsync(AntreanPoliPasien pasien, string poli, string dokter)
    {
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var row = await db.FirstAsync("SELECT stts FROM reg_periksa WHERE no_rawat=@p0 AND kd_poli=@p1 AND kd_dokter=@p2 AND tgl_registrasi=CURRENT_DATE FOR UPDATE", pasien.NoRawat, poli, dokter);
        if (row?.S("stts") != "Sudah") throw new InvalidOperationException("Kunjungan sudah berubah atau bukan antrean hari ini.");
        if (await db.CountAsync("SELECT COUNT(*) FROM billing WHERE no_rawat=@p0", pasien.NoRawat) > 0)
            throw new InvalidOperationException("Kunjungan sudah ditagih dan tidak dapat dikembalikan ke antrean.");
        await db.ExecAsync("UPDATE reg_periksa SET stts='Belum' WHERE no_rawat=@p0", pasien.NoRawat);
        await db.CommitAsync();
    }
}
