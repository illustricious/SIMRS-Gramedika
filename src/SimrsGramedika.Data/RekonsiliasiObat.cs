using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

public sealed record ObatRekonsiliasi(string Nama, string Dosis, string Frekuensi, string CaraPemberian,
    string PemberianTerakhir, string TindakLanjut, string PerubahanAturan);

public sealed record RekonsiliasiBaru(string NoRawat, DateTime Waktu, string Saat, string AlergiObat, string Manifestasi,
    string Dampak, string Nip, IReadOnlyList<ObatRekonsiliasi> Obat);

/// <summary>Rekonsiliasi obat: wawancara petugas beserta daftar obatnya, lalu konfirmasi apoteker (RMRekonsiliasiObat, RMCariRekonsiliasiObat).</summary>
public sealed class RekonsiliasiObatService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "rekonsiliasi_obat";
    public const string IzinKonfirmasi = "konfirmasi_rekonsiliasi_obat";

    public static readonly string[] Saat = ["Admisi", "Transfer Antar Ruang", "Pindah Faskes Lain", "Pulang"];
    public static readonly string[] Dampak = ["-", "Ringan", "Sedang", "Berat"];
    public static readonly string[] TindakLanjut = ["Stop", "Lanjut"];

    public async Task<List<Row>> DaftarAsync(DateTime dari, DateTime sampai, string cari = "", string? noRawat = null)
    {
        Wajib(user.HasPermission(Izin) || user.HasPermission(IzinKonfirmasi), "Anda tidak punya hak akses Rekonsiliasi Obat.");
        var where = noRawat is null ? "s.tanggal_wawancara>=@p0 AND s.tanggal_wawancara<@p1" : "s.no_rawat=@p3";
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT s.*,p.nm_pasien,r.no_rkm_medis,a.nama AS nama_petugas,k.diterima_farmasi,k.dikonfirmasi_apoteker,
                   k.diserahkan_pasien,ap.nama AS nama_apoteker,
                   (SELECT COUNT(*) FROM rekonsiliasi_obat_detail_obat d WHERE d.no_rekonsiliasi=s.no_rekonsiliasi) AS jumlah_obat
            FROM rekonsiliasi_obat s
            JOIN reg_periksa r ON r.no_rawat=s.no_rawat JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
            LEFT JOIN petugas a ON a.nip=s.nip
            LEFT JOIN rekonsiliasi_obat_konfirmasi k ON k.no_rekonsiliasi=s.no_rekonsiliasi
            LEFT JOIN petugas ap ON ap.nip=k.nip
            WHERE {where} AND (@p2='' OR CONCAT_WS(' ',s.no_rekonsiliasi,s.no_rawat,r.no_rkm_medis,p.nm_pasien) LIKE CONCAT('%',@p2,'%'))
            ORDER BY s.tanggal_wawancara DESC LIMIT 500
            """, dari.Date, sampai.Date.AddDays(1), cari.Trim(), noRawat);
    }

    public async Task<List<Row>> ObatAsync(string nomor)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("SELECT * FROM rekonsiliasi_obat_detail_obat WHERE no_rekonsiliasi=@p0", nomor);
    }

    public async Task<string> SimpanAsync(RekonsiliasiBaru b)
    {
        Wajib(user.HasPermission(Izin), "Anda tidak punya hak akses Rekonsiliasi Obat.");
        Wajib(b.NoRawat.Length > 0, "Pasien belum dipilih.");
        var nip = user.IsAdminUtama ? b.Nip : user.UserId;
        Wajib(nip.Length > 0, "Petugas belum dipilih.");
        Wajib(Saat.Contains(b.Saat), "Pilih saat rekonsiliasi dari daftar.");
        Wajib(Dampak.Contains(b.Dampak), "Pilih dampak alergi dari daftar.");
        Wajib(b.AlergiObat.Trim().Length <= 70 && b.Manifestasi.Trim().Length <= 70, "Alergi dan manifestasi maksimal 70 karakter.");
        Wajib(b.Obat.Count > 0, "Data obat rekonsiliasi masih kosong.");
        foreach (var o in b.Obat)
        {
            Wajib(o.Nama.Trim().Length is > 0 and <= 100, "Nama obat wajib diisi, maksimal 100 karakter.");
            Wajib(o.Dosis.Trim().Length is > 0 and <= 20, "Dosis obat wajib diisi, maksimal 20 karakter.");
            Wajib(o.Frekuensi.Trim().Length is > 0 and <= 10, "Frekuensi wajib diisi, maksimal 10 karakter.");
            Wajib(o.CaraPemberian.Trim().Length is > 0 and <= 150, "Aturan pakai wajib diisi, maksimal 150 karakter.");
            Wajib(o.PemberianTerakhir.Trim().Length is > 0 and <= 20, "Waktu pemberian terakhir wajib diisi, maksimal 20 karakter.");
            Wajib(TindakLanjut.Contains(o.TindakLanjut), "Pilih tindak lanjut dari daftar.");
            Wajib(o.PerubahanAturan.Trim().Length <= 150, "Perubahan aturan pakai maksimal 150 karakter.");
        }

        await using var db = await Db.OpenAsync(settings);
        var nomor = "";
        await db.WithNamedLockAsync($"simrs.{db.Conn.Database}.rekonsiliasi_obat", "Nomor rekonsiliasi sedang dipakai, coba lagi.", async () =>
        {
            Wajib(await db.CountAsync("SELECT COUNT(*) FROM reg_periksa WHERE no_rawat=@p0", b.NoRawat) == 1, "Kunjungan tidak ditemukan.");
            Wajib(await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0", nip) == 1, "Petugas tidak terdaftar.");
            await db.BeginAsync();
            nomor = await db.AutoNomorAsync(
                "SELECT IFNULL(MAX(CONVERT(RIGHT(no_rekonsiliasi,4),SIGNED)),0) FROM rekonsiliasi_obat WHERE DATE(tanggal_wawancara)=@p0",
                "RO" + b.Waktu.ToString("yyyyMMdd"), 4, b.Waktu.Date);
            await db.ExecAsync("""
                INSERT INTO rekonsiliasi_obat (no_rekonsiliasi,no_rawat,tanggal_wawancara,rekonsiliasi_obat_saat,alergi_obat,manifestasi_alergi,dampak_alergi,nip)
                VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)
                """, nomor, b.NoRawat, b.Waktu, b.Saat, b.AlergiObat.Trim(), b.Manifestasi.Trim(), b.Dampak, nip);
            foreach (var o in b.Obat)
                await db.ExecAsync("""
                    INSERT INTO rekonsiliasi_obat_detail_obat (no_rekonsiliasi,nama_obat,dosis_obat,frekuensi,cara_pemberian,
                    waktu_pemberian_terakhir,tindak_lanjut,perubahan_aturan_pakai) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)
                    """, nomor, o.Nama.Trim(), o.Dosis.Trim(), o.Frekuensi.Trim(), o.CaraPemberian.Trim(), o.PemberianTerakhir.Trim(),
                    o.TindakLanjut, o.PerubahanAturan.Trim());
            await db.CommitAsync();
        });
        return nomor;
    }

    /// <summary>Seperti Khanza: yang sudah dikonfirmasi apoteker hanya bisa dihapus oleh pemegang hak konfirmasi.</summary>
    public async Task HapusAsync(string nomor)
    {
        Wajib(user.HasPermission(Izin), "Anda tidak punya hak akses Rekonsiliasi Obat.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        Wajib(await db.CountAsync("SELECT COUNT(*) FROM rekonsiliasi_obat WHERE no_rekonsiliasi=@p0 FOR UPDATE", nomor) == 1,
            "Rekonsiliasi sudah tidak ada.");
        if (await db.CountAsync("SELECT COUNT(*) FROM rekonsiliasi_obat_konfirmasi WHERE no_rekonsiliasi=@p0", nomor) > 0)
            Wajib(user.HasPermission(IzinKonfirmasi), "Rekonsiliasi sudah dikonfirmasi oleh apoteker.");
        await db.ExecAsync("DELETE FROM rekonsiliasi_obat_detail_obat WHERE no_rekonsiliasi=@p0", nomor);
        await db.ExecAsync("DELETE FROM rekonsiliasi_obat_konfirmasi WHERE no_rekonsiliasi=@p0", nomor);
        await db.ExecAsync("DELETE FROM rekonsiliasi_obat WHERE no_rekonsiliasi=@p0", nomor);
        await db.CommitAsync();
    }

    public async Task KonfirmasiAsync(string nomor, DateTime diterima, DateTime dikonfirmasi, DateTime diserahkan, string nip)
    {
        Wajib(user.HasPermission(IzinKonfirmasi), "Anda tidak punya hak akses konfirmasi rekonsiliasi obat.");
        Wajib(nomor.Length > 0, "Nomor rekonsiliasi belum dipilih.");
        if (!user.IsAdminUtama) nip = user.UserId;
        Wajib(nip.Length > 0, "Petugas belum dipilih.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        Wajib(await db.CountAsync("SELECT COUNT(*) FROM rekonsiliasi_obat WHERE no_rekonsiliasi=@p0 FOR UPDATE", nomor) == 1,
            "Rekonsiliasi sudah tidak ada.");
        Wajib(await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0", nip) == 1, "Petugas tidak terdaftar.");
        await db.ExecAsync("DELETE FROM rekonsiliasi_obat_konfirmasi WHERE no_rekonsiliasi=@p0", nomor);
        await db.ExecAsync("""
            INSERT INTO rekonsiliasi_obat_konfirmasi (no_rekonsiliasi,diterima_farmasi,dikonfirmasi_apoteker,nip,diserahkan_pasien)
            VALUES (@p0,@p1,@p2,@p3,@p4)
            """, nomor, diterima, dikonfirmasi, nip, diserahkan);
        await db.CommitAsync();
    }

    private static void Wajib(bool syarat, string pesan)
    {
        if (!syarat) throw new InvalidOperationException(pesan);
    }
}
