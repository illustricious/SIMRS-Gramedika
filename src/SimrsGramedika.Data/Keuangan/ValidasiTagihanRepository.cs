using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Keuangan;

/// <summary>Satu jenis validasi titip faktur/tagihan; menggabungkan jenis titip faktur dan jenis bayar pesan yang sejenis.</summary>
public sealed record ValidasiTagihanJenis(string Tile, string Label, string Permission, TitipFakturJenis Titip, BayarPemesananJenis Bayar);

public sealed record ValidasiTagihanBayar(string NoFaktur, double Besar);

/// <summary>
/// Validasi Titip Faktur/Tagihan, mengikuti <c>KeuanganValidasiTagihan*.java</c> yang membuka form hutang belum lunas
/// untuk satu tagihan: faktur terpilih dibayar (jurnal debit hutang usaha, kredit akun bayar), faktur yang tidak dibayar
/// kembali Belum Lunas, lalu tagihan berstatus Dibayar. Akun Host-to-Host Bank Mandiri tetap di Khanza.
/// </summary>
public sealed class ValidasiTagihanRepository(DatabaseSettings settings)
{
    public const string ObatKey = "btnValidasiTagihanObatBHP";
    public const string NonMedisKey = "btnValidasiTagihanNonMedis";
    public const string AsetKey = "btnValidasiTagihanAset";
    public const string DapurKey = "btnValidasiTagihanDapur";

    public static readonly IReadOnlyList<ValidasiTagihanJenis> Semua =
    [
        new(ObatKey, "Obat & BHP", "validasi_tagihan_hutang_obat", TitipFakturRepository.Semua[0], BayarPemesananRepository.Semua[0]),
        new(NonMedisKey, "Non Medis", "validasi_tagihan_non_medis", TitipFakturRepository.Semua[1], BayarPemesananRepository.Semua[1]),
        new(AsetKey, "Aset/Inventaris", "validasi_tagihan_aset", TitipFakturRepository.Semua[2], BayarPemesananRepository.Semua[2]),
        new(DapurKey, "Dapur", "validasi_tagihan_dapur", TitipFakturRepository.Semua[3], BayarPemesananRepository.Semua[3]),
    ];

    public static ValidasiTagihanJenis? Cari(string? tile) => Semua.FirstOrDefault(j => j.Tile == tile);

    private static void Izin(ValidasiTagihanJenis jenis, AuthenticatedUser user)
    {
        if (!user.HasPermission(jenis.Permission)) throw new InvalidOperationException($"Akun tidak memiliki hak validasi tagihan {jenis.Label}.");
    }

    public Task<List<(string Kode, string Nama)>> PetugasAsync() => new BayarPemesananRepository(settings).PetugasAsync();
    public Task<List<string>> AkunBayarAsync() => new BayarPemesananRepository(settings).AkunBayarAsync();

