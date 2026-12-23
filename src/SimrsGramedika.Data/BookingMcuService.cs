using Microsoft.EntityFrameworkCore;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Core.Entities;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

/// <summary>
/// Booking MCU perusahaan: registrasi ke poliklinik, status hasil, batal registrasi, dan konfirmasi pasien baru
/// (DlgBookingMCUPerusahaan, DlgCariBookingMCUPerusahaan, DlgPasienBaruMCUPerusahaan).
/// </summary>
public sealed class BookingMcuService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "booking_mcu_perusahaan";

    public async Task<string> RegistrasiAsync(string noMcu, string kdDokter, string kdPoli, string kdPj)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        var booking = await db.FirstAsync("""
            SELECT b.no_rkm_medis,b.status,IFNULL(pp.nama_perusahaan,b.kode_perusahaan) perusahaan FROM booking_mcu_perusahaan b
            LEFT JOIN perusahaan_pasien pp ON pp.kode_perusahaan=b.kode_perusahaan WHERE b.no_mcu=@p0
            """, noMcu) ?? throw new InvalidOperationException("Booking MCU tidak ditemukan.");
        if (booking.S("status") != "Terdaftar") throw new InvalidOperationException("Booking ini sudah diregistrasi.");

        var registrasi = new RegistrasiService(settings);
        var akses = new RegistrasiAkses(user.IsAdminUtama, true);
        var noRawat = await registrasi.DaftarAsync(new RegistrasiBaru(booking.S("no_rkm_medis"), kdDokter, kdPoli, kdPj,
            booking.S("perusahaan"), "", "Tempat Kerja", DateTime.Now), akses);
        try
        {
            await db.BeginAsync();
            if (await db.ExecAsync("UPDATE booking_mcu_perusahaan SET status='Menunggu Hasil' WHERE no_mcu=@p0 AND status='Terdaftar'", noMcu) != 1)
                throw new InvalidOperationException("Booking ini sudah diregistrasi dari komputer lain.");
            await db.ExecAsync("UPDATE reg_periksa SET biaya_reg=0 WHERE no_rawat=@p0", noRawat); // MCU perusahaan: tanpa biaya registrasi, seperti Khanza.
            await db.ExecAsync("INSERT INTO booking_mcu_perusahaan_berhasil_registrasi(no_mcu,no_rawat) VALUES(@p0,@p1)", noMcu, noRawat);
            await db.CommitAsync();
            return noRawat;
        }
        catch
        {
            await db.DisposeTxAsync();
            await registrasi.HapusAsync(noRawat, akses);
            throw;
        }
    }

    /// <summary>'Selesai' atau 'Menunggu Hasil', hanya untuk booking yang sudah diregistrasi.</summary>
    public async Task SetStatusAsync(string noMcu, string status)
    {
        PastikanIzin();
        if (status is not ("Selesai" or "Menunggu Hasil")) throw new ArgumentException("Status tidak dikenal.");
        await using var db = await Db.OpenAsync(settings);
        var kini = await db.StrAsync("SELECT status FROM booking_mcu_perusahaan WHERE no_mcu=@p0", noMcu);
        if (kini is not ("Selesai" or "Menunggu Hasil")) throw new InvalidOperationException("Booking belum diregistrasi.");
        await db.ExecAsync("UPDATE booking_mcu_perusahaan SET status=@p0 WHERE no_mcu=@p1", status, noMcu);
    }

    /// <summary>Hapus registrasi hasil booking (ditolak bila sudah ada billing), lalu booking kembali Terdaftar.</summary>
    public async Task BatalRegistrasiAsync(string noMcu)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        var rawat = (await db.QueryAsync("SELECT no_rawat FROM booking_mcu_perusahaan_berhasil_registrasi WHERE no_mcu=@p0", noMcu))
            .Select(r => r.S("no_rawat")).ToList();
        if (rawat.Count == 0) throw new InvalidOperationException("Booking belum diregistrasi.");
        // Tautan dihapus dulu karena merujuk reg_periksa tanpa CASCADE; dipasang lagi bila registrasi ditolak (sudah ditagih).
        var registrasi = new RegistrasiService(settings);
        foreach (var no in rawat)
        {
            await db.ExecAsync("DELETE FROM booking_mcu_perusahaan_berhasil_registrasi WHERE no_mcu=@p0 AND no_rawat=@p1", noMcu, no);
            try { await registrasi.HapusAsync(no, new RegistrasiAkses(user.IsAdminUtama, true)); }
            catch
            {
                await db.ExecAsync("INSERT INTO booking_mcu_perusahaan_berhasil_registrasi(no_mcu,no_rawat) VALUES(@p0,@p1)", noMcu, no);
                throw;
            }
        }
        await db.ExecAsync("UPDATE booking_mcu_perusahaan SET status='Terdaftar' WHERE no_mcu=@p0", noMcu);
    }

    public async Task HapusAsync(string noMcu)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        if (await db.ExecAsync("DELETE FROM booking_mcu_perusahaan WHERE no_mcu=@p0 AND status='Terdaftar'", noMcu) != 1)
            throw new InvalidOperationException("Hanya booking yang belum diregistrasi yang bisa dihapus.");
    }

    public async Task<List<Row>> PengajuanAsync()
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT no_pengajuan,nm_pasien,no_ktp,jk,tgl_lahir,alamat,no_tlp,tgl_mcu,perusahaan_pasien,status
            FROM booking_mcu_perusahaan_pasien_baru WHERE status<>'Sudah Dikonfirmasi' ORDER BY tgl_mcu,nm_pasien LIMIT 1000
            """);
    }

    public async Task<List<(string Kode, string Nama)>> PilihanAsync(string tabel)
    {
        PastikanIzin();
        var sql = tabel switch
        {
            "dokter" => "SELECT kd_dokter kode,nm_dokter nama FROM dokter WHERE status='1' ORDER BY nm_dokter",
            "poliklinik" => "SELECT kd_poli kode,nm_poli nama FROM poliklinik WHERE status='1' ORDER BY nm_poli",
            "penjab" => "SELECT kd_pj kode,png_jawab nama FROM penjab WHERE status='1' ORDER BY png_jawab",
            _ => throw new ArgumentOutOfRangeException(nameof(tabel)),
        };
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync(sql)).Select(r => (r.S("kode"), r.S("nama"))).ToList();
    }

    /// <summary>
    /// Membuat pasien dari pengajuan perusahaan lalu booking MCU-nya. Berbeda dari Khanza: nomor booking memuat tanggal
    /// (MCUyyyyMMdd0001) karena nomor Khanza berulang antar tanggal dan bentrok dengan kunci utama.
    /// </summary>
    public async Task<(string NoRekamMedis, string NoMcu)> KonfirmasiAsync(string noPengajuan, string kdPj)
    {
        PastikanIzin();
        if (kdPj.Length == 0) throw new ArgumentException("Pilih cara bayar.");
        await using var db = await Db.OpenAsync(settings);
        var x = await db.FirstAsync("SELECT * FROM booking_mcu_perusahaan_pasien_baru WHERE no_pengajuan=@p0 AND status<>'Sudah Dikonfirmasi'", noPengajuan)
            ?? throw new InvalidOperationException("Pengajuan tidak ditemukan atau sudah dikonfirmasi.");
        var mcu = x.Dt("tgl_mcu") ?? throw new InvalidOperationException("Tanggal MCU belum diisi.");

        var data = new PasienBaruData
        {
            Nama = x.S("nm_pasien"), NoKtp = x.S("no_ktp"), JenisKelamin = x.S("jk") == "L" ? JenisKelamin.LakiLaki : JenisKelamin.Perempuan,
            TempatLahir = x.S("tmp_lahir"), TanggalLahir = x.Dt("tgl_lahir") is { } lahir ? DateOnly.FromDateTime(lahir) : null,
            NamaIbu = x.S("nm_ibu"), Alamat = x.S("alamat"),
            Wilayah = new(x.S("kelurahan"), x.S("kecamatan"), x.S("kabupaten"), x.S("propinsi")),
            GolonganDarah = x.S("gol_darah") switch
            {
                "A" => GolonganDarah.A, "B" => GolonganDarah.B, "O" => GolonganDarah.O, "AB" => GolonganDarah.AB, _ => GolonganDarah.TidakDiketahui,
            },
            Pekerjaan = x.S("pekerjaan"),
            StatusPernikahan = x.S("stts_nikah") switch
            {
                "MENIKAH" => StatusPernikahan.Menikah, "JANDA" => StatusPernikahan.Janda, "DUDHA" => StatusPernikahan.Duda,
                _ => StatusPernikahan.BelumMenikah,
            },
            Agama = x.S("agama"), Pendidikan = x.S("pnd"), NoTelepon = x.S("no_tlp"), Email = x.S("email"), KodePenjab = kdPj,
            Keluarga = x.S("keluarga") switch
            {
                "AYAH" => HubunganPenanggungJawab.Ayah, "IBU" => HubunganPenanggungJawab.Ibu, "ISTRI" => HubunganPenanggungJawab.Istri,
                "SUAMI" => HubunganPenanggungJawab.Suami, "SAUDARA" => HubunganPenanggungJawab.Saudara, "ANAK" => HubunganPenanggungJawab.Anak,
                "DIRI SENDIRI" => HubunganPenanggungJawab.DiriSendiri, _ => HubunganPenanggungJawab.LainLain,
            },
            NamaKeluarga = x.S("namakeluarga"), PekerjaanPj = x.S("pekerjaanpj"), AlamatPj = x.S("alamatpj"),
            WilayahPj = new(x.S("kelurahanpj"), x.S("kecamatanpj"), x.S("kabupatenpj"), x.S("propinsipj")),
            SukuBangsa = await IdAsync(db, "suku_bangsa", "nama_suku_bangsa", x.S("suku_bangsa")),
            Bahasa = await IdAsync(db, "bahasa_pasien", "nama_bahasa", x.S("bahasa_pasien")),
            CacatFisik = await IdAsync(db, "cacat_fisik", "nama_cacat", x.S("cacat_fisik")),
            Perusahaan = x.S("perusahaan_pasien"),
        };
        // Pasien, booking, dan status pengajuan disimpan sekaligus agar konfirmasi ulang tidak membuat pasien ganda.
        var noMcu = "";
        var rm = await new PasienBaruService(settings, user).SimpanAsync(data, null, async (context, noRm, ct) =>
        {
            if (await context.Database.ExecuteSqlAsync(
                    $"UPDATE booking_mcu_perusahaan_pasien_baru SET status='Sudah Dikonfirmasi' WHERE no_pengajuan={noPengajuan} AND status<>'Sudah Dikonfirmasi'", ct) != 1)
                throw new InvalidOperationException("Pengajuan sudah dikonfirmasi dari komputer lain.");
            var urut = await context.Database.SqlQuery<long>(
                $"SELECT CAST(IFNULL(MAX(CONVERT(RIGHT(no_mcu,4),SIGNED)),0) AS SIGNED) AS `Value` FROM booking_mcu_perusahaan WHERE tanggal_mcu={mcu.Date}")
                .ToListAsync(ct);
            noMcu = $"MCU{mcu:yyyyMMdd}{urut[0] + 1:0000}";
            await context.Database.ExecuteSqlAsync($"""
                INSERT INTO booking_mcu_perusahaan(tanggal_booking,jam_booking,no_rkm_medis,tanggal_mcu,no_mcu,status,kode_perusahaan)
                VALUES(CURRENT_DATE(),CURRENT_TIME(),{noRm},{mcu.Date},{noMcu},'Terdaftar',{x.S("perusahaan_pasien")})
                """, ct);
        });
        return (rm, noMcu);
    }

    public async Task HapusPengajuanAsync(string noPengajuan)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        if (await db.ExecAsync("DELETE FROM booking_mcu_perusahaan_pasien_baru WHERE no_pengajuan=@p0 AND status<>'Sudah Dikonfirmasi'", noPengajuan) != 1)
            throw new InvalidOperationException("Pengajuan tidak ditemukan atau sudah dikonfirmasi.");
    }

    /// <summary>Id referensi berdasarkan nama; ditambahkan bila belum ada, seperti Khanza.</summary>
    private static async Task<string> IdAsync(Db db, string tabel, string kolom, string nama)
    {
        if (nama.Trim().Length == 0) nama = "-";
        var id = await db.StrAsync($"SELECT id FROM {tabel} WHERE {kolom}=@p0 LIMIT 1", nama.Trim());
        if (!string.IsNullOrEmpty(id)) return id;
        await db.ExecAsync($"INSERT INTO {tabel}({kolom}) VALUES(@p0)", nama.Trim());
        return await db.StrAsync($"SELECT id FROM {tabel} WHERE {kolom}=@p0 LIMIT 1", nama.Trim());
    }

    private void PastikanIzin()
    {
        if (!user.HasPermission(Izin)) throw new InvalidOperationException("Akun tidak memiliki hak booking MCU perusahaan.");
    }
}
