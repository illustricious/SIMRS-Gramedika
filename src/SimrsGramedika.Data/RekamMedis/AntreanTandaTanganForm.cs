using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.RekamMedis;

/// <summary>
/// Antrean tanda tangan formulir rekam medis (edukasi, restrain, perencanaan pemulangan, transfer antar ruang), seperti Java:
/// antrean <c>antri*</c> dikosongkan, catatan terpilih diantrekan, lalu bukti tanda tangan lamanya dihapus. Tanda tangan diambil
/// di aplikasi web Khanza.
/// </summary>
public sealed class AntreanTandaTanganForm(DatabaseSettings settings, AuthenticatedUser user)
{
    private sealed record Antrean(string Kosongkan, string Isi, string HapusBukti);

    private static readonly Dictionary<string, Antrean> Daftar = new()
    {
        ["pelaksanaan_informasi_edukasi"] = new(
            "DELETE FROM antripelaksanaanedukasi",
            "INSERT INTO antripelaksanaanedukasi(no_rawat,tanggal) SELECT no_rawat,tanggal FROM pelaksanaan_informasi_edukasi WHERE no_rawat=@p0 AND tanggal=@p1",
            "DELETE FROM bukti_pelaksanaan_informasi_edukasi WHERE no_rawat=@p0 AND tanggal=@p1"),
        ["pengkajian_restrain"] = new(
            "DELETE FROM antripengkajianrestrain",
            "INSERT INTO antripengkajianrestrain(no_rawat) SELECT no_rawat FROM pengkajian_restrain WHERE no_rawat=@p0",
            "DELETE FROM pengkajian_restrain_yang_menyetujui WHERE no_rawat=@p0"),
        ["perencanaan_pemulangan"] = new(
            "DELETE FROM antripemulangan",
            "INSERT INTO antripemulangan(no_rawat) SELECT no_rawat FROM perencanaan_pemulangan WHERE no_rawat=@p0",
            "DELETE FROM bukti_perencanaan_pemulangan_saksikeluarga WHERE no_rawat=@p0"),
        ["transfer_pasien_antar_ruang"] = new(
            "DELETE FROM antripersetujuantransferantarruang",
            "INSERT INTO antripersetujuantransferantarruang(no_rawat,tanggal_masuk) SELECT no_rawat,tanggal_masuk FROM transfer_pasien_antar_ruang WHERE no_rawat=@p0 AND tanggal_masuk=@p1",
            "DELETE FROM bukti_persetujuan_transfer_pasien_antar_ruang WHERE no_rawat=@p0 AND tanggal_masuk=@p1"),
    };

    public static bool Mendukung(FormKlinis form) => Daftar.ContainsKey(form.Tabel);

    public async Task KirimAsync(FormKlinis form, string noRawat, DateTime waktu)
    {
        if (!user.HasPermission(form.Izin)) throw new UnauthorizedAccessException($"Akun ini tidak memiliki izin {form.Judul}.");
        var antrean = Daftar[form.Tabel];
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync(antrean.Kosongkan);
        if (await db.ExecAsync(antrean.Isi, noRawat, waktu) == 0)
            throw new InvalidOperationException("Catatan sudah tidak ada. Muat ulang daftar.");
        await db.ExecAsync(antrean.HapusBukti, noRawat, waktu);
    }
}
