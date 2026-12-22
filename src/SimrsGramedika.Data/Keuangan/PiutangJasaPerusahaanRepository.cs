using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Keuangan;

public sealed record PiutangJasaBaris(string KodeKategori, double Jumlah, double Harga, double PersenDiskon);
public sealed record BayarPiutangJasaBaris(DateTime Tanggal, string KodePerusahaan, string NoPiutang, string KdRek, string NamaBayar, double Besar);

/// <summary>
/// Piutang Jasa Perusahaan dan pembayarannya, mengikuti <c>KeuanganPiutangJasaPerusahaan.java</c> dan
/// <c>KeuanganBayarPiutangJasaPerusahaan.java</c>. Piutang baru: debit Piutang_Jasa_Perusahaan, kredit
/// Pendapatan_Piutang_Jasa_Perusahaan (set_akun2). Bayar: debit akun bayar, kredit piutang. Total tagihan mengikuti Java:
/// subtotal + jasa manajemen + DPP lain + PPN + PPh (PPh ditambahkan, bukan dipotong).
/// </summary>
public sealed class PiutangJasaPerusahaanRepository(DatabaseSettings settings)
{
    public const string PiutangKey = "btnPiutangJasaPerusahaan";
    public const string BayarKey = "btnBayarPiutangJasaPerusahaan";
    private const string PermPiutang = "piutang_jasa_perusahaan", PermBayar = "bayar_piutang_jasa_perusahaan";

    private static void Izin(AuthenticatedUser user, string perm)
    {
        if (!user.HasPermission(perm)) throw new InvalidOperationException("Akun tidak memiliki hak untuk menu ini.");
    }

