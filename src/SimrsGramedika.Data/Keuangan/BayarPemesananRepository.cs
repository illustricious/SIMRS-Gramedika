using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Keuangan;

/// <summary>Satu jenis pembayaran hutang pesanan (Obat &amp; BHP, Non Medis, Aset, Dapur) pada menu K.</summary>
public sealed record BayarPemesananJenis(string Tile, string Label, string Permission, string Order, string Supplier,
    string Pay, string AkunTable, string AkunColumn, string Uraian);

public sealed record BayarPemesananBaris(DateTime Tanggal, string NoFaktur, string Nip, double Besar, string Keterangan,
    string NamaBayar, string NoBukti);

/// <summary>
/// Bayar Pesan/Pelunasan Hutang, mengikuti <c>keuangan/KeuanganBayarPemesanan*.java</c>: pembayaran faktur pesanan
/// dijurnal debit rekening hutang usaha (dari set_akun/set_akun2) dan kredit rekening akun bayar hutang.
/// Pembayaran Host-to-Host Bank Mandiri tidak didukung dan tetap lewat Khanza.
/// </summary>
public sealed class BayarPemesananRepository(DatabaseSettings settings)
{
    public const string ObatKey = "btnbayar_pemesanan";
    public const string NonMedisKey = "btnBayarPesanNonMedis";
    public const string AsetKey = "btnBayarPemesananInventaris";
    public const string DapurKey = "btnBayarPesanDapur";

    public static readonly IReadOnlyList<BayarPemesananJenis> Semua =
    [
        new(ObatKey, "Obat/BHP", "bayar_pemesanan_obat", "pemesanan", "datasuplier", "bayar_pemesanan",
            "set_akun", "Bayar_Pemesanan_Obat", "OBAT/BHP/ALKES"),
        new(NonMedisKey, "Non Medis", "bayar_pesan_non_medis", "ipsrspemesanan", "ipsrssuplier", "bayar_pemesanan_non_medis",
            "set_akun", "Bayar_Pemesanan_Non_Medis", "BARANG NON MEDIS"),
        new(AsetKey, "Aset/Inventaris", "bayar_pemesanan_iventaris", "inventaris_pemesanan", "inventaris_suplier", "bayar_pemesanan_inventaris",
            "set_akun", "Kontra_Penerimaan_AsetInventaris", "BARANG ASET/INVENTARIS"),
        new(DapurKey, "Dapur", "bayar_pesan_dapur", "dapurpemesanan", "dapursuplier", "bayar_pemesanan_dapur",
            "set_akun2", "Bayar_Pemesanan_Dapur", "BARANG DAPUR"),
        // Java menulis uraian "BARANG NON MEDIS" untuk toko; di sini disebut apa adanya.
        new("btnBayarPesanToko", "Toko", "toko_bayar_pemesanan", "tokopemesanan", "tokosuplier", "toko_bayar_pemesanan",
            "set_akun", "Bayar_Pemesanan_Toko", "BARANG TOKO"),
    ];

    public const string TokoKey = "btnBayarPesanToko";

    public static BayarPemesananJenis? Cari(string? tile) => Semua.FirstOrDefault(j => j.Tile == tile);

    private static void Izin(BayarPemesananJenis jenis, AuthenticatedUser user)
    {
        if (!user.HasPermission(jenis.Permission)) throw new InvalidOperationException($"Akun tidak memiliki hak bayar pesan {jenis.Label}.");
    }

