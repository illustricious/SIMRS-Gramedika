using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Keuangan;

public sealed record BayarBebanBaris(DateTime Tanggal, string KodePemberi, string NoHutang, string KdRek, string NamaBayar, string NoBukti, double Besar);

/// <summary>
/// Beban Hutang Lain dan pembayarannya, mengikuti <c>KeuanganBebanHutangLain.java</c> dan <c>KeuanganBayarBebanHutangLain.java</c>.
/// Hutang baru: debit rekening Beban_Hutang_Lain (set_akun), kredit rekening pemberi hutang. Bayar: debit rekening pemberi,
/// kredit akun bayar. Pembatalan membuat jurnal balik. Akun Host-to-Host Bank Mandiri ditolak (tetap di Khanza).
/// </summary>
public sealed class BebanHutangLainRepository(DatabaseSettings settings)
{
    public const string HutangKey = "btnBebanHutangLain";
    public const string BayarKey = "btnBayarBebanHutangLain";
    private const string PermHutang = "beban_hutang_lain", PermBayar = "bayar_beban_hutang_lain";

    private static void Izin(AuthenticatedUser user, string perm)
    {
        if (!user.HasPermission(perm)) throw new InvalidOperationException("Akun tidak memiliki hak untuk menu ini.");
    }

    public async Task<List<(string Kode, string Nama)>> PetugasAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama")).Select(r => (r.S("nip"), r.S("nama"))).ToList();
    }

    public async Task<List<(string Kode, string Nama)>> PemberiAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT kode_pemberi_hutang,nama_pemberi_hutang FROM pemberi_hutang_lain WHERE status='1' AND COALESCE(kd_rek,'')<>'' ORDER BY nama_pemberi_hutang"))
            .Select(r => (r.S("kode_pemberi_hutang"), r.S("nama_pemberi_hutang"))).ToList();
    }

    public Task<List<string>> AkunBayarAsync() => new BayarPemesananRepository(settings).AkunBayarAsync();

    public async Task<List<Row>> DaftarHutangAsync(AuthenticatedUser user, DateTime dari, DateTime sampai, string? cari, bool belumLunas)
    {
        Izin(user, PermHutang);
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT h.no_hutang,h.tgl_hutang,h.nip,p.nama AS petugas,h.kode_pemberi_hutang,m.nama_pemberi_hutang,h.keterangan,h.tgltempo,h.nominal,h.sisahutang,h.status
            FROM beban_hutang_lain h
            LEFT JOIN petugas p ON p.nip=h.nip
            LEFT JOIN pemberi_hutang_lain m ON m.kode_pemberi_hutang=h.kode_pemberi_hutang
            WHERE h.tgl_hutang BETWEEN @p0 AND @p1 {(belumLunas ? "AND h.status='Belum Lunas'" : "")}
              AND (@p2='' OR CONCAT_WS(' ',h.no_hutang,h.nip,p.nama,h.kode_pemberi_hutang,m.nama_pemberi_hutang,h.keterangan,h.status) LIKE CONCAT('%',@p2,'%'))
            ORDER BY h.tgl_hutang,h.no_hutang
            LIMIT 3000
            """, dari.Date, sampai.Date, (cari ?? "").Trim());
    }

    public async Task<string> NomorBerikutnyaAsync(DateTime tanggal)
    {
        await using var db = await Db.OpenAsync(settings);
        return await NomorAsync(db, tanggal, false);
    }

    private static async Task<string> NomorAsync(Db db, DateTime tanggal, bool kunci)
    {
        var maks = await db.CountAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_hutang,4),SIGNED)),0) FROM beban_hutang_lain WHERE tgl_hutang=@p0{(kunci ? " FOR UPDATE" : "")}", tanggal.Date);
        if (maks >= 9999) throw new InvalidOperationException("Nomor hutang untuk tanggal ini sudah penuh.");
        return $"BHL{tanggal:yyyyMMdd}{maks + 1:0000}";
    }

    private static async Task<string> AkunKontraAsync(Db db, string kodePemberi)
    {
        var r = await db.FirstAsync("SELECT kd_rek FROM pemberi_hutang_lain WHERE kode_pemberi_hutang=@p0", kodePemberi)
            ?? throw new InvalidOperationException("Pemberi hutang tidak ditemukan.");
        var rek = r.S("kd_rek");
        if (rek.Length == 0) throw new InvalidOperationException("Pemberi hutang belum punya rekening.");
        return rek;
    }

    private static async Task<string> AkunBebanAsync(Db db)
    {
        var rek = (await db.FirstAsync("SELECT Beban_Hutang_Lain AS kd FROM set_akun LIMIT 1"))?.S("kd") ?? "";
        if (rek.Length == 0) throw new InvalidOperationException("Rekening Beban_Hutang_Lain belum diatur pada set_akun.");
        return rek;
    }

    public async Task<string> SimpanHutangAsync(AuthenticatedUser user, DateTime tanggal, string nip, string kodePemberi, string keterangan, DateTime tempo, double nominal)
    {
        Izin(user, PermHutang);
        keterangan = (keterangan ?? "").Trim();
        if (string.IsNullOrWhiteSpace(nip)) throw new ArgumentException("Pilih petugas.");
        if (string.IsNullOrWhiteSpace(kodePemberi)) throw new ArgumentException("Pilih pemberi hutang.");
        if (keterangan.Length > 100) throw new ArgumentException("Keterangan maksimal 100 karakter.");
        if (!double.IsFinite(nominal) || nominal <= 0) throw new ArgumentException("Nominal hutang harus lebih dari nol.");
        if (tempo.Date < tanggal.Date) throw new ArgumentException("Jatuh tempo tidak boleh sebelum tanggal hutang.");
        nominal = Math.Round(nominal, 2);
        await using var db = await Db.OpenAsync(settings);
        var nomor = "";
        await db.WithNamedLockAsync($"simrs.bebanhutang.{db.Conn.Database}", "Hutang sedang disimpan oleh pengguna lain.", async () =>
        {
            await db.BeginAsync();
            if (await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0", nip) == 0) throw new ArgumentException("Petugas tidak ditemukan.");
            var kontra = await AkunKontraAsync(db, kodePemberi);
            var beban = await AkunBebanAsync(db);
            nomor = await NomorAsync(db, tanggal, true);
            await db.ExecAsync("INSERT INTO beban_hutang_lain(no_hutang,tgl_hutang,nip,kode_pemberi_hutang,kd_rek,keterangan,tgltempo,nominal,sisahutang,status) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p7,'Belum Lunas')",
                nomor, tanggal.Date, nip, kodePemberi, beban, keterangan, tempo.Date, nominal);
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, nomor, $"BEBAN HUTANG LAIN, OLEH {user.KodeLegacy}",
                [new JurnalLine(beban, "BEBAN HUTANG LAIN", nominal, 0), new JurnalLine(kontra, "PEMBERI HUTANG", 0, nominal)]);
            await db.CommitAsync();
        });
        return nomor;
    }

    public async Task HapusHutangAsync(AuthenticatedUser user, string noHutang)
    {
        Izin(user, PermHutang);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var h = await db.FirstAsync("SELECT kode_pemberi_hutang,kd_rek,nominal FROM beban_hutang_lain WHERE no_hutang=@p0 FOR UPDATE", noHutang)
            ?? throw new InvalidOperationException("Hutang tidak ditemukan.");
        if (await db.CountAsync("SELECT COUNT(*) FROM bayar_beban_hutang_lain WHERE no_hutang=@p0", noHutang) > 0)
            throw new InvalidOperationException("Hutang sudah memiliki pembayaran; batalkan pembayarannya dulu.");
        var kontra = await AkunKontraAsync(db, h.S("kode_pemberi_hutang"));
        await db.ExecAsync("DELETE FROM beban_hutang_lain WHERE no_hutang=@p0", noHutang);
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, noHutang, $"PEMBATALAN BEBAN HUTANG LAIN, OLEH {user.KodeLegacy}",
            [new JurnalLine(h.S("kd_rek"), "BEBAN HUTANG LAIN", 0, h.D("nominal")), new JurnalLine(kontra, "PEMBERI HUTANG", h.D("nominal"), 0)]);
        await db.CommitAsync();
    }

    public async Task<List<Row>> DaftarBayarAsync(AuthenticatedUser user, DateTime dari, DateTime sampai, string? cari)
    {
        Izin(user, PermBayar);
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT b.tgl_bayar,b.kode_pemberi_hutang,m.nama_pemberi_hutang,b.besar_cicilan,b.keterangan,b.no_hutang,b.kd_rek,b.nama_bayar,b.no_bukti
            FROM bayar_beban_hutang_lain b LEFT JOIN pemberi_hutang_lain m ON m.kode_pemberi_hutang=b.kode_pemberi_hutang
            WHERE b.tgl_bayar BETWEEN @p0 AND @p1
              AND (@p2='' OR CONCAT_WS(' ',b.no_hutang,m.nama_pemberi_hutang,b.nama_bayar,b.no_bukti,b.keterangan) LIKE CONCAT('%',@p2,'%'))
            ORDER BY b.tgl_bayar DESC,b.no_hutang
            LIMIT 3000
            """, dari.Date, sampai.Date, (cari ?? "").Trim());
    }

    private static async Task<string> AkunBayarRekAsync(Db db, string namaBayar)
    {
        var rek = (await db.FirstAsync("SELECT kd_rek FROM akun_bayar_hutang WHERE nama_bayar=@p0", namaBayar))?.S("kd_rek") ?? "";
        if (rek.Length == 0) throw new InvalidOperationException("Akun bayar tidak punya rekening. Hubungi administrator.");
        if (await db.CountAsync("SELECT COUNT(*) FROM set_akun_mandiri WHERE kd_rek=@p0", rek) > 0)
            throw new InvalidOperationException("Akun Host-to-Host Bank Mandiri belum didukung di Gramedika. Lakukan di Khanza.");
        return rek;
    }

    public async Task BayarAsync(AuthenticatedUser user, DateTime tanggal, string noHutang, double cicilan, string keterangan, string namaBayar, string noBukti)
    {
        Izin(user, PermBayar);
        noHutang = (noHutang ?? "").Trim(); noBukti = (noBukti ?? "").Trim(); keterangan = (keterangan ?? "").Trim();
        if (noHutang.Length == 0) throw new ArgumentException("Pilih hutang.");
        if (keterangan.Length == 0) throw new ArgumentException("Keterangan wajib diisi.");
        if (keterangan.Length > 100) throw new ArgumentException("Keterangan maksimal 100 karakter.");
        if (string.IsNullOrWhiteSpace(namaBayar)) throw new ArgumentException("Pilih akun bayar.");
        if (noBukti.Length == 0) throw new ArgumentException("No. bukti wajib diisi.");
        if (noBukti.Length > 30) throw new ArgumentException("No. bukti maksimal 30 karakter.");
        if (!double.IsFinite(cicilan) || cicilan <= 0) throw new ArgumentException("Besar cicilan harus lebih dari nol.");
        cicilan = Math.Round(cicilan, 2);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var h = await db.FirstAsync("SELECT kode_pemberi_hutang,sisahutang,status FROM beban_hutang_lain WHERE no_hutang=@p0 FOR UPDATE", noHutang)
            ?? throw new InvalidOperationException("Hutang tidak ditemukan.");
        var sisa = Math.Round(h.D("sisahutang") - cicilan, 2);
        if (h.S("status") == "Sudah Lunas" || sisa < 0) throw new ArgumentException($"Cicilan melebihi sisa hutang ({h.D("sisahutang"):N0}).");
        var kontra = await AkunKontraAsync(db, h.S("kode_pemberi_hutang"));
        var rekBayar = await AkunBayarRekAsync(db, namaBayar);
        if (await db.CountAsync("SELECT COUNT(*) FROM bayar_beban_hutang_lain WHERE tgl_bayar=@p0 AND kode_pemberi_hutang=@p1 AND no_hutang=@p2 AND kd_rek=@p3 AND nama_bayar=@p4",
                tanggal.Date, h.S("kode_pemberi_hutang"), noHutang, rekBayar, namaBayar) > 0)
            throw new InvalidOperationException("Pembayaran dengan tanggal dan akun bayar yang sama untuk hutang ini sudah ada.");
        await db.ExecAsync("INSERT INTO bayar_beban_hutang_lain(tgl_bayar,kode_pemberi_hutang,besar_cicilan,keterangan,no_hutang,kd_rek,nama_bayar,no_bukti) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)",
            tanggal.Date, h.S("kode_pemberi_hutang"), cicilan, keterangan, noHutang, rekBayar, namaBayar, noBukti);
        await db.ExecAsync("UPDATE beban_hutang_lain SET sisahutang=@p1,status=@p2 WHERE no_hutang=@p0", noHutang, sisa, sisa <= 1 ? "Sudah Lunas" : "Belum Lunas");
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, noBukti, $"BAYAR BEBAN HUTANG LAIN NO.HUTANG {noHutang}, OLEH {user.KodeLegacy}",
            [new JurnalLine(kontra, "PEMBERI HUTANG", cicilan, 0), new JurnalLine(rekBayar, namaBayar, 0, cicilan)]);
        await db.CommitAsync();
    }

    public async Task BatalBayarAsync(AuthenticatedUser user, BayarBebanBaris b)
    {
        Izin(user, PermBayar);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var h = await db.FirstAsync("SELECT sisahutang FROM beban_hutang_lain WHERE no_hutang=@p0 FOR UPDATE", b.NoHutang)
            ?? throw new InvalidOperationException("Hutang tidak ditemukan.");
        var kontra = await AkunKontraAsync(db, b.KodePemberi);
        if (await db.ExecAsync("DELETE FROM bayar_beban_hutang_lain WHERE tgl_bayar=@p0 AND kode_pemberi_hutang=@p1 AND no_hutang=@p2 AND kd_rek=@p3 AND nama_bayar=@p4 AND no_bukti=@p5 AND besar_cicilan=@p6",
                b.Tanggal.Date, b.KodePemberi, b.NoHutang, b.KdRek, b.NamaBayar, b.NoBukti, b.Besar) != 1)
            throw new InvalidOperationException("Pembayaran berubah atau tidak ditemukan. Muat ulang daftar.");
        await db.ExecAsync("UPDATE beban_hutang_lain SET sisahutang=sisahutang+@p1,status='Belum Lunas' WHERE no_hutang=@p0", b.NoHutang, b.Besar);
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, b.NoBukti, $"PEMBATALAN BAYAR BEBAN HUTANG LAIN NO.HUTANG {b.NoHutang}, OLEH {user.KodeLegacy}",
            [new JurnalLine(kontra, "PEMBERI HUTANG", 0, b.Besar), new JurnalLine(b.KdRek, b.NamaBayar, b.Besar, 0)]);
        await db.CommitAsync();
    }
}