    public async Task<List<(string Kode, string Nama)>> PetugasAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama")).Select(r => (r.S("nip"), r.S("nama"))).ToList();
    }

    public async Task<List<(string Kode, string Nama)>> PerusahaanAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT kode_perusahaan,nama_perusahaan FROM perusahaan_pasien ORDER BY nama_perusahaan")).Select(r => (r.S("kode_perusahaan"), r.S("nama_perusahaan"))).ToList();
    }

    public async Task<List<(string Kode, string Nama)>> KategoriAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT kode_kategori,nama_kategori FROM kategori_piutang_jasa_perusahaan ORDER BY nama_kategori")).Select(r => (r.S("kode_kategori"), r.S("nama_kategori"))).ToList();
    }

    public async Task<List<string>> AkunBayarAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT nama_bayar FROM akun_bayar WHERE COALESCE(kd_rek,'')<>'' ORDER BY nama_bayar")).Select(r => r.S("nama_bayar")).ToList();
    }

    public async Task<List<Row>> DaftarAsync(AuthenticatedUser user, DateTime dari, DateTime sampai, string? cari, bool belumLunas)
    {
        Izin(user, PermPiutang);
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT h.no_piutang,h.tgl_piutang,h.jatuh_tempo,c.nama_perusahaan,h.kode_perusahaan,h.keterangan,h.grand_total,h.jasa_menejemen,h.ppn,h.pph,h.totalpiutang,h.sisapiutang,h.status
            FROM piutang_jasa_perusahaan h LEFT JOIN perusahaan_pasien c ON c.kode_perusahaan=h.kode_perusahaan
            WHERE h.tgl_piutang BETWEEN @p0 AND @p1 {(belumLunas ? "AND h.status='Belum Lunas'" : "")}
              AND (@p2='' OR CONCAT_WS(' ',h.no_piutang,c.nama_perusahaan,h.status,h.keterangan) LIKE CONCAT('%',@p2,'%'))
            ORDER BY h.tgl_piutang DESC,h.no_piutang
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
        var maks = await db.CountAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_piutang,3),SIGNED)),0) FROM piutang_jasa_perusahaan WHERE tgl_piutang=@p0{(kunci ? " FOR UPDATE" : "")}", tanggal.Date);
        if (maks >= 999) throw new InvalidOperationException("Nomor piutang untuk tanggal ini sudah penuh.");
        return $"PJP{tanggal:yyyyMMdd}{maks + 1:000}";
    }

    /// <summary>Hitung total per baris dan header seperti Java (pembulatan Math.round pada diskon, jasa manajemen, PPN, PPh).</summary>
    public static (List<(PiutangJasaBaris Baris, double Subtotal, double BesarDiskon, double Total)> Baris, double Grand, double Manajemen, double Ppn, double Pph, double TotalTagihan)
        Hitung(IEnumerable<PiutangJasaBaris> baris, double persenManajemen, double dppLain, double persenPpn, double persenPph)
    {
        var hasil = baris.Select(b =>
        {
            var sub = b.Jumlah * b.Harga;
            var diskon = Math.Round(sub * b.PersenDiskon / 100, MidpointRounding.AwayFromZero);
            return (b, sub, diskon, sub - diskon);
        }).ToList();
        var grand = hasil.Sum(h => h.Item4);
        var man = Math.Round(persenManajemen / 100 * grand, MidpointRounding.AwayFromZero);
        var ppn = Math.Round(persenPpn / 100 * grand, MidpointRounding.AwayFromZero);
        var pph = Math.Round(persenPph / 100 * grand, MidpointRounding.AwayFromZero);
        return (hasil, grand, man, ppn, pph, grand + man + dppLain + ppn + pph);
    }

    public async Task<string> SimpanAsync(AuthenticatedUser user, DateTime tanggal, DateTime jatuhTempo, string nip, string kodePerusahaan, string keterangan,
        IReadOnlyList<PiutangJasaBaris> baris, double persenManajemen, double dppLain, double persenPpn, double persenPph)
    {
        Izin(user, PermPiutang);
        keterangan = (keterangan ?? "").Trim();
        if (string.IsNullOrWhiteSpace(nip)) throw new ArgumentException("Pilih petugas.");
        if (string.IsNullOrWhiteSpace(kodePerusahaan)) throw new ArgumentException("Pilih instansi/perusahaan.");
        if (keterangan.Length == 0) throw new ArgumentException("Keterangan wajib diisi.");
        if (keterangan.Length > 100) throw new ArgumentException("Keterangan maksimal 100 karakter.");
        if (jatuhTempo.Date < tanggal.Date) throw new ArgumentException("Jatuh tempo tidak boleh sebelum tanggal piutang.");
        var isi = baris.Where(b => b.Jumlah > 0).ToList();
        if (isi.Count == 0) throw new ArgumentException("Masukkan minimal satu kategori dengan jumlah lebih dari nol.");
        if (isi.Select(b => b.KodeKategori).Distinct().Count() != isi.Count) throw new ArgumentException("Kategori dobel pada rincian.");
        if (isi.Any(b => !double.IsFinite(b.Jumlah) || !double.IsFinite(b.Harga) || b.Harga < 0 || b.PersenDiskon < 0 || b.PersenDiskon > 100))
            throw new ArgumentException("Harga atau diskon tidak valid.");
        if (new[] { persenManajemen, dppLain, persenPpn, persenPph }.Any(v => !double.IsFinite(v) || v < 0)) throw new ArgumentException("Persen/DPP tidak valid.");
        var h = Hitung(isi, persenManajemen, dppLain, persenPpn, persenPph);
        if (h.Grand <= 0) throw new ArgumentException("Total piutang harus lebih dari nol.");

        await using var db = await Db.OpenAsync(settings);
        var nomor = "";
        await db.WithNamedLockAsync($"simrs.piutangjasa.{db.Conn.Database}", "Piutang sedang disimpan oleh pengguna lain.", async () =>
        {
            await db.BeginAsync();
            if (await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0", nip) == 0) throw new ArgumentException("Petugas tidak ditemukan.");
            var perusahaan = await db.FirstAsync("SELECT nama_perusahaan FROM perusahaan_pasien WHERE kode_perusahaan=@p0", kodePerusahaan)
                ?? throw new ArgumentException("Perusahaan tidak ditemukan.");
            foreach (var b in isi)
                if (await db.CountAsync("SELECT COUNT(*) FROM kategori_piutang_jasa_perusahaan WHERE kode_kategori=@p0", b.KodeKategori) == 0)
                    throw new ArgumentException($"Kategori {b.KodeKategori} tidak ditemukan.");
            var akun = await db.FirstAsync("SELECT Piutang_Jasa_Perusahaan AS piutang,Pendapatan_Piutang_Jasa_Perusahaan AS pendapatan FROM set_akun2 LIMIT 1");
            var rekPiutang = akun?.S("piutang") ?? ""; var rekPendapatan = akun?.S("pendapatan") ?? "";
            if (rekPiutang.Length == 0 || rekPendapatan.Length == 0) throw new InvalidOperationException("Rekening piutang jasa perusahaan belum diatur pada set_akun2.");
            nomor = await NomorAsync(db, tanggal, true);
            await db.ExecAsync("""
                INSERT INTO piutang_jasa_perusahaan(no_piutang,tgl_piutang,jatuh_tempo,nip,kode_perusahaan,keterangan,grand_total,persen_jasa_menejemen,jasa_menejemen,dpp_lain,persen_ppn,ppn,persen_pph,pph,totalpiutang,sisapiutang,status)
                VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p14,'Belum Lunas')
                """, nomor, tanggal.Date, jatuhTempo.Date, nip, kodePerusahaan, keterangan, h.Grand, persenManajemen, h.Manajemen, dppLain, persenPpn, h.Ppn, persenPph, h.Pph, h.TotalTagihan);
            foreach (var (b, sub, diskon, total) in h.Baris)
                await db.ExecAsync("INSERT INTO detail_piutang_jasa_perusahaan(no_piutang,kode_kategori,jml,harga,subtotal,diskon,besar_diskon,total) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)",
                    nomor, b.KodeKategori, b.Jumlah, b.Harga, sub, b.PersenDiskon, diskon, total);
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, nomor, $"PIUTANG JASA PERUSAHAAN {perusahaan.S("nama_perusahaan").ToUpperInvariant()}, OLEH {user.KodeLegacy}",
                [new JurnalLine(rekPiutang, "PIUTANG JASA PERUSAHAAN", h.TotalTagihan, 0), new JurnalLine(rekPendapatan, "PENDAPATAN PIUTANG JASA PERUSAHAAN", 0, h.TotalTagihan)]);
            await db.CommitAsync();
        });
        return nomor;
    }

    /// <summary>Hapus piutang yang belum dicicil sama sekali, dengan jurnal balik.</summary>
    public async Task HapusAsync(AuthenticatedUser user, string noPiutang)
    {
        Izin(user, PermPiutang);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var h = await db.FirstAsync("SELECT status,totalpiutang,sisapiutang FROM piutang_jasa_perusahaan WHERE no_piutang=@p0 FOR UPDATE", noPiutang)
            ?? throw new InvalidOperationException("Piutang tidak ditemukan. Muat ulang daftar.");
        // Khanza hanya menolak yang sudah lunas; yang sudah dicicil juga ditolak supaya jurnal cicilan tidak yatim.
        if (h.S("status") != "Belum Lunas" || Math.Abs(h.D("totalpiutang") - h.D("sisapiutang")) > 0.005
            || await db.CountAsync("SELECT COUNT(*) FROM bayar_piutang_jasa_perusahaan WHERE no_piutang=@p0", noPiutang) > 0)
            throw new InvalidOperationException("Piutang sudah dibayar sebagian atau lunas; batalkan pembayarannya dulu.");
        await JurnalPoster.BalikAsync(db, noPiutang, $"PEMBATALAN PIUTANG JASA PERUSAHAAN {noPiutang}, OLEH {user.KodeLegacy}");
        await db.ExecAsync("DELETE FROM detail_piutang_jasa_perusahaan WHERE no_piutang=@p0", noPiutang);
        await db.ExecAsync("DELETE FROM piutang_jasa_perusahaan WHERE no_piutang=@p0", noPiutang);
        await db.CommitAsync();
    }

    public async Task<List<Row>> DaftarBayarAsync(AuthenticatedUser user, DateTime dari, DateTime sampai, string? cari)
    {
        Izin(user, PermBayar);
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT b.tgl_bayar,b.kode_perusahaan,c.nama_perusahaan,b.besar_cicilan,b.keterangan,b.no_piutang,b.kd_rek,b.nama_bayar
            FROM bayar_piutang_jasa_perusahaan b LEFT JOIN perusahaan_pasien c ON c.kode_perusahaan=b.kode_perusahaan
            WHERE b.tgl_bayar BETWEEN @p0 AND @p1
              AND (@p2='' OR CONCAT_WS(' ',b.no_piutang,c.nama_perusahaan,b.nama_bayar,b.keterangan) LIKE CONCAT('%',@p2,'%'))
            ORDER BY b.tgl_bayar DESC,b.no_piutang
            LIMIT 3000
            """, dari.Date, sampai.Date, (cari ?? "").Trim());
    }

    private static async Task<string> RekPiutangAsync(Db db)
    {
        var rek = (await db.FirstAsync("SELECT Piutang_Jasa_Perusahaan AS kd FROM set_akun2 LIMIT 1"))?.S("kd") ?? "";
        if (rek.Length == 0) throw new InvalidOperationException("Rekening Piutang_Jasa_Perusahaan belum diatur pada set_akun2.");
        return rek;
    }

    public async Task BayarAsync(AuthenticatedUser user, DateTime tanggal, string noPiutang, double cicilan, string keterangan, string namaBayar)
    {
        Izin(user, PermBayar);
        noPiutang = (noPiutang ?? "").Trim(); keterangan = (keterangan ?? "").Trim();
        if (noPiutang.Length == 0) throw new ArgumentException("Pilih piutang.");
        if (keterangan.Length == 0) throw new ArgumentException("Keterangan wajib diisi.");
        if (keterangan.Length > 100) throw new ArgumentException("Keterangan maksimal 100 karakter.");
        if (string.IsNullOrWhiteSpace(namaBayar)) throw new ArgumentException("Pilih akun bayar.");
        if (!double.IsFinite(cicilan) || cicilan <= 0) throw new ArgumentException("Besar cicilan harus lebih dari nol.");
        cicilan = Math.Round(cicilan, 2);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var p = await db.FirstAsync("SELECT kode_perusahaan,sisapiutang,status FROM piutang_jasa_perusahaan WHERE no_piutang=@p0 FOR UPDATE", noPiutang)
            ?? throw new InvalidOperationException("Piutang tidak ditemukan.");
        var sisa = Math.Round(p.D("sisapiutang") - cicilan, 2);
        if (p.S("status") == "Sudah Lunas" || sisa < 0) throw new ArgumentException($"Cicilan melebihi sisa piutang ({p.D("sisapiutang"):N0}).");
        var rekBayar = (await db.FirstAsync("SELECT kd_rek FROM akun_bayar WHERE nama_bayar=@p0", namaBayar))?.S("kd_rek") ?? "";
        if (rekBayar.Length == 0) throw new InvalidOperationException("Akun bayar tidak punya rekening. Hubungi administrator.");
        var rekPiutang = await RekPiutangAsync(db);
        if (await db.CountAsync("SELECT COUNT(*) FROM bayar_piutang_jasa_perusahaan WHERE tgl_bayar=@p0 AND kode_perusahaan=@p1 AND no_piutang=@p2 AND kd_rek=@p3 AND nama_bayar=@p4",
                tanggal.Date, p.S("kode_perusahaan"), noPiutang, rekBayar, namaBayar) > 0)
            throw new InvalidOperationException("Pembayaran dengan tanggal dan akun bayar yang sama untuk piutang ini sudah ada.");
        await db.ExecAsync("INSERT INTO bayar_piutang_jasa_perusahaan(tgl_bayar,kode_perusahaan,besar_cicilan,keterangan,no_piutang,kd_rek,nama_bayar) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6)",
            tanggal.Date, p.S("kode_perusahaan"), cicilan, keterangan, noPiutang, rekBayar, namaBayar);
        await db.ExecAsync("UPDATE piutang_jasa_perusahaan SET sisapiutang=@p1,status=@p2 WHERE no_piutang=@p0", noPiutang, sisa, sisa <= 1 ? "Sudah Lunas" : "Belum Lunas");
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, noPiutang, $"BAYAR PIUTANG JASA PERUSAHAAN, OLEH {user.KodeLegacy}",
            [new JurnalLine(rekBayar, namaBayar, cicilan, 0), new JurnalLine(rekPiutang, "PIUTANG JASA PERUSAHAAN", 0, cicilan)]);
        await db.CommitAsync();
    }

    public async Task BatalBayarAsync(AuthenticatedUser user, BayarPiutangJasaBaris b)
    {
        Izin(user, PermBayar);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.FirstAsync("SELECT sisapiutang FROM piutang_jasa_perusahaan WHERE no_piutang=@p0 FOR UPDATE", b.NoPiutang) is null)
            throw new InvalidOperationException("Piutang tidak ditemukan.");
        var rekPiutang = await RekPiutangAsync(db);
        if (await db.ExecAsync("DELETE FROM bayar_piutang_jasa_perusahaan WHERE tgl_bayar=@p0 AND kode_perusahaan=@p1 AND no_piutang=@p2 AND kd_rek=@p3 AND nama_bayar=@p4 AND besar_cicilan=@p5",
                b.Tanggal.Date, b.KodePerusahaan, b.NoPiutang, b.KdRek, b.NamaBayar, b.Besar) != 1)
            throw new InvalidOperationException("Pembayaran berubah atau tidak ditemukan. Muat ulang daftar.");
        await db.ExecAsync("UPDATE piutang_jasa_perusahaan SET sisapiutang=sisapiutang+@p1,status='Belum Lunas' WHERE no_piutang=@p0", b.NoPiutang, b.Besar);
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, b.NoPiutang, $"PEMBATALAN BAYAR PIUTANG JASA PERUSAHAAN, OLEH {user.KodeLegacy}",
            [new JurnalLine(rekPiutang, "PIUTANG JASA PERUSAHAAN", b.Besar, 0), new JurnalLine(b.KdRek, b.NamaBayar, 0, b.Besar)]);
        await db.CommitAsync();
    }
}
