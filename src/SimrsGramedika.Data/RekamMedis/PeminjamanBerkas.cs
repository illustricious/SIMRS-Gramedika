using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.RekamMedis;

/// <summary>
/// Peminjaman berkas rekam medis (<c>DlgSirkulasiBerkas</c>): pinjam, kembalikan dan hapus.
/// Kunci baris: peminjam, ruang, no. RM, tanggal pinjam dan petugas yang mencatat peminjaman.
/// </summary>
public sealed class PeminjamanBerkasService(DatabaseSettings settings)
{
    public const string Izin = "peminjaman_berkas";

    private static void Cek(AuthenticatedUser user)
    {
        if (!user.HasPermission(Izin)) throw new InvalidOperationException("Akun tidak memiliki hak untuk menu ini.");
    }

    public async Task<List<(string Kode, string Nama)>> RuangAsync(string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        var like = $"%{(cari ?? "").Trim()}%";
        return (await db.QueryAsync("SELECT id_ruang,nama_ruang FROM inventaris_ruang WHERE id_ruang LIKE @p0 OR nama_ruang LIKE @p0 ORDER BY nama_ruang LIMIT 100", like))
            .Select(r => (r.S("id_ruang"), r.S("nama_ruang"))).ToList();
    }

    public async Task<List<(string Kode, string Nama)>> PetugasAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama")).Select(r => (r.S("nip"), r.S("nama"))).ToList();
    }

    public async Task PinjamAsync(AuthenticatedUser user, string noRm, string peminjam, string idRuang, string nip, DateTime tanggal)
    {
        Cek(user);
        peminjam = peminjam.Trim();
        if (noRm.Trim().Length == 0) throw new InvalidOperationException("Berkas pasien wajib dipilih.");
        if (peminjam.Length == 0) throw new InvalidOperationException("Peminjam wajib diisi.");
        if (peminjam.Length > 60) throw new InvalidOperationException("Peminjam maksimal 60 karakter.");
        await using var db = await Db.OpenAsync(settings);
        var nama = await db.StrAsync("SELECT nm_pasien FROM pasien WHERE no_rkm_medis=@p0", noRm);
        if (nama.Length == 0) throw new InvalidOperationException("Pasien tidak ditemukan.");
        if (await db.CountAsync("SELECT COUNT(*) FROM inventaris_ruang WHERE id_ruang=@p0", idRuang) == 0)
            throw new InvalidOperationException("Ruang peminjam tidak ditemukan.");
        if (await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0", nip) == 0)
            throw new InvalidOperationException("Petugas tidak ditemukan.");
        if (await db.CountAsync("SELECT COUNT(*) FROM peminjaman_berkas WHERE status_pinjam='Masih Dipinjam' AND no_rkm_medis=@p0", noRm) > 0)
            throw new InvalidOperationException($"Berkas rekam medis {nama} masih dipinjam.");
        try
        {
            await db.ExecAsync("INSERT INTO peminjaman_berkas(peminjam,id_ruang,no_rkm_medis,tgl_pinjam,tgl_kembali,nip,status_pinjam) VALUES(@p0,@p1,@p2,@p3,'0000-00-00',@p4,'Masih Dipinjam')",
                peminjam, idRuang, noRm, tanggal.ToString("yyyy-MM-dd"), nip);
        }
        catch (MySqlConnector.MySqlException e) when (e.ErrorCode == MySqlConnector.MySqlErrorCode.DuplicateKeyEntry)
        {
            throw new InvalidOperationException("Peminjaman yang sama sudah tercatat.");
        }
    }

    /// <summary>Mencatat pengembalian; petugas diganti dengan yang menerima, seperti Java.</summary>
    public async Task KembalikanAsync(AuthenticatedUser user, Row baris, string nipPenerima, DateTime tanggal)
    {
        Cek(user);
        if (baris.S("status_pinjam") != "Masih Dipinjam") throw new InvalidOperationException($"Berkas sudah dikembalikan pada tanggal {baris.S("tgl_kembali")}.");
        await using var db = await Db.OpenAsync(settings);
        if (await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0", nipPenerima) == 0)
            throw new InvalidOperationException("Petugas tidak ditemukan.");
        if (string.CompareOrdinal(tanggal.ToString("yyyy-MM-dd"), baris.S("tgl_pinjam")) < 0)
            throw new InvalidOperationException("Tanggal kembali tidak boleh sebelum tanggal pinjam.");
        var n = await db.ExecAsync("UPDATE peminjaman_berkas SET tgl_kembali=@p0,nip=@p1,status_pinjam='Sudah Kembali' WHERE nip=@p2 AND peminjam=@p3 AND no_rkm_medis=@p4 AND tgl_pinjam=@p5 AND id_ruang=@p6 AND status_pinjam='Masih Dipinjam'",
            tanggal.ToString("yyyy-MM-dd"), nipPenerima, baris.S("nip"), baris.S("peminjam"), baris.S("no_rkm_medis"), baris.S("tgl_pinjam"), baris.S("id_ruang"));
        if (n == 0) throw new InvalidOperationException("Data peminjaman tidak ditemukan.");
    }

    /// <summary>Hanya berkas yang sudah kembali yang boleh dihapus.</summary>
    public async Task HapusAsync(AuthenticatedUser user, Row baris)
    {
        Cek(user);
        if (baris.S("status_pinjam") == "Masih Dipinjam")
            throw new InvalidOperationException($"Berkas dengan No. RM {baris.S("no_rkm_medis")} belum kembali. Data belum bisa dihapus.");
        await using var db = await Db.OpenAsync(settings);
        var n = await db.ExecAsync("DELETE FROM peminjaman_berkas WHERE nip=@p0 AND peminjam=@p1 AND no_rkm_medis=@p2 AND tgl_pinjam=@p3 AND id_ruang=@p4 AND status_pinjam='Sudah Kembali'",
            baris.S("nip"), baris.S("peminjam"), baris.S("no_rkm_medis"), baris.S("tgl_pinjam"), baris.S("id_ruang"));
        if (n == 0) throw new InvalidOperationException("Data peminjaman tidak ditemukan.");
    }
}
