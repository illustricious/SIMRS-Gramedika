using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Utd;

public sealed record UtdPenyerahan(DateTime Tanggal, string Dinas, string PetugasCross, string PetugasPj, string Keterangan, string AkunBayar,
    string Pengambil, string Alamat, double PpnPersen, IReadOnlyList<string> Kantong, IReadOnlyList<UtdBhp> Medis, IReadOnlyList<UtdBhp> Penunjang);

/// <summary>
/// Penyerahan Darah (UTDPenyerahanDarah) beserta verifikasi bayar dan batalnya (UTDCariPenyerahanDarah). Jurnal debet akun bayar,
/// kredit Penyerahan_Darah sebesar jumlah harga kantong; seperti Khanza, PPN hanya dicatat di nota. Bila set_nota meminta verifikasi
/// kasir, stok BHP dan jurnal baru diproses saat verifikasi. Beda dari Java: satu transaksi, kantong kadaluarsa atau dari donor yang
/// dicekal ditolak, stok BHP tidak boleh minus, dan batal memakai jurnal asal.
/// </summary>
public sealed class UtdPenyerahanService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "utd_penyerahan_darah";
    private const string Judul = "PENJUALAN DARAH DI UTD";

    public async Task<(List<(string Kode, string Nama)> Petugas, List<string> AkunBayar)> ReferensiAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        var p = (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama")).Select(r => (r.S("nip"), r.S("nama"))).ToList();
        var b = (await db.QueryAsync("SELECT nama_bayar FROM akun_bayar ORDER BY nama_bayar")).Select(r => r.S("nama_bayar")).ToList();
        return (p, b);
    }

    /// <summary>Kantong yang boleh diserahkan: masih Ada, belum kadaluarsa, dan donornya tidak dicekal.</summary>
    public async Task<List<Row>> KantongAsync(DateTime tanggal)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT s.no_kantong,k.nama AS komponen,CONCAT(s.golongan_darah,s.resus) AS golongan,s.tanggal_kadaluarsa,k.total AS harga
            FROM utd_stok_darah s JOIN utd_komponen_darah k ON k.kode=s.kode_komponen
            WHERE s.status='Ada' AND s.tanggal_kadaluarsa>=@p0 AND NOT EXISTS(
                SELECT 1 FROM utd_detail_pemisahan_komponen p JOIN utd_donor d ON d.no_donor=p.no_donor WHERE p.no_kantong=s.no_kantong AND d.status='Cekal')
            ORDER BY s.tanggal_kadaluarsa,s.no_kantong
            """, tanggal.Date);
    }

    public async Task<List<Row>> DaftarAsync(DateTime dari, DateTime sampai, string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT h.no_penyerahan,h.tanggal,h.pengambil_darah,p.nama AS petugas,h.status,h.keterangan,h.besarppn,
                   IFNULL(SUM(d.total),0) AS total,GROUP_CONCAT(d.no_kantong SEPARATOR ', ') AS kantong
            FROM utd_penyerahan_darah h LEFT JOIN petugas p ON p.nip=h.nip_cross LEFT JOIN utd_penyerahan_darah_detail d ON d.no_penyerahan=h.no_penyerahan
            WHERE h.tanggal BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_penyerahan,h.pengambil_darah,p.nama,h.status,d.no_kantong) LIKE @p2
            GROUP BY h.no_penyerahan ORDER BY h.tanggal DESC,h.no_penyerahan DESC LIMIT 2000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }

    public async Task<string> SimpanAsync(UtdPenyerahan x)
    {
        Cek();
        if (x.Kantong.Count == 0) throw new ArgumentException("Pilih minimal satu kantong darah.");
        if (x.PetugasCross.Length == 0 || x.PetugasPj.Length == 0) throw new ArgumentException("Petugas cross match dan P.J. wajib dipilih.");
        if (x.Keterangan.Trim().Length is 0 or > 40) throw new ArgumentException("Keterangan wajib diisi, maksimal 40 karakter.");
        if (x.Pengambil.Trim().Length is 0 or > 70 || x.Alamat.Trim().Length is 0 or > 120) throw new ArgumentException("Nama dan alamat pengambil darah wajib diisi.");
        if (x.PpnPersen is < 0 or > 100) throw new ArgumentException("PPN tidak valid.");

        var no = "";
        await TransaksiAsync(async db =>
        {
            var rek = await db.StrAsync("SELECT kd_rek FROM akun_bayar WHERE nama_bayar=@p0", x.AkunBayar);
            if (string.IsNullOrEmpty(rek)) throw new ArgumentException("Akun bayar wajib dipilih.");
            var verifikasi = await db.StrAsync("SELECT verifikasi_penyerahan_darah_di_kasir FROM set_nota LIMIT 1") == "Yes";
            var awalan = x.Tanggal.ToString("yyyy/MM") + "/PD";
            no = await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(no_penyerahan,5),SIGNED)),0) FROM utd_penyerahan_darah WHERE no_penyerahan LIKE @p0",
                awalan, 5, awalan + "%");
            await db.ExecAsync("""
                INSERT INTO utd_penyerahan_darah(no_penyerahan,tanggal,dinas,nip_cross,keterangan,status,kd_rek,pengambil_darah,alamat_pengambil_darah,nip_pj,besarppn)
                VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,0)
                """, no, x.Tanggal.Date, x.Dinas, x.PetugasCross, x.Keterangan.Trim(), verifikasi ? "Belum Dibayar" : "Sudah Dibayar", rek,
                x.Pengambil.Trim(), x.Alamat.Trim(), x.PetugasPj);

            var total = 0d;
            foreach (var kantong in x.Kantong.Distinct())
            {
                var k = await db.FirstAsync("""
                    SELECT s.status,s.tanggal_kadaluarsa,k.jasa_sarana,k.paket_bhp,k.kso,k.manajemen,k.total
                    FROM utd_stok_darah s JOIN utd_komponen_darah k ON k.kode=s.kode_komponen WHERE s.no_kantong=@p0 FOR UPDATE
                    """, kantong) ?? throw new InvalidOperationException($"Kantong {kantong} tidak ditemukan.");
                if (k.S("status") != "Ada") throw new InvalidOperationException($"Kantong {kantong} berstatus {k.S("status")}.");
                if (k.Dt("tanggal_kadaluarsa") < x.Tanggal.Date) throw new InvalidOperationException($"Kantong {kantong} sudah kadaluarsa.");
                if (await db.CountAsync("SELECT COUNT(*) FROM utd_detail_pemisahan_komponen p JOIN utd_donor d ON d.no_donor=p.no_donor WHERE p.no_kantong=@p0 AND d.status='Cekal'", kantong) > 0)
                    throw new InvalidOperationException($"Kantong {kantong} berasal dari donor yang dicekal.");
                await db.ExecAsync("INSERT INTO utd_penyerahan_darah_detail(no_penyerahan,no_kantong,jasa_sarana,paket_bhp,kso,manajemen,total) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6)",
                    no, kantong, k.D("jasa_sarana"), k.D("paket_bhp"), k.D("kso"), k.D("manajemen"), k.D("total"));
                await db.ExecAsync("UPDATE utd_stok_darah SET status='Diambil' WHERE no_kantong=@p0", kantong);
                total += k.D("total");
            }
            if (!(total > 0)) throw new InvalidOperationException("Harga komponen darah belum diisi.");
            await db.ExecAsync("UPDATE utd_penyerahan_darah SET besarppn=@p1 WHERE no_penyerahan=@p0", no, x.PpnPersen / 100 * total);

            foreach (var (medis, baris) in new[] { (true, x.Medis), (false, x.Penunjang) })
                foreach (var b in baris.Where(b => b.Jumlah > 0))
                {
                    var harga = await db.ScalarAsync($"SELECT hargaterakhir FROM {Stok(medis)} WHERE kode_brng=@p0", b.Kode)
                        ?? throw new InvalidOperationException($"BHP {b.Kode} tidak ada di stok UTD.");
                    await db.ExecAsync($"INSERT INTO {Pakai(medis)}(no_penyerahan,kode_brng,jml,harga,total) VALUES(@p0,@p1,@p2,@p3,@p4)",
                        no, b.Kode, b.Jumlah, Convert.ToDouble(harga), b.Jumlah * Convert.ToDouble(harga));
                }
            if (!verifikasi) await BayarAsync(db, no, x.Tanggal, x.Pengambil.Trim(), rek, total);
        });
        return no;
    }

    /// <summary>Verifikasi kasir untuk penyerahan 'Belum Dibayar': potong stok BHP, jurnal, dan catat pembayaran.</summary>
    public Task VerifikasiAsync(string no) => TransaksiAsync(async db =>
    {
        var h = await HeaderAsync(db, no);
        if (h.S("status") != "Belum Dibayar") throw new InvalidOperationException("Penyerahan ini sudah dibayar.");
        var total = Convert.ToDouble(await db.ScalarAsync("SELECT IFNULL(SUM(total),0) FROM utd_penyerahan_darah_detail WHERE no_penyerahan=@p0", no));
        await db.ExecAsync("UPDATE utd_penyerahan_darah SET status='Sudah Dibayar' WHERE no_penyerahan=@p0", no);
        await BayarAsync(db, no, h.Dt("tanggal") ?? DateTime.Today, h.S("pengambil_darah"), h.S("kd_rek"), total);
    });

    public Task BatalAsync(string no) => TransaksiAsync(async db =>
    {
        var h = await HeaderAsync(db, no);
        foreach (var k in await db.QueryAsync("SELECT no_kantong FROM utd_penyerahan_darah_detail WHERE no_penyerahan=@p0", no))
            await db.ExecAsync("UPDATE utd_stok_darah SET status='Ada' WHERE no_kantong=@p0", k.S("no_kantong"));
        if (h.S("status") == "Sudah Dibayar")
        {
            foreach (var medis in new[] { true, false })
                foreach (var b in await db.QueryAsync($"SELECT kode_brng,jml,harga FROM {Pakai(medis)} WHERE no_penyerahan=@p0", no))
                    await db.ExecAsync($"INSERT INTO {Stok(medis)}(kode_brng,stok,hargaterakhir) VALUES(@p0,@p1,@p2) ON DUPLICATE KEY UPDATE stok=stok+@p1",
                        b.S("kode_brng"), b.D("jml"), b.D("harga"));
            var jurnal = await db.StrAsync("SELECT no_jurnal FROM jurnal WHERE no_bukti=@p0 AND keterangan LIKE @p1 ORDER BY tgl_jurnal DESC,jam_jurnal DESC,no_jurnal DESC LIMIT 1",
                no, Judul + "%");
            var asal = string.IsNullOrEmpty(jurnal) ? [] : await db.QueryAsync("SELECT kd_rek,debet,kredit FROM detailjurnal WHERE no_jurnal=@p0", jurnal);
            if (asal.Count == 0) throw new InvalidOperationException("Jurnal asal tidak ditemukan; batalkan lewat Khanza.");
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, $"PEMBATALAN {Judul}, OLEH {user.KodeLegacy}",
                asal.Select(a => new JurnalLine(a.S("kd_rek"), "Pembalik", a.D("kredit"), a.D("debet"))));
            await db.ExecAsync("DELETE FROM tagihan_sadewa WHERE no_nota=@p0", no);
        }
        foreach (var medis in new[] { true, false }) await db.ExecAsync($"DELETE FROM {Pakai(medis)} WHERE no_penyerahan=@p0", no);
        await db.ExecAsync("DELETE FROM utd_penyerahan_darah_detail WHERE no_penyerahan=@p0", no);
        await db.ExecAsync("DELETE FROM utd_penyerahan_darah WHERE no_penyerahan=@p0", no);
    });

    private async Task BayarAsync(Db db, string no, DateTime tanggal, string pengambil, string rek, double total)
    {
        foreach (var medis in new[] { true, false })
            foreach (var b in await db.QueryAsync($"SELECT kode_brng,jml FROM {Pakai(medis)} WHERE no_penyerahan=@p0", no))
                if (await db.ExecAsync($"UPDATE {Stok(medis)} SET stok=stok-@p1 WHERE kode_brng=@p0 AND stok>=@p1", b.S("kode_brng"), b.D("jml")) != 1)
                    throw new InvalidOperationException($"Stok UTD {b.S("kode_brng")} tidak cukup.");
        var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
        var pendapatan = akun.GetValueOrDefault("Penyerahan_Darah", "");
        if (pendapatan.Length == 0) throw new InvalidOperationException("Rekening Penyerahan Darah belum diatur di Pengaturan Rekening.");
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, $"{Judul}, OLEH {user.KodeLegacy}",
            [new(rek, "Cara Bayar", total, 0), new(pendapatan, "Penjualan Darah UTD", 0, total)]);
        await db.ExecAsync("""
            INSERT INTO tagihan_sadewa(no_nota,no_rkm_medis,nama_pasien,alamat,tgl_bayar,jenis_bayar,jumlah_tagihan,jumlah_bayar,status,petugas)
            VALUES(@p0,'-',@p1,'-',TIMESTAMP(@p2,CURTIME()),'Pelunasan',@p3,@p3,'Sudah',@p4)
            """, no, pengambil.Replace("'", "").Length > 60 ? pengambil.Replace("'", "")[..60] : pengambil.Replace("'", ""), tanggal.Date, total, user.KodeLegacy);
    }

    private static async Task<Row> HeaderAsync(Db db, string no) =>
        await db.FirstAsync("SELECT status,tanggal,pengambil_darah,kd_rek FROM utd_penyerahan_darah WHERE no_penyerahan=@p0 FOR UPDATE", no)
        ?? throw new InvalidOperationException("Penyerahan sudah tidak ada.");

    private static string Stok(bool medis) => medis ? "utd_stok_medis" : "utd_stok_penunjang";

    private static string Pakai(bool medis) => medis ? "utd_penggunaan_medis_penyerahan_darah" : "utd_penggunaan_penunjang_penyerahan_darah";

    private async Task TransaksiAsync(Func<Db, Task> kerja)
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try { await kerja(db); await db.CommitAsync(); }
        catch { await db.DisposeTxAsync(); throw; }
    }

    private void Cek()
    {
        if (!user.HasPermission(Izin)) throw new InvalidOperationException($"Akun tidak memiliki hak {Izin}.");
    }
}