    public async Task<List<(string Kode, string Nama)>> PetugasAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama")).Select(r => (r.S("nip"), r.S("nama"))).ToList();
    }

    public async Task<List<string>> AkunBayarAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT nama_bayar FROM akun_bayar_hutang WHERE COALESCE(kd_rek,'')<>'' ORDER BY nama_bayar")).Select(r => r.S("nama_bayar")).ToList();
    }

    /// <summary>Faktur yang masih punya sisa hutang (belum dibayar, belum lunas, atau titip faktur).</summary>
    public async Task<List<Row>> FakturTerbukaAsync(BayarPemesananJenis jenis, AuthenticatedUser user, string? cari)
    {
        Izin(jenis, user);
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT h.no_faktur,s.nama_suplier,h.tgl_faktur,h.tgl_tempo,h.status,h.tagihan,
                   COALESCE((SELECT SUM(x.besar_bayar) FROM `{jenis.Pay}` x WHERE x.no_faktur=h.no_faktur),0) AS dibayar,
                   h.tagihan-COALESCE((SELECT SUM(x.besar_bayar) FROM `{jenis.Pay}` x WHERE x.no_faktur=h.no_faktur),0) AS sisa
            FROM `{jenis.Order}` h JOIN `{jenis.Supplier}` s ON s.kode_suplier=h.kode_suplier
            WHERE h.status IN ('Belum Dibayar','Belum Lunas','Titip Faktur')
              AND (@p0='' OR CONCAT_WS(' ',h.no_faktur,h.no_order,s.nama_suplier,h.status) LIKE CONCAT('%',@p0,'%'))
            ORDER BY h.tgl_tempo,h.no_faktur
            LIMIT 2000
            """, (cari ?? "").Trim());
    }

    public async Task<List<Row>> DaftarBayarAsync(BayarPemesananJenis jenis, AuthenticatedUser user, DateTime dari, DateTime sampai, string? cari)
    {
        Izin(jenis, user);
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT b.tgl_bayar,b.no_faktur,s.nama_suplier,b.besar_bayar,b.nama_bayar,b.no_bukti,b.nip,p.nama AS petugas,b.keterangan
            FROM `{jenis.Pay}` b
            LEFT JOIN `{jenis.Order}` h ON h.no_faktur=b.no_faktur
            LEFT JOIN `{jenis.Supplier}` s ON s.kode_suplier=h.kode_suplier
            LEFT JOIN petugas p ON p.nip=b.nip
            WHERE b.tgl_bayar BETWEEN @p0 AND @p1
              AND (@p2='' OR CONCAT_WS(' ',b.no_faktur,s.nama_suplier,b.nama_bayar,b.no_bukti,b.keterangan) LIKE CONCAT('%',@p2,'%'))
            ORDER BY b.tgl_bayar DESC,b.no_faktur
            LIMIT 3000
            """, dari.Date, sampai.Date, (cari ?? "").Trim());
    }

    internal static async Task<(string KodeRek, string Debit)> AkunAsync(Db db, BayarPemesananJenis jenis, string namaBayar)
    {
        var akun = await db.FirstAsync("SELECT kd_rek FROM akun_bayar_hutang WHERE nama_bayar=@p0", namaBayar);
        var kodeRek = akun?.S("kd_rek") ?? "";
        if (kodeRek.Length == 0) throw new InvalidOperationException("Akun bayar tidak punya rekening. Hubungi administrator.");
        if (await db.CountAsync("SELECT COUNT(*) FROM set_akun_mandiri WHERE kd_rek=@p0", kodeRek) > 0)
            throw new InvalidOperationException("Akun Host-to-Host Bank Mandiri belum didukung di Gramedika. Lakukan di Khanza.");
        var debit = (await db.FirstAsync($"SELECT `{jenis.AkunColumn}` AS kd FROM `{jenis.AkunTable}` LIMIT 1"))?.S("kd") ?? "";
        if (debit.Length == 0) throw new InvalidOperationException($"Rekening {jenis.AkunColumn} belum diatur pada {jenis.AkunTable}.");
        return (kodeRek, debit);
    }

    public async Task<string> BayarAsync(BayarPemesananJenis jenis, AuthenticatedUser user, DateTime tglBayar, string noFaktur,
        string nip, double besar, string keterangan, string namaBayar, string noBukti)
    {
        Izin(jenis, user);
        noFaktur = (noFaktur ?? "").Trim(); noBukti = (noBukti ?? "").Trim(); keterangan = (keterangan ?? "").Trim();
        if (noFaktur.Length == 0) throw new ArgumentException("Pilih faktur.");
        if (string.IsNullOrWhiteSpace(nip)) throw new ArgumentException("Pilih petugas.");
        if (string.IsNullOrWhiteSpace(namaBayar)) throw new ArgumentException("Pilih akun bayar.");
        if (noBukti.Length == 0) throw new ArgumentException("No. bukti wajib diisi.");
        if (noBukti.Length > 30) throw new ArgumentException("No. bukti maksimal 30 karakter.");
        if (keterangan.Length > 100) throw new ArgumentException("Keterangan maksimal 100 karakter.");
        if (!double.IsFinite(besar) || besar <= 0) throw new ArgumentException("Jumlah bayar harus lebih dari nol.");
        besar = Math.Round(besar, 2);

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var faktur = await db.FirstAsync($"SELECT status,tagihan FROM `{jenis.Order}` WHERE no_faktur=@p0 FOR UPDATE", noFaktur)
            ?? throw new InvalidOperationException("Faktur tidak ditemukan.");
        if (faktur.S("status") is not ("Belum Dibayar" or "Belum Lunas" or "Titip Faktur"))
            throw new InvalidOperationException("Faktur sudah dibayar.");
        if (await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0", nip) == 0) throw new ArgumentException("Petugas tidak ditemukan.");
        var dibayar = Convert.ToDouble(await db.ScalarAsync($"SELECT COALESCE(SUM(besar_bayar),0) FROM `{jenis.Pay}` WHERE no_faktur=@p0", noFaktur) ?? 0d);
        var sisa = Math.Round(faktur.D("tagihan") - dibayar, 2);
        if (sisa <= 0) throw new InvalidOperationException("Faktur sudah dibayar.");
        if (besar > sisa + 0.005) throw new ArgumentException($"Jumlah bayar melebihi sisa hutang ({sisa:N0}).");
        var (kodeRek, debit) = await AkunAsync(db, jenis, namaBayar);
        if (await db.CountAsync($"SELECT COUNT(*) FROM `{jenis.Pay}` WHERE no_bukti=@p0 AND no_faktur=@p1 AND tgl_bayar=@p2", noBukti, noFaktur, tglBayar.Date) > 0)
            throw new InvalidOperationException("Pembayaran dengan no. bukti, faktur, dan tanggal yang sama sudah ada.");

        await db.ExecAsync($"INSERT INTO `{jenis.Pay}`(tgl_bayar,no_faktur,nip,besar_bayar,keterangan,nama_bayar,no_bukti) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6)",
            tglBayar.Date, noFaktur, nip, besar, keterangan, namaBayar, noBukti);
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, noBukti, $"BAYAR PELUNASAN HUTANG {jenis.Uraian} NO.FAKTUR {noFaktur}, OLEH {user.KodeLegacy}",
            [new JurnalLine(debit, "HUTANG USAHA", besar, 0), new JurnalLine(kodeRek, namaBayar, 0, besar)]);
        var status = besar + 0.005 >= sisa ? "Sudah Dibayar" : "Belum Lunas";
        await db.ExecAsync($"UPDATE `{jenis.Order}` SET status=@p1 WHERE no_faktur=@p0", noFaktur, status);
        await db.CommitAsync();
        return status;
    }

    /// <summary>Batalkan satu pembayaran: hapus barisnya, jurnal balik, dan hitung ulang status faktur dari sisa pembayaran.</summary>
    public async Task BatalAsync(BayarPemesananJenis jenis, AuthenticatedUser user, BayarPemesananBaris baris)
    {
        Izin(jenis, user);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.FirstAsync($"SELECT status FROM `{jenis.Order}` WHERE no_faktur=@p0 FOR UPDATE", baris.NoFaktur) is null)
            throw new InvalidOperationException("Faktur tidak ditemukan.");
        var (kodeRek, debit) = await AkunAsync(db, jenis, baris.NamaBayar);
        var hapus = await db.ExecAsync($"""
            DELETE FROM `{jenis.Pay}` WHERE tgl_bayar=@p0 AND no_faktur=@p1 AND nip=@p2 AND besar_bayar=@p3 AND keterangan=@p4 AND nama_bayar=@p5 AND no_bukti=@p6
            """, baris.Tanggal.Date, baris.NoFaktur, baris.Nip, baris.Besar, baris.Keterangan, baris.NamaBayar, baris.NoBukti);
        if (hapus != 1) throw new InvalidOperationException("Pembayaran berubah atau tidak ditemukan. Muat ulang daftar.");
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, baris.NoBukti, $"BATAL BAYAR PELUNASAN HUTANG {jenis.Uraian} NO.FAKTUR {baris.NoFaktur}, OLEH {user.KodeLegacy}",
            [new JurnalLine(kodeRek, baris.NamaBayar, baris.Besar, 0), new JurnalLine(debit, "HUTANG USAHA", 0, baris.Besar)]);
        var sisaBayar = Convert.ToDouble(await db.ScalarAsync($"SELECT COALESCE(SUM(besar_bayar),0) FROM `{jenis.Pay}` WHERE no_faktur=@p0", baris.NoFaktur) ?? 0d);
        await db.ExecAsync($"UPDATE `{jenis.Order}` SET status=@p1 WHERE no_faktur=@p0", baris.NoFaktur, sisaBayar > 0 ? "Belum Lunas" : "Belum Dibayar");
        await db.CommitAsync();
    }
}
