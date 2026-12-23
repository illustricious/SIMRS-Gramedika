using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Pemetaan poli (BPJSMapingPoli) dan dokter DPJP (BPJSMapingDokterDPJP) rumah sakit ke kode VClaim.</summary>
public sealed class MappingBpjsService(DatabaseSettings settings, bool dokter)
{
    private string Tabel => dokter ? "maping_dokter_dpjpvclaim" : "maping_poli_bpjs";
    private string Kunci => dokter ? "kd_dokter" : "kd_poli_rs";

    public async Task<List<Row>> LokalAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        var sql = dokter
            ? "SELECT kd_dokter AS kode,nm_dokter AS nama FROM dokter WHERE status='1' AND CONCAT(kd_dokter,' ',nm_dokter) LIKE @p0 ORDER BY nm_dokter LIMIT 500"
            : "SELECT kd_poli AS kode,nm_poli AS nama FROM poliklinik WHERE status='1' AND CONCAT(kd_poli,' ',nm_poli) LIKE @p0 ORDER BY nm_poli LIMIT 500";
        return await db.QueryAsync(sql, "%" + cari.Trim() + "%");
    }

    public async Task<List<Row>> DaftarAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        var sql = dokter
            ? """
              SELECT m.kd_dokter AS kode,d.nm_dokter AS nama,m.kd_dokter_bpjs AS kode_bpjs,m.nm_dokter_bpjs AS nama_bpjs
              FROM maping_dokter_dpjpvclaim m JOIN dokter d ON d.kd_dokter=m.kd_dokter
              WHERE CONCAT_WS(' ',m.kd_dokter,d.nm_dokter,m.kd_dokter_bpjs,m.nm_dokter_bpjs) LIKE @p0 ORDER BY d.nm_dokter
              """
            : """
              SELECT m.kd_poli_rs AS kode,p.nm_poli AS nama,m.kd_poli_bpjs AS kode_bpjs,m.nm_poli_bpjs AS nama_bpjs
              FROM maping_poli_bpjs m JOIN poliklinik p ON p.kd_poli=m.kd_poli_rs
              WHERE CONCAT_WS(' ',m.kd_poli_rs,p.nm_poli,m.kd_poli_bpjs,m.nm_poli_bpjs) LIKE @p0 ORDER BY p.nm_poli
              """;
        return await db.QueryAsync(sql, "%" + cari.Trim() + "%");
    }

    /// <param name="lama">Kode rumah sakit baris yang diganti; kosong berarti data baru.</param>
    public async Task SimpanAsync(string kode, string kodeBpjs, string namaBpjs, string lama = "")
    {
        if (kode.Trim().Length == 0 || kodeBpjs.Trim().Length == 0)
            throw new InvalidOperationException(dokter ? "Pilih dokter RS dan dokter VClaim lebih dulu." : "Pilih unit RS dan poli VClaim lebih dulu.");
        var nama = namaBpjs.Trim();
        var batas = dokter ? 50 : 40;
        if (nama.Length > batas) nama = nama[..batas];
        await using var db = await Db.OpenAsync(settings);
        var bentrok = await db.StrAsync(dokter
            ? "SELECT kd_dokter FROM maping_dokter_dpjpvclaim WHERE kd_dokter=@p0 AND kd_dokter<>@p2"
            : "SELECT kd_poli_rs FROM maping_poli_bpjs WHERE (kd_poli_rs=@p0 OR kd_poli_bpjs=@p1) AND kd_poli_rs<>@p2 LIMIT 1", kode, kodeBpjs, lama);
        if (bentrok is { Length: > 0 }) throw new InvalidOperationException($"Sudah dipetakan pada kode RS {bentrok}. Ganti atau hapus data itu.");
        var (kolomKode, kolomNama) = dokter ? ("kd_dokter_bpjs", "nm_dokter_bpjs") : ("kd_poli_bpjs", "nm_poli_bpjs");
        if (lama.Length == 0)
            await db.ExecAsync($"INSERT INTO {Tabel} ({Kunci},{kolomKode},{kolomNama}) VALUES (@p0,@p1,@p2)", kode, kodeBpjs, nama);
        else if (await db.ExecAsync($"UPDATE {Tabel} SET {Kunci}=@p0,{kolomKode}=@p1,{kolomNama}=@p2 WHERE {Kunci}=@p3", kode, kodeBpjs, nama, lama) == 0)
            throw new InvalidOperationException("Data tidak ditemukan. Tampilkan ulang datanya.");
    }

    public async Task HapusAsync(string kode)
    {
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync($"DELETE FROM {Tabel} WHERE {Kunci}=@p0", kode);
    }
}
