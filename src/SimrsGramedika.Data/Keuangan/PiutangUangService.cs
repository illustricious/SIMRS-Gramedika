using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Keuangan;

public sealed record BayarPinjamanBaris(string Nota, double Jumlah);

/// <summary>
/// Piutang Peminjaman Uang (KeuanganPiutangPeminjamanUang, ...BelumLunas, KeuanganBayarPiutangPeminjamanUang).
/// Pinjaman: debet rekening peminjam, kredit akun bayar. Pembayaran: debet akun bayar, kredit rekening peminjam.
/// Beda dari Java: pinjaman yang sudah dicicil tidak bisa dihapus, pembayaran tidak boleh melebihi sisa, pembatalan memakai jurnal asal,
/// jurnal batal pinjaman memakai nota yang dihapus (Java memakai isi kotak No. Nota), dan bayar banyak nota memakai keterangan jurnal yang sama
/// dengan bayar tunggal (Java menulis "PIUTANG JASA PERUSAHAAN").
/// </summary>
public sealed class PiutangUangService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string IzinPinjam = "piutang_lainlain", IzinBayar = "bayar_piutang_lain", IzinBelumLunas = "piutang_peminjaman_uang_belum_lunas";
    public bool BolehPinjam => user.HasPermission(IzinPinjam);
    public bool BolehBayar => user.HasPermission(IzinBayar);

    public async Task<(List<(string Kode, string Nama)> Petugas, List<(string Kode, string Nama)> Peminjam, List<string> AkunBayar)> ReferensiAsync()
    {
        Cek(IzinPinjam, IzinBayar, IzinBelumLunas);
        await using var db = await Db.OpenAsync(settings);
        var p = (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama")).Select(r => (r.S("nip"), r.S("nama"))).ToList();
        var m = (await db.QueryAsync("SELECT kode_peminjam,nama_peminjam FROM peminjampiutang WHERE status='1' ORDER BY nama_peminjam"))
            .Select(r => (r.S("kode_peminjam"), r.S("nama_peminjam"))).ToList();
        var a = (await db.QueryAsync("SELECT nama_bayar FROM akun_bayar ORDER BY nama_bayar")).Select(r => r.S("nama_bayar")).ToList();
        return (p, m, a);
    }

    public async Task<string> NomorBerikutnyaAsync(DateTime tanggal)
    {
        Cek(IzinPinjam);
        await using var db = await Db.OpenAsync(settings);
        return await NomorAsync(db, tanggal);
    }

    private static Task<string> NomorAsync(Db db, DateTime tanggal) => db.AutoNomorAsync(
        "SELECT IFNULL(MAX(CONVERT(RIGHT(nota_piutang,4),SIGNED)),0) FROM piutang_lainlain WHERE tgl_piutang=@p0", "PLL" + tanggal.ToString("yyyyMMdd"), 4, tanggal.Date);

    public async Task<string> SimpanAsync(DateTime tanggal, DateTime tempo, string nip, string peminjam, string akunBayar, double nominal, string keterangan)
    {
        Cek(IzinPinjam);
        keterangan = keterangan.Trim();
        if (nip.Length == 0) throw new ArgumentException("Petugas wajib dipilih.");
        if (peminjam.Length == 0) throw new ArgumentException("Peminjam wajib dipilih.");
        if (!(nominal > 0)) throw new ArgumentException("Nominal pinjaman harus lebih dari 0.");
        if (keterangan.Length > 100) throw new ArgumentException("Keterangan maksimal 100 karakter.");
        if (tempo.Date < tanggal.Date) throw new ArgumentException("Jatuh tempo tidak boleh sebelum tanggal pinjam.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            if (await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0 AND status='1'", nip) != 1) throw new InvalidOperationException("Petugas tidak valid.");
            var rekPeminjam = await RekPeminjamAsync(db, peminjam);
            var rekBayar = await RekBayarAsync(db, akunBayar);
            var no = await NomorAsync(db, tanggal);
            await db.ExecAsync("""
                INSERT INTO piutang_lainlain(nota_piutang,tgl_piutang,nip,kode_peminjam,kd_rek,nama_bayar,keterangan,tgltempo,nominal,sisapiutang,status)
                VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,'Belum Lunas')
                """, no, tanggal.Date, nip, peminjam, rekBayar, akunBayar, keterangan, tempo.Date, nominal, nominal);
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, $"PIUTANG PERUSAHAAN/LAIN-LAIN, OLEH {user.KodeLegacy}",
                [new(rekPeminjam, "Piutang", nominal, 0), new(rekBayar, akunBayar, 0, nominal)]);
            await db.CommitAsync();
            return no;
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public async Task HapusAsync(string nota)
    {
        Cek(IzinPinjam);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var p = await db.FirstAsync("SELECT nominal,sisapiutang,kd_rek FROM piutang_lainlain WHERE nota_piutang=@p0 FOR UPDATE", nota)
                ?? throw new InvalidOperationException("Pinjaman sudah tidak ada.");
            if (await db.CountAsync("SELECT COUNT(*) FROM bayar_piutang_lainlain WHERE nota_piutang=@p0", nota) > 0 || Math.Abs(p.D("nominal") - p.D("sisapiutang")) > 0.01)
                throw new InvalidOperationException("Pinjaman ini sudah dibayar sebagian/seluruhnya; batalkan pembayarannya dulu.");
            var asal = await JurnalAsalAsync(db, nota, "PIUTANG PERUSAHAAN/LAIN-LAIN%", p.S("kd_rek"), false, p.D("nominal"));
            await db.ExecAsync("DELETE FROM piutang_lainlain WHERE nota_piutang=@p0", nota);
            await BalikAsync(db, nota, $"PEMBATALAN PIUTANG LAIN-LAIN, OLEH {user.KodeLegacy}", asal);
            await db.CommitAsync();
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    /// <summary>Bayar satu atau banyak nota dalam satu transaksi.</summary>
    public async Task<int> BayarAsync(DateTime tanggal, string akunBayar, string keterangan, IReadOnlyList<BayarPinjamanBaris> baris)
    {
        Cek(IzinBayar);
        keterangan = keterangan.Trim();
        if (keterangan.Length == 0) keterangan = $"diverifikasi oleh {user.KodeLegacy}";
        if (keterangan.Length > 100) throw new ArgumentException("Keterangan maksimal 100 karakter.");
        if (baris.Count == 0) throw new ArgumentException("Belum ada nota yang dibayar.");
        if (baris.Any(b => !(b.Jumlah > 0))) throw new ArgumentException("Jumlah bayar harus lebih dari 0.");
        if (baris.Select(b => b.Nota).Distinct().Count() != baris.Count) throw new ArgumentException("Nota dobel dalam satu pembayaran.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var rekBayar = await RekBayarAsync(db, akunBayar);
            foreach (var b in baris)
            {
                var p = await db.FirstAsync("SELECT kode_peminjam,sisapiutang,tgl_piutang FROM piutang_lainlain WHERE nota_piutang=@p0 FOR UPDATE", b.Nota)
                    ?? throw new InvalidOperationException($"Nota {b.Nota} tidak ditemukan.");
                var sisa = p.D("sisapiutang");
                if (b.Jumlah > sisa + 0.01) throw new InvalidOperationException($"Pembayaran {b.Nota} melebihi sisa piutang.");
                var peminjam = p.S("kode_peminjam");
                if (await db.CountAsync("SELECT COUNT(*) FROM bayar_piutang_lainlain WHERE tgl_bayar=@p0 AND kode_peminjam=@p1 AND nota_piutang=@p2 AND kd_rek=@p3 AND nama_bayar=@p4",
                        tanggal.Date, peminjam, b.Nota, rekBayar, akunBayar) > 0)
                    throw new InvalidOperationException($"{b.Nota} sudah dibayar pada tanggal dan akun bayar ini; pakai akun atau tanggal lain, atau batalkan dulu.");
                var rekPeminjam = await RekPeminjamAsync(db, peminjam);
                await db.ExecAsync("INSERT INTO bayar_piutang_lainlain(tgl_bayar,kode_peminjam,besar_cicilan,keterangan,nota_piutang,kd_rek,nama_bayar) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6)",
                    tanggal.Date, peminjam, b.Jumlah, keterangan, b.Nota, rekBayar, akunBayar);
                var baru = sisa - b.Jumlah;
                await db.ExecAsync("UPDATE piutang_lainlain SET sisapiutang=@p0,status=@p1 WHERE nota_piutang=@p2", baru, baru <= 1 ? "Sudah Lunas" : "Belum Lunas", b.Nota);
                await JurnalPoster.PostAsync(db.Conn, db.Tx!, b.Nota, $"BAYAR PIUTANG PERUSAHAAN/LAIN-LAIN, OLEH {user.KodeLegacy}",
                    [new(rekPeminjam, "Piutang", 0, b.Jumlah), new(rekBayar, akunBayar, b.Jumlah, 0)]);
            }
            await db.CommitAsync();
            return baris.Count;
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public async Task BatalBayarAsync(DateTime tanggal, string nota, string rekBayar, string akunBayar)
    {
        Cek(IzinBayar);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var p = await db.FirstAsync("SELECT kode_peminjam FROM piutang_lainlain WHERE nota_piutang=@p0 FOR UPDATE", nota)
                ?? throw new InvalidOperationException("Pinjaman asal tidak ditemukan.");
            const string kunci = " WHERE tgl_bayar=@p0 AND kode_peminjam=@p1 AND nota_piutang=@p2 AND kd_rek=@p3 AND nama_bayar=@p4";
            object[] nilai = [tanggal.Date, p.S("kode_peminjam"), nota, rekBayar, akunBayar];
            var b = await db.FirstAsync("SELECT besar_cicilan FROM bayar_piutang_lainlain" + kunci + " FOR UPDATE", nilai)
                ?? throw new InvalidOperationException("Pembayaran sudah tidak ada.");
            var jumlah = b.D("besar_cicilan");
            var asal = await JurnalAsalAsync(db, nota, "BAYAR PIUTANG%", rekBayar, true, jumlah);
            await db.ExecAsync("DELETE FROM bayar_piutang_lainlain" + kunci, nilai);
            await db.ExecAsync("UPDATE piutang_lainlain SET sisapiutang=sisapiutang+@p0,status='Belum Lunas' WHERE nota_piutang=@p1", jumlah, nota);
            await BalikAsync(db, nota, $"PEMBATALAN BAYAR PIUTANG PERUSAHAAN/LAIN-LAIN, OLEH {user.KodeLegacy}", asal);
            await db.CommitAsync();
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public async Task<List<Row>> DaftarAsync(DateTime dari, DateTime sampai, string? cari)
    {
        Cek(IzinPinjam);
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT h.nota_piutang,h.tgl_piutang,h.tgltempo,m.nama_peminjam,p.nama AS petugas,h.nominal,h.sisapiutang,h.status,h.nama_bayar,h.keterangan
            FROM piutang_lainlain h LEFT JOIN peminjampiutang m ON m.kode_peminjam=h.kode_peminjam LEFT JOIN petugas p ON p.nip=h.nip
            WHERE h.tgl_piutang BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.nota_piutang,m.nama_peminjam,p.nama,h.nama_bayar,h.status,h.keterangan) LIKE @p2
            ORDER BY h.tgl_piutang DESC,h.nota_piutang DESC LIMIT 2000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }

    public async Task<List<Row>> BelumLunasAsync(string? cari)
    {
        Cek(IzinBelumLunas, IzinBayar);
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT h.nota_piutang,h.tgl_piutang,h.tgltempo,m.nama_peminjam,h.nominal,h.sisapiutang,h.keterangan
            FROM piutang_lainlain h LEFT JOIN peminjampiutang m ON m.kode_peminjam=h.kode_peminjam
            WHERE h.status='Belum Lunas' AND CONCAT_WS(' ',h.nota_piutang,h.tgl_piutang,h.tgltempo,h.kode_peminjam,m.nama_peminjam) LIKE @p0
            ORDER BY h.tgl_piutang,h.nota_piutang LIMIT 2000
            """, "%" + (cari ?? "").Trim() + "%");
    }

    public async Task<List<Row>> DaftarBayarAsync(DateTime dari, DateTime sampai, string? cari)
    {
        Cek(IzinBayar);
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT b.tgl_bayar,b.nota_piutang,m.nama_peminjam,b.besar_cicilan,b.nama_bayar,b.kd_rek,b.keterangan
            FROM bayar_piutang_lainlain b LEFT JOIN peminjampiutang m ON m.kode_peminjam=b.kode_peminjam
            WHERE b.tgl_bayar BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',b.nota_piutang,m.nama_peminjam,b.nama_bayar,b.keterangan) LIKE @p2
            ORDER BY b.tgl_bayar DESC,b.nota_piutang DESC LIMIT 2000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }

    private static async Task<string> RekPeminjamAsync(Db db, string kode)
    {
        var rek = await db.StrAsync("SELECT kd_rek FROM peminjampiutang WHERE kode_peminjam=@p0", kode);
        return string.IsNullOrEmpty(rek) ? throw new InvalidOperationException("Rekening peminjam belum diatur di master Peminjam Piutang.") : rek;
    }

    private static async Task<string> RekBayarAsync(Db db, string akun)
    {
        var rek = await db.StrAsync("SELECT kd_rek FROM akun_bayar WHERE nama_bayar=@p0", akun);
        return string.IsNullOrEmpty(rek) ? throw new InvalidOperationException("Akun bayar belum dipilih atau belum punya rekening.") : rek;
    }

    private static async Task<List<Row>> JurnalAsalAsync(Db db, string nota, string pola, string rek, bool debet, double nilai)
    {
        var no = await db.StrAsync($"""
            SELECT j.no_jurnal FROM jurnal j JOIN detailjurnal d ON d.no_jurnal=j.no_jurnal
            WHERE j.no_bukti=@p0 AND j.keterangan LIKE @p1 AND d.kd_rek=@p2 AND ABS(d.{(debet ? "debet" : "kredit")}-@p3)<0.01
            ORDER BY j.tgl_jurnal DESC,j.jam_jurnal DESC,j.no_jurnal DESC LIMIT 1
            """, nota, pola, rek, nilai);
        var asal = string.IsNullOrEmpty(no) ? [] : await db.QueryAsync("SELECT kd_rek,debet,kredit FROM detailjurnal WHERE no_jurnal=@p0 FOR UPDATE", no);
        if (asal.Count == 0 || Math.Abs(asal.Sum(x => x.D("debet")) - nilai) > 0.01 || Math.Abs(asal.Sum(x => x.D("kredit")) - nilai) > 0.01)
            throw new InvalidOperationException("Jurnal asal tidak cocok; batalkan lewat Khanza setelah rekonsiliasi.");
        return asal;
    }

    private Task BalikAsync(Db db, string nota, string keterangan, List<Row> asal) => JurnalPoster.PostAsync(db.Conn, db.Tx!, nota, keterangan,
        asal.Select(x => new JurnalLine(x.S("kd_rek"), "Pembalik", x.D("kredit"), x.D("debet"))));

    private void Cek(params string[] izin)
    {
        if (!izin.Any(user.HasPermission)) throw new InvalidOperationException($"Akun tidak memiliki hak {izin[0]}.");
    }
}
