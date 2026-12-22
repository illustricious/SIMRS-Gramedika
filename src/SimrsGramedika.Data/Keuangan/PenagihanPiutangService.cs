using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Keuangan;

/// <summary>
/// Penagihan Piutang Pasien (KeuanganPenagihanPiutangPasien dan KeuanganCariPenagihanPiutangPasien): menyusun tagihan per penjamin dari
/// sisa piutang pasien, daftar tagihan, ubah status, dan hapus (hanya Admin Utama, seperti Java). Tidak ada jurnal.
/// Beda dari Java: pasien tanpa nota atau perusahaan tetap tampil, satu no. rawat dijumlahkan jadi satu baris, sisa dibaca ulang saat simpan,
/// dan rincian ikut dihapus bersama kepala tagihan.
/// </summary>
public sealed class PenagihanPiutangService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "penagihan_piutang_pasien";
    public static readonly string[] Status = ["Proses Penagihan", "Sudah Dibayar", "Belum Lunas"];
    public bool BolehHapus => user.IsAdminUtama;

    public async Task<(List<(string Kode, string Nama)> Penjamin, List<(string Kode, string Nama)> Pegawai, List<(string Kode, string Nama)> Rekening)> ReferensiAsync()
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        var pj = (await db.QueryAsync("SELECT kd_pj,png_jawab FROM penjab WHERE status='1' ORDER BY png_jawab")).Select(r => (r.S("kd_pj"), r.S("png_jawab"))).ToList();
        var pg = (await db.QueryAsync("SELECT nik,nama FROM pegawai WHERE stts_aktif<>'KELUAR' ORDER BY nama")).Select(r => (r.S("nik"), r.S("nama"))).ToList();
        var rk = (await db.QueryAsync("SELECT kd_rek,nama_bank,no_rek FROM akun_penagihan_piutang ORDER BY nama_bank"))
            .Select(r => (r.S("kd_rek"), $"{r.S("nama_bank")} {r.S("no_rek")}")).ToList();
        return (pj, pg, rk);
    }

    public async Task<string> NomorBerikutnyaAsync(DateTime tanggal)
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        return await NomorAsync(db, tanggal);
    }

    private static Task<string> NomorAsync(Db db, DateTime tanggal) => db.AutoNomorAsync(
        "SELECT IFNULL(MAX(CONVERT(RIGHT(no_tagihan,3),SIGNED)),0) FROM penagihan_piutang WHERE tanggal=@p0", "PP" + tanggal.ToString("yyyyMMdd"), 3, tanggal.Date);

    /// <param name="statusLanjut">"" semua, "Ralan" atau "Ranap".</param>
    public async Task<List<Row>> PiutangAsync(string kdPj, string statusLanjut, bool hanyaBelumDitagih, string? cari)
    {
        Cek();
        if (kdPj.Length == 0) throw new ArgumentException("Pilih penjamin dulu.");
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT p.no_rawat,p.tgl_piutang,p.no_rkm_medis,s.nm_pasien,r.status_lanjut,SUM(d.sisapiutang) AS sisa,s.no_peserta,c.nama_perusahaan
            FROM piutang_pasien p JOIN detail_piutang_pasien d ON d.no_rawat=p.no_rawat JOIN reg_periksa r ON r.no_rawat=p.no_rawat
            LEFT JOIN pasien s ON s.no_rkm_medis=p.no_rkm_medis LEFT JOIN perusahaan_pasien c ON c.kode_perusahaan=s.perusahaan_pasien
            WHERE d.kd_pj=@p0 AND d.sisapiutang>=1 AND (@p1='' OR r.status_lanjut=@p1)
              AND (@p2=0 OR NOT EXISTS(SELECT 1 FROM detail_penagihan_piutang x WHERE x.no_rawat=p.no_rawat))
              AND CONCAT_WS(' ',p.no_rawat,p.no_rkm_medis,s.nm_pasien) LIKE @p3
            GROUP BY p.no_rawat ORDER BY p.tgl_piutang,p.no_rawat LIMIT 2000
            """, kdPj, statusLanjut, hanyaBelumDitagih ? 1 : 0, "%" + (cari ?? "").Trim() + "%");
    }

    public async Task<string> SimpanAsync(DateTime tanggal, DateTime tempo, string nip, string menyetujui, string kdPj, string kdRek, string catatan, IReadOnlyList<string> noRawat)
    {
        Cek();
        catatan = catatan.Trim();
        if (nip.Length == 0 || menyetujui.Length == 0) throw new ArgumentException("Petugas dan yang menyetujui wajib dipilih.");
        if (kdPj.Length == 0) throw new ArgumentException("Penjamin wajib dipilih.");
        if (kdRek.Length == 0) throw new ArgumentException("Rekening tujuan wajib dipilih.");
        if (catatan.Length is 0 or > 100) throw new ArgumentException("Catatan wajib diisi, maksimal 100 karakter.");
        if (tempo.Date < tanggal.Date) throw new ArgumentException("Jatuh tempo tidak boleh sebelum tanggal tagihan.");
        var pilih = noRawat.Distinct().ToList();
        if (pilih.Count == 0) throw new ArgumentException("Belum ada piutang yang dipilih.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var no = await NomorAsync(db, tanggal);
            await db.ExecAsync("""
                INSERT INTO penagihan_piutang(no_tagihan,tanggal,tanggaltempo,tempo,nip,nip_menyetujui,kd_pj,catatan,kd_rek,status)
                VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,'Proses Penagihan')
                """, no, tanggal.Date, tempo.Date, (tempo.Date - tanggal.Date).Days, nip, menyetujui, kdPj, catatan, kdRek);
            foreach (var rawat in pilih)
            {
                var sisa = Convert.ToDouble(await db.ScalarAsync(
                    "SELECT IFNULL(SUM(sisapiutang),0) FROM detail_piutang_pasien WHERE no_rawat=@p0 AND kd_pj=@p1", rawat, kdPj));
                if (sisa < 1) throw new InvalidOperationException($"{rawat} sudah tidak punya sisa piutang. Muat ulang daftar.");
                await db.ExecAsync("INSERT INTO detail_penagihan_piutang(no_tagihan,no_rawat,sisapiutang) VALUES(@p0,@p1,@p2)", no, rawat, sisa);
            }
            await db.CommitAsync();
            return no;
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public async Task<List<Row>> DaftarAsync(DateTime dari, DateTime sampai, string status, string? cari)
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT h.no_tagihan,h.tanggal,h.tanggaltempo,h.tempo,j.png_jawab,p.nama AS petugas,m.nama AS penyetuju,h.status,
                   COUNT(d.no_rawat) AS jumlah,IFNULL(SUM(d.sisapiutang),0) AS total,a.nama_bank,a.no_rek,h.catatan
            FROM penagihan_piutang h LEFT JOIN penjab j ON j.kd_pj=h.kd_pj LEFT JOIN pegawai p ON p.nik=h.nip LEFT JOIN pegawai m ON m.nik=h.nip_menyetujui
            LEFT JOIN akun_penagihan_piutang a ON a.kd_rek=h.kd_rek LEFT JOIN detail_penagihan_piutang d ON d.no_tagihan=h.no_tagihan
            WHERE h.tanggal BETWEEN @p0 AND @p1 AND (@p2='' OR h.status=@p2)
              AND CONCAT_WS(' ',h.no_tagihan,j.png_jawab,p.nama,m.nama,a.nama_bank,a.no_rek,h.catatan) LIKE @p3
            GROUP BY h.no_tagihan ORDER BY h.tanggal DESC,h.no_tagihan DESC LIMIT 2000
            """, dari.Date, sampai.Date, status, "%" + (cari ?? "").Trim() + "%");
    }

    public async Task<List<Row>> RincianAsync(string no)
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT d.no_rawat,p.tgl_piutang,p.no_rkm_medis,s.nm_pasien,s.no_peserta,c.nama_perusahaan,r.status_lanjut,d.sisapiutang
            FROM detail_penagihan_piutang d LEFT JOIN piutang_pasien p ON p.no_rawat=d.no_rawat LEFT JOIN reg_periksa r ON r.no_rawat=d.no_rawat
            LEFT JOIN pasien s ON s.no_rkm_medis=p.no_rkm_medis LEFT JOIN perusahaan_pasien c ON c.kode_perusahaan=s.perusahaan_pasien
            WHERE d.no_tagihan=@p0 ORDER BY p.tgl_piutang,d.no_rawat
            """, no);
    }

    public async Task UbahStatusAsync(string no, string status)
    {
        Cek();
        if (!Status.Contains(status)) throw new ArgumentException("Status tidak dikenal.");
        await using var db = await Db.OpenAsync(settings);
        if (await db.CountAsync("SELECT COUNT(*) FROM penagihan_piutang WHERE no_tagihan=@p0", no) == 0) throw new InvalidOperationException("Tagihan sudah tidak ada.");
        await db.ExecAsync("UPDATE penagihan_piutang SET status=@p0 WHERE no_tagihan=@p1", status, no);
    }

    public async Task HapusAsync(string no)
    {
        Cek();
        if (!BolehHapus) throw new InvalidOperationException("Hanya Admin Utama yang boleh menghapus tagihan.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            await db.ExecAsync("DELETE FROM detail_penagihan_piutang WHERE no_tagihan=@p0", no);
            await db.ExecAsync("DELETE FROM penagihan_piutang WHERE no_tagihan=@p0", no);
            await db.CommitAsync();
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    private void Cek()
    {
        if (!user.HasPermission(Izin)) throw new InvalidOperationException($"Akun tidak memiliki hak {Izin}.");
    }
}
