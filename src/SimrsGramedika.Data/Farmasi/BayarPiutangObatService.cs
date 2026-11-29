using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Farmasi;

/// <summary>Pembayaran piutang obat menggunakan tabel bayar_piutang dan rekening Khanza.</summary>
public sealed class BayarPiutangObatService(DatabaseSettings settings, AuthenticatedUser user)
{
    public async Task BatalkanAsync(string nota, CicilanPiutang pembayaran)
    {
        if (!user.HasPermission(PiutangPasienService.Izin)) throw new InvalidOperationException("Akun tidak memiliki hak Bayar Piutang.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var header = await db.FirstAsync("SELECT no_rkm_medis FROM piutang WHERE nota_piutang=@p0 FOR UPDATE", nota)
            ?? throw new InvalidOperationException("Nota piutang tidak ditemukan.");
        if (await db.CountAsync("SELECT COUNT(*) FROM piutang_pasien WHERE no_rawat=@p0", nota) != 0)
            throw new InvalidOperationException("Nomor ini juga dipakai piutang pasien; periksa di Keuangan sebelum membatalkan.");
        if (header.S("no_rkm_medis") != pembayaran.NoRekamMedis)
            throw new InvalidOperationException("Pasien pembayaran tidak sesuai nota. Muat ulang riwayat.");
        const string kunci = "tgl_bayar=@p0 AND no_rkm_medis=@p1 AND no_rawat=@p2 AND kd_rek=@p3 AND kd_rek_kontra=@p4";
        object?[] args = [pembayaran.Tanggal.Date, pembayaran.NoRekamMedis, nota, pembayaran.RekeningBayar, pembayaran.RekeningPiutang];
        var row = await db.FirstAsync($"SELECT * FROM bayar_piutang WHERE {kunci} FOR UPDATE", args);
        static decimal Uang(Row r, string kolom) => decimal.Round((decimal)r.D(kolom), 4, MidpointRounding.AwayFromZero);
        if (row is null || Uang(row, "besar_cicilan") != pembayaran.Cicilan || Uang(row, "diskon_piutang") != pembayaran.Diskon
            || Uang(row, "tidak_terbayar") != pembayaran.TidakTerbayar || row.S("kd_rek_diskon_piutang") != pembayaran.RekeningDiskon
            || row.S("kd_rek_tidak_terbayar") != pembayaran.RekeningTidakTerbayar || row.S("catatan") != pembayaran.Catatan)
            throw new InvalidOperationException("Pembayaran sudah berubah atau dihapus. Muat ulang riwayat.");
        await db.ExecAsync($"DELETE FROM bayar_piutang WHERE {kunci}", args);
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, nota, $"PEMBATALAN BAYAR PIUTANG, OLEH {user.KodeLegacy}",
        [
            new(pembayaran.RekeningPiutang, "BAYAR PIUTANG", (double)pembayaran.Total, 0),
            new(pembayaran.RekeningBayar, "Kontra Akun", 0, (double)pembayaran.Cicilan),
            new(pembayaran.RekeningDiskon, "Diskon Piutang", 0, (double)pembayaran.Diskon),
            new(pembayaran.RekeningTidakTerbayar, "Piutang Tidak Terbayar", 0, (double)pembayaran.TidakTerbayar),
        ]);
        await db.CommitAsync();
    }

    public async Task BayarAsync(string nota, decimal sisaDilihat, string akunBayar, decimal cicilan,
        decimal diskon, decimal tidakTerbayar, string catatan)
    {
        if (!user.HasPermission(PiutangPasienService.Izin)) throw new InvalidOperationException("Akun tidak memiliki hak Bayar Piutang.");
        catatan = catatan.Trim();
        if (nota.Length is 0 or > 17) throw new ArgumentException("Nomor nota harus berisi maksimal 17 karakter sesuai kolom pembayaran Khanza.");
        if (catatan.Length is 0 or > 100) throw new ArgumentException("Isi keterangan pembayaran, maksimal 100 karakter.");
        if (cicilan <= 0 || diskon < 0 || tidakTerbayar < 0) throw new ArgumentException("Cicilan harus positif; diskon dan tidak terbayar tidak boleh negatif.");
        if (new[] { cicilan, diskon, tidakTerbayar }.Any(n => n != decimal.Round(n, 4))) throw new ArgumentException("Jumlah maksimal empat angka desimal.");
        var jumlah = cicilan + diskon + tidakTerbayar;
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        // Kunci header sebelum membaca riwayat agar dua pembayaran Gramedika tidak melampaui sisa yang sama.
        var header = await db.FirstAsync("SELECT no_rkm_medis,sisapiutang FROM piutang WHERE nota_piutang=@p0 FOR UPDATE", nota)
            ?? throw new InvalidOperationException("Nota piutang tidak ditemukan.");
        if (await db.CountAsync("SELECT COUNT(*) FROM piutang_pasien WHERE no_rawat=@p0", nota) != 0)
            throw new InvalidOperationException("Nomor ini juga dipakai piutang pasien; periksa di Keuangan sebelum membayar.");
        var sudah = await db.FirstAsync("SELECT COALESCE(SUM(besar_cicilan+diskon_piutang+tidak_terbayar),0) jumlah FROM bayar_piutang WHERE no_rawat=@p0", nota);
        var sisa = decimal.Round((decimal)header.D("sisapiutang") - (decimal)sudah!.D("jumlah"), 4, MidpointRounding.AwayFromZero);
        if (sisa != sisaDilihat) throw new InvalidOperationException("Sisa piutang berubah. Muat ulang daftar sebelum membayar.");
        if (jumlah > sisa) throw new ArgumentException("Pembayaran melebihi sisa piutang.");
        var rekeningBayar = await db.StrAsync("SELECT kd_rek FROM akun_bayar WHERE nama_bayar=@p0", akunBayar);
        var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
        var rekeningPiutang = akun.GetValueOrDefault("Piutang_Obat", "");
        var rekeningDiskon = akun.GetValueOrDefault("Diskon_Piutang", "");
        var rekeningHapus = akun.GetValueOrDefault("Piutang_Tidak_Terbayar", "");
        if (new[] { rekeningBayar, rekeningPiutang, rekeningDiskon, rekeningHapus }.Any(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("Rekening bayar, piutang obat, diskon, atau tidak terbayar belum diatur.");
        try
        {
            await db.ExecAsync("""
                INSERT INTO bayar_piutang(tgl_bayar,no_rkm_medis,besar_cicilan,catatan,no_rawat,kd_rek,kd_rek_kontra,
                    diskon_piutang,kd_rek_diskon_piutang,tidak_terbayar,kd_rek_tidak_terbayar)
                VALUES(CURRENT_DATE,@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9)
                """, header.S("no_rkm_medis"), cicilan, catatan, nota, rekeningBayar, rekeningPiutang,
                diskon, rekeningDiskon, tidakTerbayar, rekeningHapus);
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new InvalidOperationException("Sudah ada pembayaran hari ini dengan rekening bayar dan piutang yang sama.", ex);
        }
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, nota, $"BAYAR PIUTANG, OLEH {user.KodeLegacy}",
        [
            new(rekeningPiutang, "BAYAR PIUTANG", 0, (double)jumlah),
            new(rekeningBayar, akunBayar, (double)cicilan, 0),
            new(rekeningDiskon, "Diskon Piutang", (double)diskon, 0),
            new(rekeningHapus, "Piutang Tidak Terbayar", (double)tidakTerbayar, 0),
        ]);
        await db.CommitAsync();
    }
}
