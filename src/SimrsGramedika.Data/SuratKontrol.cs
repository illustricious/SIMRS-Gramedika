using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

/// <summary>
/// Isian surat kontrol. <see cref="TanggalKontrol"/> adalah tanggal pasien datang (kolom tanggal_datang dan tanggal_periksa
/// booking); <see cref="TanggalSurat"/> adalah tanggal surat dibuat (tanggal_rujukan), sama dengan DlgSuratKontrol Khanza.
/// </summary>
public sealed record SuratKontrolIsi(string NoRekamMedis, string KodeDokter, string KodePoli, DateTime TanggalSurat, DateTime TanggalKontrol,
    string Diagnosa, string Terapi, string Alasan1, string Alasan2, string Rtl1, string Rtl2, string Status);

public sealed record NomorSuratKontrol(string NoSurat, string NoReg);

public enum DaftarSuratKontrol { Menunggu, SemuaStatus, SudahDiproses }

/// <summary>Surat kontrol pasien (skdp_bpjs) beserta booking registrasinya.</summary>
public sealed class SuratKontrolService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "skdp_bpjs";
    public static readonly string[] StatusSurat = ["Menunggu", "Sudah Periksa", "Batal Periksa"];

    /// <summary>Hanya "yes" yang membuat surat juga memesan registrasi, seperti JADIKANBOOKINGSURATKONTROL.</summary>
    private bool JadikanBooking =>
        settings.KhanzaProperties.GetValueOrDefault("JADIKANBOOKINGSURATKONTROL", "").Trim().Equals("yes", StringComparison.OrdinalIgnoreCase);

    public async Task<List<Row>> DaftarAsync(DaftarSuratKontrol mode, DateTime dari, DateTime sampai, string cari = "", string? noRm = null)
    {
        Wajib(user.HasPermission(Izin), "Anda tidak punya hak akses Surat Kontrol.");
        var status = mode switch
        {
            DaftarSuratKontrol.Menunggu => "k.status='Menunggu'",
            DaftarSuratKontrol.SemuaStatus => "k.tanggal_rujukan>=@p0 AND k.tanggal_rujukan<@p1",
            _ => "k.status<>'Menunggu' AND k.tanggal_rujukan>=@p0 AND k.tanggal_rujukan<@p1",
        };
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT k.*,p.nm_pasien,d.nm_dokter,b.kd_poli,po.nm_poli,b.no_reg
            FROM skdp_bpjs k
            JOIN pasien p ON p.no_rkm_medis=k.no_rkm_medis
            LEFT JOIN dokter d ON d.kd_dokter=k.kd_dokter
            LEFT JOIN booking_registrasi b ON b.no_rkm_medis=k.no_rkm_medis AND b.tanggal_periksa=DATE(k.tanggal_datang)
            LEFT JOIN poliklinik po ON po.kd_poli=b.kd_poli
            WHERE {status} AND (@p3 IS NULL OR k.no_rkm_medis=@p3)
              AND (@p2='' OR CONCAT_WS(' ',k.no_rkm_medis,p.nm_pasien,k.diagnosa,k.terapi,k.no_antrian,d.nm_dokter) LIKE CONCAT('%',@p2,'%'))
            ORDER BY k.tanggal_rujukan,k.no_antrian LIMIT 500
            """, dari.Date, sampai.Date.AddDays(1), cari.Trim(), noRm);
    }

    /// <summary>Usulan nomor: antrean booking mengikuti URUTNOREG, nomor surat 6 angka per tahun kontrol.</summary>
    public async Task<NomorSuratKontrol> NomorBerikutnyaAsync(string kodeDokter, string kodePoli, DateTime tanggalKontrol)
    {
        await using var db = await Db.OpenAsync(settings);
        return await HitungNomorAsync(db, kodeDokter, kodePoli, tanggalKontrol);
    }

    private async Task<NomorSuratKontrol> HitungNomorAsync(Db db, string kodeDokter, string kodePoli, DateTime tanggalKontrol)
    {
        var syarat = settings.UrutNoReg switch
        {
            "poli" => "kd_poli=@p1",
            "dokter + poli" => "kd_dokter=@p0 AND kd_poli=@p1",
            _ => "kd_dokter=@p0",
        };
        var reg = await db.CountAsync(
            $"SELECT IFNULL(MAX(CONVERT(no_reg,SIGNED)),0) FROM booking_registrasi WHERE {syarat} AND tanggal_periksa=@p2",
            kodeDokter, kodePoli, tanggalKontrol.Date);
        var surat = await db.CountAsync(
            "SELECT IFNULL(MAX(CONVERT(RIGHT(no_antrian,6),SIGNED)),0) FROM skdp_bpjs WHERE tahun=@p0", tanggalKontrol.Year);
        return new((surat + 1).ToString("000000"), (reg + 1).ToString("000"));
    }

    public async Task<NomorSuratKontrol> SimpanAsync(SuratKontrolIsi isi)
    {
        Periksa(isi);
        await using var db = await Db.OpenAsync(settings);
        NomorSuratKontrol nomor = new("", "");
        await db.WithNamedLockAsync($"simrs.{db.Conn.Database}.skdp_bpjs", "Nomor surat sedang dipakai, coba lagi.", async () =>
        {
            await PastikanMasterAsync(db, isi);
            await PeriksaKuotaAsync(db, isi);
            nomor = await HitungNomorAsync(db, isi.KodeDokter, isi.KodePoli, isi.TanggalKontrol);
            await db.BeginAsync();
            if (JadikanBooking)
            {
                Wajib(await db.CountAsync("SELECT COUNT(*) FROM booking_registrasi WHERE no_rkm_medis=@p0 AND tanggal_periksa=@p1",
                    isi.NoRekamMedis, isi.TanggalKontrol.Date) == 0, "Pasien sudah punya booking registrasi pada tanggal kontrol itu.");
                await db.ExecAsync("""
                    INSERT INTO booking_registrasi (tanggal_booking,jam_booking,no_rkm_medis,tanggal_periksa,kd_dokter,kd_poli,no_reg,kd_pj,
                    limit_reg,waktu_kunjungan,status)
                    SELECT @p0,@p1,@p2,@p3,@p4,@p5,@p6,kd_pj,0,@p7,'Belum' FROM pasien WHERE no_rkm_medis=@p2
                    """, isi.TanggalSurat.Date, isi.TanggalSurat.TimeOfDay, isi.NoRekamMedis, isi.TanggalKontrol.Date, isi.KodeDokter,
                    isi.KodePoli, nomor.NoReg, isi.TanggalKontrol);
            }
            await db.ExecAsync("""
                INSERT INTO skdp_bpjs (tahun,no_rkm_medis,diagnosa,terapi,alasan1,alasan2,rtl1,rtl2,tanggal_datang,tanggal_rujukan,no_antrian,
                kd_dokter,status) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12)
                """, isi.TanggalKontrol.Year, isi.NoRekamMedis, isi.Diagnosa.Trim(), isi.Terapi.Trim(), isi.Alasan1.Trim(), isi.Alasan2.Trim(),
                isi.Rtl1.Trim(), isi.Rtl2.Trim(), isi.TanggalKontrol, isi.TanggalSurat, nomor.NoSurat, isi.KodeDokter, isi.Status);
            await db.CommitAsync();
        });
        return nomor;
    }

    /// <summary>Surat dikenali dari tahun dan nomor antriannya; nomor tidak berubah, dan booking pasangannya ikut disesuaikan.</summary>
    public async Task UbahAsync(int tahun, string noAntrian, SuratKontrolIsi isi)
    {
        Periksa(isi);
        Wajib(isi.TanggalKontrol.Year == tahun, "Tahun tanggal kontrol tidak boleh berubah; hapus lalu buat surat baru.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var lama = await db.FirstAsync("SELECT no_rkm_medis,tanggal_datang FROM skdp_bpjs WHERE tahun=@p0 AND no_antrian=@p1 FOR UPDATE",
            tahun, noAntrian) ?? throw new InvalidOperationException("Surat sudah tidak ada.");
        await PastikanMasterAsync(db, isi);
        var tanggalLama = (lama.Dt("tanggal_datang") ?? isi.TanggalKontrol).Date;
        if (lama.S("no_rkm_medis") != isi.NoRekamMedis || tanggalLama != isi.TanggalKontrol.Date)
            Wajib(await db.CountAsync("SELECT COUNT(*) FROM booking_registrasi WHERE no_rkm_medis=@p0 AND tanggal_periksa=@p1",
                isi.NoRekamMedis, isi.TanggalKontrol.Date) == 0, "Pasien sudah punya booking registrasi pada tanggal kontrol itu.");
        await db.ExecAsync("""
            UPDATE skdp_bpjs SET no_rkm_medis=@p2,diagnosa=@p3,terapi=@p4,alasan1=@p5,alasan2=@p6,rtl1=@p7,rtl2=@p8,tanggal_datang=@p9,
            tanggal_rujukan=@p10,kd_dokter=@p11,status=@p12 WHERE tahun=@p0 AND no_antrian=@p1
            """, tahun, noAntrian, isi.NoRekamMedis, isi.Diagnosa.Trim(), isi.Terapi.Trim(), isi.Alasan1.Trim(), isi.Alasan2.Trim(),
            isi.Rtl1.Trim(), isi.Rtl2.Trim(), isi.TanggalKontrol, isi.TanggalSurat, isi.KodeDokter, isi.Status);
        // Booking yang sudah menjadi registrasi tidak diubah lagi.
        await db.ExecAsync("""
            UPDATE booking_registrasi SET tanggal_booking=@p2,no_rkm_medis=@p3,tanggal_periksa=@p4,kd_dokter=@p5,kd_poli=@p6,waktu_kunjungan=@p7
            WHERE no_rkm_medis=@p0 AND tanggal_periksa=@p1 AND status='Belum'
            """, lama.S("no_rkm_medis"), tanggalLama, isi.TanggalSurat.Date, isi.NoRekamMedis, isi.TanggalKontrol.Date, isi.KodeDokter,
            isi.KodePoli, isi.TanggalKontrol);
        await db.CommitAsync();
    }

    /// <summary>Beda dari Khanza: booking yang sudah terdaftar menjadi registrasi dipertahankan sebagai riwayat.</summary>
    public async Task HapusAsync(int tahun, string noAntrian)
    {
        Wajib(user.HasPermission(Izin), "Anda tidak punya hak akses Surat Kontrol.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var lama = await db.FirstAsync("SELECT no_rkm_medis,tanggal_datang FROM skdp_bpjs WHERE tahun=@p0 AND no_antrian=@p1 FOR UPDATE",
            tahun, noAntrian) ?? throw new InvalidOperationException("Surat sudah tidak ada.");
        await db.ExecAsync("DELETE FROM skdp_bpjs WHERE tahun=@p0 AND no_antrian=@p1", tahun, noAntrian);
        await db.ExecAsync("DELETE FROM booking_registrasi WHERE no_rkm_medis=@p0 AND tanggal_periksa=@p1 AND status='Belum'",
            lama.S("no_rkm_medis"), (lama.Dt("tanggal_datang") ?? DateTime.MinValue).Date);
        await db.CommitAsync();
    }

    private void Periksa(SuratKontrolIsi i)
    {
        Wajib(user.HasPermission(Izin), "Anda tidak punya hak akses Surat Kontrol.");
        Wajib(i.NoRekamMedis.Length > 0, "Pasien belum dipilih.");
        Wajib(i.KodeDokter.Length > 0, "Dokter belum dipilih.");
        Wajib(i.KodePoli.Length > 0, "Poli belum dipilih.");
        Wajib(i.Terapi.Trim().Length > 0, "Terapi wajib diisi.");
        Wajib(i.Diagnosa.Trim().Length > 0, "Diagnosa wajib diisi.");
        Wajib(i.Diagnosa.Trim().Length <= 50, "Diagnosa maksimal 50 karakter.");
        Wajib(i.Terapi.Trim().Length <= 200, "Terapi maksimal 200 karakter.");
        Wajib(new[] { i.Alasan1, i.Alasan2, i.Rtl1, i.Rtl2 }.All(t => t.Trim().Length <= 50), "Alasan dan rencana tindak lanjut maksimal 50 karakter.");
        Wajib(StatusSurat.Contains(i.Status), "Pilih status dari daftar.");
    }

    private static async Task PastikanMasterAsync(Db db, SuratKontrolIsi i)
    {
        Wajib(await db.CountAsync("SELECT COUNT(*) FROM pasien WHERE no_rkm_medis=@p0", i.NoRekamMedis) == 1, "Pasien tidak ditemukan.");
        Wajib(await db.CountAsync("SELECT COUNT(*) FROM dokter WHERE kd_dokter=@p0", i.KodeDokter) == 1, "Dokter tidak ditemukan.");
        Wajib(await db.CountAsync("SELECT COUNT(*) FROM poliklinik WHERE kd_poli=@p0", i.KodePoli) == 1, "Poli tidak ditemukan.");
    }

    /// <summary>Seperti Khanza, hanya bila jadwal dokter di registrasi aktif dan akun bukan Admin Utama.</summary>
    private async Task PeriksaKuotaAsync(Db db, SuratKontrolIsi i)
    {
        if (!settings.JadwalDokterDiRegistrasi || user.IsAdminUtama) return;
        var kuota = await db.ScalarAsync("SELECT MAX(kuota) FROM jadwal WHERE kd_dokter=@p0 AND kd_poli=@p1 AND hari_kerja=@p2",
            i.KodeDokter, i.KodePoli, RegistrasiService.HariJadwal(i.TanggalKontrol));
        Wajib(kuota is not null, "Dokter tidak memiliki jadwal pada poli dan tanggal kontrol yang dipilih.");
        Wajib(await db.CountAsync("SELECT COUNT(*) FROM booking_registrasi WHERE kd_dokter=@p0 AND tanggal_periksa=@p1",
            i.KodeDokter, i.TanggalKontrol.Date) < Convert.ToInt64(kuota), "Eiiits, Kuota registrasi penuh..!!!");
    }

    private static void Wajib(bool syarat, string pesan)
    {
        if (!syarat) throw new InvalidOperationException(pesan);
    }
}