    public async Task<List<Row>> TagihanAsync(ValidasiTagihanJenis jenis, AuthenticatedUser user, string? cari)
    {
        Izin(jenis, user);
        var t = jenis.Titip;
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT t.no_tagihan,t.tanggal,t.keterangan,t.nip,p.nama AS petugas,t.status,
                   COALESCE(SUM(h.tagihan),0) AS tagihan, COUNT(d.no_faktur) AS jumlah_faktur
            FROM `{t.Titip}` t
            LEFT JOIN petugas p ON p.nip=t.nip
            LEFT JOIN `{t.Detail}` d ON d.no_tagihan=t.no_tagihan
            LEFT JOIN `{t.Order}` h ON h.no_faktur=d.no_faktur
            WHERE t.status='Ditagihkan'
              AND (@p0='' OR CONCAT_WS(' ',t.no_tagihan,t.keterangan,p.nama) LIKE CONCAT('%',@p0,'%'))
            GROUP BY t.no_tagihan,t.tanggal,t.keterangan,t.nip,p.nama,t.status
            ORDER BY t.tanggal,t.no_tagihan
            LIMIT 2000
            """, (cari ?? "").Trim());
    }

    /// <summary>Faktur dalam tagihan yang belum lunas, dengan sisa hutangnya.</summary>
    public async Task<List<Row>> FakturTagihanAsync(ValidasiTagihanJenis jenis, AuthenticatedUser user, string noTagihan)
    {
        Izin(jenis, user);
        var t = jenis.Titip;
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT h.no_faktur,h.no_order,s.nama_suplier,h.tgl_faktur,h.tgl_tempo,h.status,h.tagihan,
                   COALESCE((SELECT SUM(x.besar_bayar) FROM `{t.Pay}` x WHERE x.no_faktur=h.no_faktur),0) AS dibayar,
                   h.tagihan-COALESCE((SELECT SUM(x.besar_bayar) FROM `{t.Pay}` x WHERE x.no_faktur=h.no_faktur),0) AS sisa
            FROM `{t.Detail}` d
            JOIN `{t.Order}` h ON h.no_faktur=d.no_faktur
            JOIN `{t.Supplier}` s ON s.kode_suplier=h.kode_suplier
            WHERE d.no_tagihan=@p0 AND h.status<>'Sudah Dibayar'
            ORDER BY h.tgl_tempo,h.no_faktur
            """, noTagihan);
    }

    /// <summary>Bayar faktur terpilih dalam satu tagihan, lalu tutup tagihannya. Mengembalikan jumlah faktur yang dibayar.</summary>
    public async Task<int> ValidasiAsync(ValidasiTagihanJenis jenis, AuthenticatedUser user, string noTagihan, DateTime tglBayar,
        string nip, string namaBayar, string noBukti, string keterangan, IReadOnlyList<ValidasiTagihanBayar> bayar)
    {
        Izin(jenis, user);
        var t = jenis.Titip;
        noTagihan = (noTagihan ?? "").Trim(); noBukti = (noBukti ?? "").Trim(); keterangan = (keterangan ?? "").Trim();
        if (noTagihan.Length == 0) throw new ArgumentException("Pilih tagihan.");
        if (string.IsNullOrWhiteSpace(nip)) throw new ArgumentException("Pilih petugas.");
        if (string.IsNullOrWhiteSpace(namaBayar)) throw new ArgumentException("Pilih akun bayar.");
        if (noBukti.Length == 0) throw new ArgumentException("No. bukti wajib diisi.");
        if (noBukti.Length > 30) throw new ArgumentException("No. bukti maksimal 30 karakter.");
        if (keterangan.Length > 100) throw new ArgumentException("Keterangan maksimal 100 karakter.");
        var daftar = bayar.Where(b => b.Besar > 0).ToList();
        if (daftar.Count == 0) throw new ArgumentException("Pilih faktur dengan jumlah bayar lebih dari nol.");
        if (daftar.Select(b => b.NoFaktur).Distinct().Count() != daftar.Count) throw new ArgumentException("Faktur dobel pada daftar bayar.");
        if (daftar.Any(b => !double.IsFinite(b.Besar))) throw new ArgumentException("Jumlah bayar tidak valid.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var tagihan = await db.FirstAsync($"SELECT status FROM `{t.Titip}` WHERE no_tagihan=@p0 FOR UPDATE", noTagihan)
            ?? throw new InvalidOperationException("Tagihan tidak ditemukan.");
        if (tagihan.S("status") != "Ditagihkan") throw new InvalidOperationException("Tagihan sudah divalidasi.");
        if (await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0", nip) == 0) throw new ArgumentException("Petugas tidak ditemukan.");
        var (kodeRek, debit) = await BayarPemesananRepository.AkunAsync(db, jenis.Bayar, namaBayar);

        var semua = (await db.QueryAsync($"SELECT no_faktur FROM `{t.Detail}` WHERE no_tagihan=@p0", noTagihan)).Select(r => r.S("no_faktur")).ToList();
        foreach (var b in daftar)
            if (!semua.Contains(b.NoFaktur)) throw new InvalidOperationException($"Faktur {b.NoFaktur} tidak termasuk tagihan ini.");

        double total = 0;
        foreach (var no in semua)
        {
            var f = await db.FirstAsync($"SELECT status,tagihan FROM `{t.Order}` WHERE no_faktur=@p0 FOR UPDATE", no)
                ?? throw new InvalidOperationException($"Faktur {no} tidak ditemukan.");
            var dibayar = Convert.ToDouble(await db.ScalarAsync($"SELECT COALESCE(SUM(besar_bayar),0) FROM `{t.Pay}` WHERE no_faktur=@p0", no) ?? 0d);
            var sisa = Math.Round(f.D("tagihan") - dibayar, 2);
            var item = daftar.FirstOrDefault(b => b.NoFaktur == no);
            if (item is null)
            {
                if (f.S("status") != "Sudah Dibayar") await db.ExecAsync($"UPDATE `{t.Order}` SET status='Belum Lunas' WHERE no_faktur=@p0", no);
                continue;
            }
            var besar = Math.Round(item.Besar, 2);
            if (f.S("status") == "Sudah Dibayar" || sisa <= 0) throw new InvalidOperationException($"Faktur {no} sudah dibayar.");
            if (besar > sisa + 0.005) throw new ArgumentException($"Jumlah bayar faktur {no} melebihi sisa hutang ({sisa:N0}).");
            if (await db.CountAsync($"SELECT COUNT(*) FROM `{t.Pay}` WHERE no_bukti=@p0 AND no_faktur=@p1 AND tgl_bayar=@p2", noBukti, no, tglBayar.Date) > 0)
                throw new InvalidOperationException($"Pembayaran faktur {no} dengan no. bukti dan tanggal yang sama sudah ada.");
            await db.ExecAsync($"INSERT INTO `{t.Pay}`(tgl_bayar,no_faktur,nip,besar_bayar,keterangan,nama_bayar,no_bukti) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6)",
                tglBayar.Date, no, nip, besar, keterangan, namaBayar, noBukti);
            await db.ExecAsync($"UPDATE `{t.Order}` SET status=@p1 WHERE no_faktur=@p0", no, besar + 0.005 >= sisa ? "Sudah Dibayar" : "Belum Lunas");
            total += besar;
        }
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, noBukti, $"BAYAR PELUNASAN HUTANG {jenis.Bayar.Uraian} TAGIHAN {noTagihan}, OLEH {user.KodeLegacy}",
            [new JurnalLine(debit, "HUTANG USAHA", Math.Round(total, 2), 0), new JurnalLine(kodeRek, namaBayar, 0, Math.Round(total, 2))]);
        await db.ExecAsync($"UPDATE `{t.Titip}` SET status='Dibayar' WHERE no_tagihan=@p0", noTagihan);
        await db.CommitAsync();
        return daftar.Count;
    }
}
