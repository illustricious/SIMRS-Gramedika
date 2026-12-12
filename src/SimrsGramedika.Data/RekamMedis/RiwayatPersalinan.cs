using System.Globalization;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.RekamMedis;

/// <summary>Satu baris riwayat persalinan ibu (<c>riwayat_persalinan_pasien</c>); tabelnya per pasien, bukan per kunjungan.</summary>
public sealed record RiwayatPersalinanItem(string TglThn, string Tempat, string UsiaHamil, string Jenis, string Penolong,
    string Penyulit, string Jk, string BbPb, string Keadaan);

/// <summary>
/// Riwayat persalinan yang diisi dari formulir Kebidanan Ralan/Ranap, Medis Ranap Neonatus dan Bayi Baru Lahir
/// (<c>RMPenilaianAwalKeperawatanKebidanan</c>, <c>...KebidananRanap</c>, <c>RMPenilaianAwalMedisRanapNeonatus</c>,
/// <c>RMPenilaianBayiBaruLahir</c>). Hak aksesnya mengikuti formulir pemanggil.
/// </summary>
public sealed class RiwayatPersalinanService(DatabaseSettings settings, AuthenticatedUser user)
{
    /// <summary>Formulir yang memakai riwayat persalinan: <c>true</c> bila No. RM diambil dari isian ibu, bukan dari pasien kunjungan.</summary>
    public static bool? RmDariIsianIbu(FormKlinis form) => form.Tabel switch
    {
        "penilaian_awal_keperawatan_kebidanan" or "penilaian_awal_keperawatan_kebidanan_ranap" => false,
        "penilaian_medis_ranap_neonatus" or "penilaian_bayi_baru_lahir" => true,
        _ => null,
    };

    public static readonly string[] PilihanJk = ["L", "P", "-"];

    private readonly string[] _izin = [FormKeperawatanKebidanan.PenilaianAwal.Izin, FormKeperawatanKebidananRanap.PenilaianAwal.Izin,
        FormMedisRanapNeonatus.PenilaianAwal.Izin, FormBayiBaruLahir.Pengkajian.Izin];

    private void PastikanIzin()
    {
        if (!_izin.Any(user.HasPermission)) throw new UnauthorizedAccessException("Akun ini tidak memiliki hak untuk mengisi riwayat persalinan.");
    }

    private static string Wajib(string nilai, string label, int maks)
    {
        nilai = nilai.Trim();
        if (nilai.Length == 0) throw new InvalidOperationException($"{label} wajib diisi.");
        if (nilai.Length > maks) throw new InvalidOperationException($"{label} maksimal {maks} karakter.");
        return nilai;
    }

    public async Task<List<RiwayatPersalinanItem>> DaftarAsync(string noRm)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT * FROM riwayat_persalinan_pasien WHERE no_rkm_medis=@p0 ORDER BY tgl_thn", noRm))
            .Select(r => new RiwayatPersalinanItem(r.S("tgl_thn"), r.S("tempat_persalinan"), r.S("usia_hamil"), r.S("jenis_persalinan"),
                r.S("penolong"), r.S("penyulit"), r.S("jk"), r.S("bbpb"), r.S("keadaan"))).ToList();
    }

    public async Task TambahAsync(string noRm, RiwayatPersalinanItem item)
    {
        PastikanIzin();
        noRm = noRm.Trim();
        if (noRm.Length == 0) throw new InvalidOperationException("No. RM ibu wajib diisi.");
        if (!DateTime.TryParseExact(item.TglThn.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tanggal))
            throw new InvalidOperationException("Tanggal persalinan tidak sah.");
        var tempat = Wajib(item.Tempat, "Tempat persalinan", 30);
        var jenis = Wajib(item.Jenis, "Jenis persalinan", 20);
        var penolong = Wajib(item.Penolong, "Penolong persalinan", 30);
        var penyulit = Wajib(item.Penyulit, "Penyulit persalinan", 40);
        var keadaan = Wajib(item.Keadaan, "Keadaan persalinan", 40);
        var usia = Wajib(item.UsiaHamil, "Usia hamil", 20);
        var bbpb = Wajib(item.BbPb, "BB/PB", 10);
        if (!PilihanJk.Contains(item.Jk)) throw new InvalidOperationException("Jenis kelamin anak tidak sah.");
        await using var db = await Db.OpenAsync(settings);
        if (await db.CountAsync("SELECT COUNT(*) FROM pasien WHERE no_rkm_medis=@p0", noRm) == 0)
            throw new InvalidOperationException("Pasien dengan No. RM itu tidak ditemukan.");
        await db.ExecAsync("INSERT INTO riwayat_persalinan_pasien(no_rkm_medis,tgl_thn,tempat_persalinan,usia_hamil,jenis_persalinan,penolong,penyulit,jk,bbpb,keadaan) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9)",
            noRm, tanggal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), tempat, usia, jenis, penolong, penyulit, item.Jk, bbpb, keadaan);
    }

    /// <summary>Seperti Java, menghapus semua baris ibu itu pada tanggal tersebut.</summary>
    public async Task HapusAsync(string noRm, string tglThn)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        if (await db.ExecAsync("DELETE FROM riwayat_persalinan_pasien WHERE no_rkm_medis=@p0 AND tgl_thn=@p1", noRm, tglThn) == 0)
            throw new InvalidOperationException("Data riwayat persalinan tidak ditemukan.");
    }
}
