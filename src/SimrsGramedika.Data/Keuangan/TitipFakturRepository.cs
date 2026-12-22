using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Keuangan;

/// <summary>Satu jenis titip faktur/tagihan hutang (Obat &amp; BHP, Non Medis, Aset, Dapur) pada menu K.</summary>
public sealed record TitipFakturJenis(string Tile, string Label, string Permission, string Titip, string Detail,
    string Order, string Supplier, string Pay, string Prefix, string? Bangsal = null);

/// <summary>
/// Titip Faktur/Tagihan Hutang, mengikuti <c>keuangan/KeuanganTagihan*.java</c>: faktur pesanan yang belum dibayar
/// dikelompokkan ke satu tagihan (status Ditagihkan) dan status pesanannya menjadi Titip Faktur.
/// </summary>
public sealed class TitipFakturRepository(DatabaseSettings settings)
{
    public const string ObatKey = "btnTagihanHutangObat";
    public const string NonMedisKey = "btnTagihanHutangNonMedis";
    public const string AsetKey = "btnTagihanHutangAset";
    public const string DapurKey = "btnTagihanHutangDapur";

    public static readonly IReadOnlyList<TitipFakturJenis> Semua =
    [
        new(ObatKey, "Obat & BHP", "tagihan_hutang_obat", "titip_faktur", "detail_titip_faktur",
            "pemesanan", "datasuplier", "bayar_pemesanan", "TH", Bangsal: "kd_bangsal"),
        new(NonMedisKey, "Non Medis", "titip_faktur_non_medis", "ipsrs_titip_faktur", "ipsrs_detail_titip_faktur",
            "ipsrspemesanan", "ipsrssuplier", "bayar_pemesanan_non_medis", "TN"),
        new(AsetKey, "Aset/Inventaris", "titip_faktur_aset", "inventaris_titip_faktur", "inventaris_detail_titip_faktur",
            "inventaris_pemesanan", "inventaris_suplier", "bayar_pemesanan_inventaris", "TI"),
        new(DapurKey, "Dapur", "titip_faktur_dapur", "dapur_titip_faktur", "dapur_detail_titip_faktur",
            "dapurpemesanan", "dapursuplier", "bayar_pemesanan_dapur", "TD"),
    ];

    public static TitipFakturJenis? Cari(string? tile) => Semua.FirstOrDefault(j => j.Tile == tile);

    private static void Izin(TitipFakturJenis jenis, AuthenticatedUser user)
    {
        if (!user.HasPermission(jenis.Permission)) throw new InvalidOperationException($"Akun tidak memiliki hak titip faktur {jenis.Label}.");
    }

