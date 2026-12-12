using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

public enum KesatuanPasien { Tni, Polri }

/// <summary>Satu pilihan master golongan, pangkat, satuan atau jabatan.</summary>
public sealed record PilihanMiliter(int Id, string Nama);

/// <summary>Data kedinasan pasien anggota TNI atau POLRI (<c>pasien_tni</c>, <c>pasien_polri</c>), diisi dari <c>DlgPasien</c>.</summary>
public sealed record DataMiliter(int Golongan, int Pangkat, int Satuan, int Jabatan);

public sealed class PasienMiliterService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "pasien";

    private static string Prefiks(KesatuanPasien k) => k == KesatuanPasien.Tni ? "tni" : "polri";

    private void PastikanIzin()
    {
        if (!user.HasPermission(Izin)) throw new UnauthorizedAccessException("Akun ini tidak memiliki hak untuk menu Pasien.");
    }

    /// <summary>Isi master <paramref name="jenis"/> (golongan, pangkat, satuan atau jabatan) untuk TNI atau POLRI.</summary>
    public async Task<List<PilihanMiliter>> MasterAsync(KesatuanPasien k, string jenis)
    {
        PastikanIzin();
        if (jenis is not ("golongan" or "pangkat" or "satuan" or "jabatan")) throw new ArgumentException("Jenis master tidak dikenal.", nameof(jenis));
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync($"SELECT id,nama_{jenis} AS nama FROM {jenis}_{Prefiks(k)} ORDER BY nama_{jenis}"))
            .Select(r => new PilihanMiliter(int.Parse(r.S("id")), r.S("nama"))).ToList();
    }

    public async Task<DataMiliter?> BacaAsync(string noRm, KesatuanPasien k)
    {
        PastikanIzin();
        var p = Prefiks(k);
        await using var db = await Db.OpenAsync(settings);
        var r = await db.FirstAsync($"SELECT golongan_{p} AS g,pangkat_{p} AS p,satuan_{p} AS s,jabatan_{p} AS j FROM pasien_{p} WHERE no_rkm_medis=@p0", noRm);
        return r is null ? null : new DataMiliter(int.Parse(r.S("g")), int.Parse(r.S("p")), int.Parse(r.S("s")), int.Parse(r.S("j")));
    }

    /// <summary>Menyimpan data kedinasan; <c>null</c> menghapusnya, seperti kotak centang TNI/POLRI yang dimatikan di Java.</summary>
    public async Task SimpanAsync(string noRm, KesatuanPasien k, DataMiliter? data)
    {
        PastikanIzin();
        var p = Prefiks(k);
        await using var db = await Db.OpenAsync(settings);
        if (await db.CountAsync("SELECT COUNT(*) FROM pasien WHERE no_rkm_medis=@p0", noRm) == 0)
            throw new InvalidOperationException("Pasien tidak ditemukan.");
        if (data is not null)
            foreach (var (jenis, id) in new[] { ("golongan", data.Golongan), ("pangkat", data.Pangkat), ("satuan", data.Satuan), ("jabatan", data.Jabatan) })
                if (await db.CountAsync($"SELECT COUNT(*) FROM {jenis}_{p} WHERE id=@p0", id) == 0)
                    throw new InvalidOperationException($"Pilihan {jenis} {p.ToUpperInvariant()} tidak ditemukan.");
        await db.BeginAsync();
        await db.ExecAsync($"DELETE FROM pasien_{p} WHERE no_rkm_medis=@p0", noRm);
        if (data is not null)
            await db.ExecAsync($"INSERT INTO pasien_{p}(no_rkm_medis,golongan_{p},pangkat_{p},satuan_{p},jabatan_{p}) VALUES(@p0,@p1,@p2,@p3,@p4)",
                noRm, data.Golongan, data.Pangkat, data.Satuan, data.Jabatan);
        await db.CommitAsync();
    }
}
