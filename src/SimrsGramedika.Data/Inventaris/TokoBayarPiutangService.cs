using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

/// <summary>Satu nota piutang yang masih terbuka: Sisa = sisapiutang awal dikurangi cicilan yang sudah dibayar.</summary>
public sealed record TokoPiutangTerbuka(string Nota, DateTime Tanggal, DateTime Tempo, double Awal, double Dibayar)
{
    public double Sisa => Awal - Dibayar;
}

public sealed record TokoBayarPiutangInput(DateTime Tanggal, string NoMember, string Nota, double Cicilan, string Keterangan, string NamaAkunBayar);

/// <summary>
/// Bayar piutang toko (legacy TokoBayarPiutang): cicilan per nota di toko_bayar_piutang, dijurnal debit akun bayar dan kredit Piutang_Toko.
/// Satu transaksi. Beda dari Khanza (lebih akurat): cicilan tidak boleh melebihi sisa nota, nota harus milik member itu, dan pembayaran kedua
/// pada hari, nota, dan akun yang sama ditolak dengan pesan jelas (kunci utama tabel; Java hanya gagal diam-diam).
/// </summary>
public class TokoBayarPiutangService(DatabaseSettings settings)
{
    public async Task<(List<(string Kode, string Nama)> Member, List<string> AkunBayar)> ReferensiAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        var mem = (await db.QueryAsync("SELECT no_member,nama FROM tokomember ORDER BY nama")).Select(r => (r.S("no_member"), r.S("nama"))).ToList();
        var akun = (await db.QueryAsync("SELECT nama_bayar FROM akun_bayar ORDER BY nama_bayar")).Select(r => r.S("nama_bayar")).ToList();
        return (mem, akun);
    }

    /// <summary>Semua nota piutang member beserta cicilannya; yang sudah lunas ikut tampil (Sisa 0).</summary>
    public async Task<List<TokoPiutangTerbuka>> PiutangMemberAsync(string noMember)
    {
        await using var db = await Db.OpenAsync(settings);
        var rows = await db.QueryAsync("""
            SELECT p.nota_piutang, p.tgl_piutang, p.tgltempo, p.sisapiutang,
                   (SELECT IFNULL(SUM(b.besar_cicilan),0) FROM toko_bayar_piutang b WHERE b.nota_piutang=p.nota_piutang) AS dibayar
            FROM tokopiutang p WHERE p.no_member=@p0 ORDER BY p.tgl_piutang, p.nota_piutang
            """, noMember);
        return rows.Select(r => new TokoPiutangTerbuka(r.S("nota_piutang"), Convert.ToDateTime(r["tgl_piutang"]), Convert.ToDateTime(r["tgltempo"]),
            Convert.ToDouble(r["sisapiutang"] ?? 0d), Convert.ToDouble(r["dibayar"] ?? 0d))).ToList();
    }

    public async Task SimpanAsync(TokoBayarPiutangInput x, string petugas)
    {
        if (string.IsNullOrWhiteSpace(x.NoMember)) throw new ArgumentException("Member wajib diisi.");
        if (string.IsNullOrWhiteSpace(x.Nota)) throw new ArgumentException("No. nota piutang wajib diisi.");
        if (x.Cicilan <= 0) throw new ArgumentException("Besar cicilan harus lebih dari 0.");
        if (string.IsNullOrWhiteSpace(x.Keterangan)) throw new ArgumentException("Keterangan wajib diisi.");
        if (string.IsNullOrWhiteSpace(x.NamaAkunBayar)) throw new ArgumentException("Akun bayar wajib diisi.");
        var ket = x.Keterangan.Trim();
        if (ket.Length > 100) ket = ket[..100];

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var akunBayar = await db.StrAsync("SELECT kd_rek FROM akun_bayar WHERE nama_bayar=@p0", x.NamaAkunBayar);
            if (string.IsNullOrEmpty(akunBayar)) throw new InvalidOperationException($"Akun bayar {x.NamaAkunBayar} belum punya rekening.");
            var nota = await db.FirstAsync("SELECT no_member, sisapiutang FROM tokopiutang WHERE nota_piutang=@p0 FOR UPDATE", x.Nota)
                ?? throw new InvalidOperationException($"Nota piutang {x.Nota} tidak ditemukan.");
            if (nota.S("no_member") != x.NoMember) throw new InvalidOperationException($"Nota {x.Nota} bukan milik member {x.NoMember}.");
            var dibayar = Convert.ToDouble(await db.ScalarAsync("SELECT IFNULL(SUM(besar_cicilan),0) FROM toko_bayar_piutang WHERE nota_piutang=@p0", x.Nota) ?? 0d);
            var sisa = Convert.ToDouble(nota["sisapiutang"] ?? 0d) - dibayar;
            if (x.Cicilan > sisa) throw new InvalidOperationException($"Cicilan melebihi sisa piutang nota {x.Nota} (sisa {sisa:0.##}).");

            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
            var kontra = akun.GetValueOrDefault("Piutang_Toko", "");
            if (await db.CountAsync("""
                SELECT COUNT(*) FROM toko_bayar_piutang WHERE tgl_bayar=@p0 AND no_member=@p1 AND nota_piutang=@p2 AND kd_rek=@p3 AND kd_rek_kontra=@p4
                """, x.Tanggal.Date, x.NoMember, x.Nota, akunBayar, kontra) > 0)
                throw new InvalidOperationException("Pembayaran untuk nota, tanggal, dan akun bayar yang sama sudah ada. Pakai tanggal atau akun bayar lain.");
            await db.ExecAsync("INSERT INTO toko_bayar_piutang(tgl_bayar,no_member,besar_cicilan,catatan,nota_piutang,kd_rek,kd_rek_kontra) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6)",
                x.Tanggal.Date, x.NoMember, x.Cicilan, ket, x.Nota, akunBayar, kontra);
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, x.Nota, "BAYAR PIUTANG TOKO, OLEH " + petugas,
            [
                new(kontra, "BAYAR PIUTANG TOKO", 0, x.Cicilan),
                new(akunBayar, x.NamaAkunBayar, x.Cicilan, 0),
            ]);
            await db.CommitAsync();
        }
        catch
        {
            await db.DisposeTxAsync();
            throw;
        }
    }

    public async Task<List<Row>> DaftarAsync(DateTime dari, DateTime sampai, string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT b.tgl_bayar,b.nota_piutang,m.nama AS member,b.besar_cicilan,b.catatan,r.nm_rek AS akun_bayar,b.no_member,b.kd_rek,b.kd_rek_kontra
            FROM toko_bayar_piutang b LEFT JOIN tokomember m ON m.no_member=b.no_member LEFT JOIN rekening r ON r.kd_rek=b.kd_rek
            WHERE b.tgl_bayar BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',b.nota_piutang,m.nama,b.catatan) LIKE @p2
            ORDER BY b.tgl_bayar DESC,b.nota_piutang LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }
}