    public async Task<List<(string Kode, string Nama)>> PetugasAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama")).Select(r => (r.S("nip"), r.S("nama"))).ToList();
    }

    /// <summary>Pesanan yang belum dibayar (atau belum lunas) dan belum dititipkan, urut jatuh tempo.</summary>
    public async Task<List<Row>> DaftarAsync(TitipFakturJenis jenis, AuthenticatedUser user, string? supplier, string? cari,
        (DateTime Dari, DateTime Sampai)? tglPesan, (DateTime Dari, DateTime Sampai)? tglTempo)
    {
        Izin(jenis, user);
        var bangsal = jenis.Bangsal is null ? "" : $"LEFT JOIN bangsal b ON b.kd_bangsal=h.{jenis.Bangsal}";
        var nmBangsal = jenis.Bangsal is null ? "'' AS nm_bangsal" : "b.nm_bangsal";
        var sql = $"""
            SELECT h.no_faktur,h.no_order,s.nama_suplier,p.nama,h.tgl_faktur,h.tgl_pesan,h.tgl_tempo,{nmBangsal},h.tagihan,
                   h.tagihan-COALESCE((SELECT SUM(x.besar_bayar) FROM `{jenis.Pay}` x WHERE x.no_faktur=h.no_faktur),0) AS sisa
            FROM `{jenis.Order}` h
            JOIN `{jenis.Supplier}` s ON s.kode_suplier=h.kode_suplier
            JOIN petugas p ON p.nip=h.nip
            {bangsal}
            WHERE h.status IN ('Belum Dibayar','Belum Lunas')
              AND s.nama_suplier LIKE @p0
              AND (@p1='' OR CONCAT_WS(' ',h.no_faktur,h.no_order,h.tgl_tempo,s.nama_suplier,p.nama) LIKE CONCAT('%',@p1,'%'))
              AND (@p2 IS NULL OR h.tgl_pesan BETWEEN @p2 AND @p3)
              AND (@p4 IS NULL OR h.tgl_tempo BETWEEN @p4 AND @p5)
            ORDER BY h.tgl_tempo,h.no_faktur
            LIMIT 3000
            """;
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync(sql, "%" + (supplier ?? "").Trim() + "%", (cari ?? "").Trim(),
            tglPesan?.Dari.Date, tglPesan?.Sampai.Date, tglTempo?.Dari.Date, tglTempo?.Sampai.Date);
    }

    public async Task<string> NomorBerikutnyaAsync(TitipFakturJenis jenis, DateTime tanggal)
    {
        await using var db = await Db.OpenAsync(settings);
        return await NomorAsync(db, jenis, tanggal, kunci: false);
    }

    private static async Task<string> NomorAsync(Db db, TitipFakturJenis jenis, DateTime tanggal, bool kunci)
    {
        var maks = await db.CountAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_tagihan,3),SIGNED)),0) FROM `{jenis.Titip}` WHERE tanggal=@p0{(kunci ? " FOR UPDATE" : "")}", tanggal.Date);
        if (maks >= 999) throw new InvalidOperationException("Nomor tagihan untuk tanggal ini sudah penuh.");
        return $"{jenis.Prefix}{tanggal:yyyyMMdd}{maks + 1:000}";
    }

    /// <summary>Simpan tagihan baru untuk faktur terpilih; mengembalikan nomor tagihan yang dipakai.</summary>
    public async Task<string> SimpanAsync(TitipFakturJenis jenis, AuthenticatedUser user, DateTime tanggal, string nip,
        string keterangan, IReadOnlyList<string> faktur)
    {
        Izin(jenis, user);
        keterangan = (keterangan ?? "").Trim();
        if (string.IsNullOrWhiteSpace(nip)) throw new ArgumentException("Pilih petugas.");
        if (keterangan.Length == 0) throw new ArgumentException("Keterangan wajib diisi.");
        if (keterangan.Length > 150) throw new ArgumentException("Keterangan maksimal 150 karakter.");
        var daftar = faktur.Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => f.Trim()).Distinct(StringComparer.Ordinal).OrderBy(f => f, StringComparer.Ordinal).ToList();
        if (daftar.Count == 0) throw new ArgumentException("Pilih faktur yang akan ditagihkan.");

        await using var db = await Db.OpenAsync(settings);
        var nomor = "";
        // Kunci bernama menjaga nomor tagihan harian tetap unik saat dua pengguna menyimpan bersamaan.
        await db.WithNamedLockAsync($"simrs.titip.{db.Conn.Database}.{jenis.Titip}", "Tagihan sedang disimpan oleh pengguna lain.", async () =>
        {
            await db.BeginAsync();
            if (await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0", nip) == 0) throw new ArgumentException("Petugas tidak ditemukan.");
            foreach (var no in daftar)
            {
                var status = await db.FirstAsync($"SELECT status FROM `{jenis.Order}` WHERE no_faktur=@p0 FOR UPDATE", no)
                    ?? throw new InvalidOperationException($"Faktur {no} tidak ditemukan.");
                if (status.S("status") is not ("Belum Dibayar" or "Belum Lunas"))
                    throw new InvalidOperationException($"Faktur {no} berstatus {status.S("status")}; muat ulang daftar.");
            }
            nomor = await NomorAsync(db, jenis, tanggal, kunci: true);
            await db.ExecAsync($"INSERT INTO `{jenis.Titip}`(no_tagihan,tanggal,nip,keterangan,status) VALUES(@p0,@p1,@p2,@p3,'Ditagihkan')",
                nomor, tanggal.Date, nip, keterangan);
            foreach (var no in daftar)
            {
                await db.ExecAsync($"INSERT INTO `{jenis.Detail}`(no_tagihan,no_faktur) VALUES(@p0,@p1)", nomor, no);
                if (await db.ExecAsync($"UPDATE `{jenis.Order}` SET status='Titip Faktur' WHERE no_faktur=@p0 AND status IN ('Belum Dibayar','Belum Lunas')", no) != 1)
                    throw new InvalidOperationException($"Faktur {no} berubah saat disimpan; muat ulang daftar.");
            }
            await db.CommitAsync();
        });
        return nomor;
    }

    public async Task<List<Row>> TagihanAsync(TitipFakturJenis jenis, AuthenticatedUser user, string? cari)
    {
        Izin(jenis, user);
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT t.no_tagihan,t.tanggal,p.nama,t.keterangan,t.status,
                   (SELECT COUNT(*) FROM `{jenis.Detail}` d WHERE d.no_tagihan=t.no_tagihan) AS faktur
            FROM `{jenis.Titip}` t LEFT JOIN petugas p ON p.nip=t.nip
            WHERE @p0='' OR CONCAT_WS(' ',t.no_tagihan,p.nama,t.keterangan,t.status) LIKE CONCAT('%',@p0,'%')
            ORDER BY t.tanggal DESC,t.no_tagihan DESC LIMIT 1000
            """, (cari ?? "").Trim());
    }

    /// <summary>Hapus tagihan yang belum dibayar; status faktur dihitung dari pembayarannya (Khanza selalu "Belum Lunas").</summary>
    public async Task BatalAsync(TitipFakturJenis jenis, AuthenticatedUser user, string noTagihan)
    {
        Izin(jenis, user);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var h = await db.FirstAsync($"SELECT status FROM `{jenis.Titip}` WHERE no_tagihan=@p0 FOR UPDATE", noTagihan)
            ?? throw new InvalidOperationException("Tagihan tidak ditemukan. Muat ulang daftar.");
        if (h.S("status") != "Ditagihkan") throw new InvalidOperationException("Tagihan sudah dibayar dan tidak dapat dihapus.");
        await db.ExecAsync($"""
            UPDATE `{jenis.Order}` o JOIN `{jenis.Detail}` d ON d.no_faktur=o.no_faktur
            SET o.status=IF((SELECT COALESCE(SUM(b.besar_bayar),0) FROM `{jenis.Pay}` b WHERE b.no_faktur=o.no_faktur)>0,'Belum Lunas','Belum Dibayar')
            WHERE d.no_tagihan=@p0 AND o.status='Titip Faktur'
            """, noTagihan);
        await db.ExecAsync($"DELETE FROM `{jenis.Detail}` WHERE no_tagihan=@p0", noTagihan);
        await db.ExecAsync($"DELETE FROM `{jenis.Titip}` WHERE no_tagihan=@p0", noTagihan);
        await db.CommitAsync();
    }
}
