using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

public sealed record LogistikPermintaanBaris(string Kode, double Jumlah, string Keterangan);
public sealed record LogistikPengajuanBaris(string Kode, double Jumlah, double Harga);
public sealed record LogistikSuratHeader(string Suplier, string Nip, DateTime Tanggal, double PpnPersen, double Meterai);

/// <summary>Shared barang lookup for the three request documents.</summary>
internal static class LogistikBarangLookup
{
    /// <summary>Barang medis dipesan dalam satuan beli (satuan besar), harga beli x isi seperti Khanza.</summary>
    public const string Medis = """
        (SELECT b.kode_brng,b.nama_brng,j.nama AS jenis,COALESCE(NULLIF(b.kode_satbesar,''),b.kode_sat) AS kode_sat,
                b.h_beli*IF(b.isi>0,b.isi,1) AS harga,IF(b.isi>0,b.isi,1) AS isi,
                (SELECT COALESCE(SUM(g.stok),0) FROM gudangbarang g WHERE g.kode_brng=b.kode_brng) AS stok,b.status
         FROM databarang b LEFT JOIN jenis j ON j.kdjns=b.kdjns)
        """;

    public static async Task<List<LogistikOpnameBaris>> CariAsync(DatabaseSettings settings, string barangTable, string? cari, string kolomHarga = "harga")
    {
        await using var db = await Db.OpenAsync(settings);
        var like = "%" + (cari ?? "").Trim() + "%";
        var rows = await db.QueryAsync($"""
            SELECT kode_brng, nama_brng, COALESCE(jenis,'') AS jenis, kode_sat, {kolomHarga} AS harga, stok FROM {barangTable} AS brg
            WHERE status='1' AND (kode_brng LIKE @p0 OR nama_brng LIKE @p0 OR jenis LIKE @p0) ORDER BY nama_brng LIMIT 500
            """, like);
        return rows.Select(r => new LogistikOpnameBaris(r.S("kode_brng"), r.S("nama_brng"), r.S("jenis"), r.S("kode_sat"),
            Convert.ToDouble(r["harga"] ?? 0d), Convert.ToDouble(r["stok"] ?? 0d))).ToList();
    }
}

/// <summary>
/// Surat pemesanan barang non medis / dapur (legacy IPSRSSuratPemesanan, DapurSuratPemesanan): order to a suplier, status
/// 'Proses Pesan' → 'Sudah Datang' (Khanza's Cari Surat Pemesanan menu), no stock or journal effect. Lines can be filled from
/// an approved pengajuan.
/// </summary>
public class LogistikSuratPemesananService(DatabaseSettings settings, LogistikGudang gudang)
{
    private bool Dapur => gudang == LogistikGudang.Dapur;
    private bool Toko => gudang == LogistikGudang.Toko;
    private bool Medis => gudang == LogistikGudang.Medis;
    private string Prefix => Toko ? "toko" : Dapur ? "dapur" : "ipsrs";
    private string HargaKolom => Toko ? "h_beli" : "harga";
    private string NoSurat => Toko ? "SPT" : Dapur ? "SPD" : "SPM";
    private string Barang => Medis ? LogistikBarangLookup.Medis : Prefix + "barang";
    private string Suplier => Medis ? "datasuplier" : Prefix + "suplier";
    private string Header => Medis ? "surat_pemesanan_medis" : Toko ? "toko_surat_pemesanan" : Dapur ? "surat_pemesanan_dapur" : "surat_pemesanan_non_medis";
    private string Detail => Medis ? "detail_surat_pemesanan_medis" : Toko ? "toko_detail_surat_pemesanan" : Dapur ? "detail_surat_pemesanan_dapur" : "detail_surat_pemesanan_non_medis";
    private string Pengajuan => Medis ? "pengajuan_barang_medis" : Toko ? "toko_pengajuan_barang" : Dapur ? "pengajuan_barang_dapur" : "pengajuan_barang_nonmedis";
    private string PengajuanDetail => Medis ? "detail_pengajuan_barang_medis" : Toko ? "toko_detail_pengajuan_barang" : Dapur ? "detail_pengajuan_barang_dapur" : "detail_pengajuan_barang_nonmedis";
    private string Nomor(DateTime t) => NoSurat + t.ToString(Medis ? "yyMMdd" : "yyyyMMdd");

    public async Task<string> NomorBerikutnyaAsync(DateTime t)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_pemesanan,3),SIGNED)),0) FROM {Header} WHERE tanggal=@p0",
            Nomor(t), 3, t.Date);
    }

    public async Task<List<(string Kode, string Nama)>> SuplierAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync($"SELECT kode_suplier,nama_suplier FROM {Suplier} ORDER BY nama_suplier"))
            .Select(r => (r.S("kode_suplier"), r.S("nama_suplier"))).ToList();
    }

    public Task<List<LogistikOpnameBaris>> BarangAsync(string? cari) => LogistikBarangLookup.CariAsync(settings, Barang, cari, HargaKolom);

    /// <summary>Pengajuan that were approved (status 'Disetujui'), to be turned into a surat.</summary>
    public async Task<List<(string No, string Label)>> PengajuanDisetujuiAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync($"SELECT no_pengajuan, tanggal, COALESCE(keterangan,'') AS keterangan FROM {Pengajuan} WHERE status='Disetujui' ORDER BY tanggal DESC, no_pengajuan DESC LIMIT 300"))
            .Select(r => (r.S("no_pengajuan"), $"{r.S("no_pengajuan")} · {r.S("keterangan")}")).ToList();
    }

    /// <summary>Lines of a pengajuan as (barang, jumlah, harga pengajuan).</summary>
    public async Task<List<(LogistikOpnameBaris Item, double Jumlah, double Harga)>> BacaPengajuanAsync(string noPengajuan)
    {
        await using var db = await Db.OpenAsync(settings);
        var rows = await db.QueryAsync($"""
            SELECT d.kode_brng, b.nama_brng, COALESCE(b.jenis,'') AS jenis, d.kode_sat, b.{HargaKolom} AS harga, b.stok, d.jumlah, d.h_pengajuan
            FROM {PengajuanDetail} d JOIN {Barang} b ON b.kode_brng=d.kode_brng WHERE d.no_pengajuan=@p0 ORDER BY b.nama_brng
            """, noPengajuan);
        return rows.Select(r => (new LogistikOpnameBaris(r.S("kode_brng"), r.S("nama_brng"), r.S("jenis"), r.S("kode_sat"),
            Convert.ToDouble(r["harga"] ?? 0d), Convert.ToDouble(r["stok"] ?? 0d)), Convert.ToDouble(r["jumlah"] ?? 0d), Convert.ToDouble(r["h_pengajuan"] ?? 0d))).ToList();
    }

    /// <summary>Returns the new no_pemesanan. Totals use the same maths as pengadaan/penerimaan.</summary>
    public async Task<string> SimpanAsync(LogistikSuratHeader h, IReadOnlyList<LogistikBeliBaris> baris)
    {
        if (string.IsNullOrWhiteSpace(h.Suplier)) throw new ArgumentException("Suplier wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.Nip)) throw new ArgumentException("Petugas wajib diisi.");
        if (h.Meterai < 0 || h.PpnPersen < 0) throw new ArgumentException("PPN dan meterai tidak boleh negatif.");
        var dipakai = baris.Where(b => b.Jumlah > 0).ToList();
        if (dipakai.Count == 0) throw new ArgumentException("Belum ada barang yang dipesan.");
        if (dipakai.Any(b => b.Harga < 0 || b.DiskonPersen < 0 || b.DiskonPersen > 100)) throw new ArgumentException("Harga atau diskon tidak valid.");
        if (dipakai.GroupBy(b => b.Kode).Any(g => g.Count() > 1)) throw new ArgumentException("Satu barang hanya boleh satu baris per surat.");
        var t = LogistikPengadaanService.Hitung(dipakai, h.PpnPersen, h.Meterai);
        if (t.Total <= 0) throw new ArgumentException("Total pemesanan harus lebih dari 0.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var no = await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_pemesanan,3),SIGNED)),0) FROM {Header} WHERE tanggal=@p0",
                Nomor(h.Tanggal), 3, h.Tanggal.Date);
            var (kolomSubtotal, kolomTotal) = Medis ? ("total1", "total2") : ("subtotal", "total");
            await db.ExecAsync($"""
                INSERT INTO {Header}(no_pemesanan,kode_suplier,nip,tanggal,{kolomSubtotal},potongan,{kolomTotal},ppn,meterai,tagihan,status)
                VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,'Proses Pesan')
                """, no, h.Suplier, h.Nip, h.Tanggal.Date, t.Subtotal, t.Potongan, t.Total, t.Ppn, h.Meterai, t.Tagihan);
            foreach (var l in dipakai)
            {
                var b = await db.FirstAsync($"SELECT kode_sat FROM {Barang} AS brg WHERE kode_brng=@p0", l.Kode)
                    ?? throw new InvalidOperationException($"Barang {l.Kode} tidak ditemukan.");
                var sub = l.Jumlah * l.Harga;
                var besar = Math.Round(sub * l.DiskonPersen / 100, MidpointRounding.AwayFromZero);
                await db.ExecAsync($"INSERT INTO {Detail}(no_pemesanan,kode_brng,kode_sat,jumlah,h_pesan,subtotal,dis,besardis,total) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8)",
                    no, l.Kode, b.S("kode_sat"), l.Jumlah, l.Harga, sub, l.DiskonPersen, besar, sub - besar);
                if (Medis)
                    await db.ExecAsync($"UPDATE {Detail} SET jumlah2=jumlah*(SELECT IF(isi>0,isi,1) FROM databarang WHERE kode_brng=@p1) WHERE no_pemesanan=@p0 AND kode_brng=@p1", no, l.Kode);
            }
            await db.CommitAsync();
            return no;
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
        return await db.QueryAsync($"""
            SELECT h.no_pemesanan,h.tanggal,s.nama_suplier,p.nama AS petugas,{(Medis ? "h.total1 AS subtotal" : "h.subtotal")},h.potongan,{(Medis ? "h.total2 AS total" : "h.total")},h.ppn,h.meterai,h.tagihan,h.status
            FROM {Header} h LEFT JOIN {Suplier} s ON s.kode_suplier=h.kode_suplier LEFT JOIN pegawai p ON p.nik=h.nip
            WHERE h.tanggal BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_pemesanan,s.nama_suplier,p.nama,h.status) LIKE @p2
            ORDER BY h.tanggal DESC,h.no_pemesanan DESC LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }

    /// <summary>'Proses Pesan' or 'Sudah Datang'. Marking an already arrived surat is refused, as in Khanza.</summary>
    public async Task UbahStatusAsync(string no, string status)
    {
        if (status is not ("Proses Pesan" or "Sudah Datang")) throw new ArgumentException("Status tidak dikenal.");
        await using var db = await Db.OpenAsync(settings);
        var now = await db.StrAsync($"SELECT status FROM {Header} WHERE no_pemesanan=@p0", no);
        if (string.IsNullOrEmpty(now)) throw new InvalidOperationException($"Surat pemesanan {no} tidak ditemukan.");
        if (status == "Sudah Datang" && now == "Sudah Datang") throw new InvalidOperationException("Data pemesanan sudah tervalidasi.");
        await db.ExecAsync($"UPDATE {Header} SET status=@p0 WHERE no_pemesanan=@p1", status, no);
    }

    public async Task HapusAsync(string no)
    {
        await using var db = await Db.OpenAsync(settings);
        if (await db.ExecAsync($"DELETE FROM {Header} WHERE no_pemesanan=@p0", no) == 0) throw new InvalidOperationException($"Surat pemesanan {no} tidak ditemukan.");
    }
}

/// <summary>
/// Permintaan barang non medis / dapur (legacy IPSRSPermintaan, DapurPermintaan): a ruang asks the warehouse for items.
/// Status 'Baru' → 'Disetujui' / 'Tidak Disetujui'. No stock effect (the stok keluar is a separate document).
/// </summary>
public class LogistikPermintaanService(DatabaseSettings settings, LogistikGudang gudang)
{
    private bool Dapur => gudang == LogistikGudang.Dapur;
    private string Barang => (Dapur ? "dapur" : "ipsrs") + "barang";
    private string Header => Dapur ? "permintaan_dapur" : "permintaan_non_medis";
    private string Detail => Dapur ? "detail_permintaan_dapur" : "detail_permintaan_non_medis";

    public async Task<string> NomorBerikutnyaAsync(DateTime t)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_permintaan,3),SIGNED)),0) FROM {Header} WHERE tanggal=@p0",
            (Dapur ? "PD" : "PN") + t.ToString("yyMMdd"), 3, t.Date);
    }

    public Task<List<LogistikOpnameBaris>> BarangAsync(string? cari) => LogistikBarangLookup.CariAsync(settings, Barang, cari);

    public async Task<string> SimpanAsync(DateTime tanggal, string ruang, string nip, IReadOnlyList<LogistikPermintaanBaris> baris)
    {
        if (string.IsNullOrWhiteSpace(ruang)) throw new ArgumentException("Ruangan wajib diisi.");
        if (ruang.Trim().Length > 50) throw new ArgumentException("Ruangan maksimal 50 karakter.");
        if (string.IsNullOrWhiteSpace(nip)) throw new ArgumentException("Petugas wajib diisi.");
        var dipakai = baris.Where(b => b.Jumlah > 0).ToList();
        if (dipakai.Count == 0) throw new ArgumentException("Belum ada barang yang diminta.");
        if (dipakai.GroupBy(b => b.Kode).Any(g => g.Count() > 1)) throw new ArgumentException("Satu barang hanya boleh satu baris per permintaan.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var no = await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_permintaan,3),SIGNED)),0) FROM {Header} WHERE tanggal=@p0",
                (Dapur ? "PD" : "PN") + tanggal.ToString("yyMMdd"), 3, tanggal.Date);
            await db.ExecAsync($"INSERT INTO {Header}(no_permintaan,ruang,nip,tanggal,status) VALUES(@p0,@p1,@p2,@p3,'Baru')", no, ruang.Trim(), nip, tanggal.Date);
            foreach (var l in dipakai)
            {
                var b = await db.FirstAsync($"SELECT kode_sat FROM {Barang} AS brg WHERE kode_brng=@p0", l.Kode)
                    ?? throw new InvalidOperationException($"Barang {l.Kode} tidak ditemukan.");
                var ket = (l.Keterangan ?? "").Trim();
                if (ket.Length > 150) ket = ket[..150];
                await db.ExecAsync($"INSERT INTO {Detail}(no_permintaan,kode_brng,kode_sat,jumlah,keterangan) VALUES(@p0,@p1,@p2,@p3,@p4)", no, l.Kode, b.S("kode_sat"), l.Jumlah, ket);
            }
            await db.CommitAsync();
            return no;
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
        return await db.QueryAsync($"""
            SELECT h.no_permintaan,h.tanggal,h.ruang,p.nama AS petugas,h.status,
                   (SELECT COUNT(*) FROM {Detail} x WHERE x.no_permintaan=h.no_permintaan) AS jumlah_barang
            FROM {Header} h LEFT JOIN pegawai p ON p.nik=h.nip
            WHERE h.tanggal BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_permintaan,h.ruang,p.nama,h.status) LIKE @p2
            ORDER BY h.tanggal DESC,h.no_permintaan DESC LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }

    /// <summary>Lines of a request: barang, quantity asked, note.</summary>
    public async Task<List<Row>> DetailAsync(string no)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"SELECT d.kode_brng,b.nama_brng,d.kode_sat,d.jumlah,d.keterangan FROM {Detail} d LEFT JOIN {Barang} b ON b.kode_brng=d.kode_brng WHERE d.no_permintaan=@p0 ORDER BY b.nama_brng", no);
    }

    public async Task UbahStatusAsync(string no, string status)
    {
        if (status is not ("Disetujui" or "Tidak Disetujui")) throw new ArgumentException("Status tidak dikenal.");
        await using var db = await Db.OpenAsync(settings);
        if (await db.ExecAsync($"UPDATE {Header} SET status=@p0 WHERE no_permintaan=@p1", status, no) == 0)
            throw new InvalidOperationException($"Permintaan {no} tidak ditemukan.");
    }

    public async Task HapusAsync(string no)
    {
        await using var db = await Db.OpenAsync(settings);
        if (await db.ExecAsync($"DELETE FROM {Header} WHERE no_permintaan=@p0", no) == 0) throw new InvalidOperationException($"Permintaan {no} tidak ditemukan.");
    }
}

/// <summary>
/// Pengajuan barang non medis / dapur (legacy IPSRSPengajuanBarangNonMedis, DapurPengajuan): proposal to buy items.
/// Status 'Proses Pengajuan' ↔ 'Disetujui' / 'Ditolak'; an approved one can be turned into a surat pemesanan.
/// </summary>
public class LogistikPengajuanService(DatabaseSettings settings, LogistikGudang gudang)
{
    private bool Dapur => gudang == LogistikGudang.Dapur;
    private bool Toko => gudang == LogistikGudang.Toko;
    private bool Medis => gudang == LogistikGudang.Medis;
    private string Barang => Medis ? LogistikBarangLookup.Medis : (Toko ? "toko" : Dapur ? "dapur" : "ipsrs") + "barang";
    private string Header => Medis ? "pengajuan_barang_medis" : Toko ? "toko_pengajuan_barang" : Dapur ? "pengajuan_barang_dapur" : "pengajuan_barang_nonmedis";
    private string Detail => Medis ? "detail_pengajuan_barang_medis" : Toko ? "toko_detail_pengajuan_barang" : Dapur ? "detail_pengajuan_barang_dapur" : "detail_pengajuan_barang_nonmedis";
    private string Nomor(DateTime t) => (Medis ? "PBM" : Dapur ? "PBD" : "PBNM") + t.ToString("yyyyMMdd");

    public static double Total(IEnumerable<LogistikPengajuanBaris> baris) => baris.Where(b => b.Jumlah > 0).Sum(b => b.Jumlah * b.Harga);

    public async Task<string> NomorBerikutnyaAsync(DateTime t)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_pengajuan,3),SIGNED)),0) FROM {Header} WHERE tanggal=@p0",
            Nomor(t), 3, t.Date);
    }

    public Task<List<LogistikOpnameBaris>> BarangAsync(string? cari) => LogistikBarangLookup.CariAsync(settings, Barang, cari, Toko ? "h_beli" : "harga");

    public async Task<string> SimpanAsync(DateTime tanggal, string nip, string keterangan, IReadOnlyList<LogistikPengajuanBaris> baris)
    {
        if (string.IsNullOrWhiteSpace(keterangan)) throw new ArgumentException("Keterangan wajib diisi.");
        if (keterangan.Trim().Length > 150) throw new ArgumentException("Keterangan maksimal 150 karakter.");
        if (string.IsNullOrWhiteSpace(nip)) throw new ArgumentException("Petugas wajib diisi.");
        var dipakai = baris.Where(b => b.Jumlah > 0).ToList();
        if (dipakai.Count == 0) throw new ArgumentException("Belum ada barang yang diajukan.");
        if (dipakai.Any(b => b.Harga < 0)) throw new ArgumentException("Harga pengajuan tidak valid.");
        if (dipakai.GroupBy(b => b.Kode).Any(g => g.Count() > 1)) throw new ArgumentException("Satu barang hanya boleh satu baris per pengajuan.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var no = await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_pengajuan,3),SIGNED)),0) FROM {Header} WHERE tanggal=@p0",
                Nomor(tanggal), 3, tanggal.Date);
            await db.ExecAsync($"INSERT INTO {Header}(no_pengajuan,nip,tanggal,status,keterangan) VALUES(@p0,@p1,@p2,'Proses Pengajuan',@p3)", no, nip, tanggal.Date, keterangan.Trim());
            foreach (var l in dipakai)
            {
                var b = await db.FirstAsync($"SELECT kode_sat FROM {Barang} AS brg WHERE kode_brng=@p0", l.Kode)
                    ?? throw new InvalidOperationException($"Barang {l.Kode} tidak ditemukan.");
                await db.ExecAsync($"INSERT INTO {Detail}(no_pengajuan,kode_brng,kode_sat,jumlah,h_pengajuan,total{(Medis ? ",jumlah2" : "")}) VALUES(@p0,@p1,@p2,@p3,@p4,@p5{(Medis ? ",0" : "")})",
                    no, l.Kode, b.S("kode_sat"), l.Jumlah, l.Harga, l.Jumlah * l.Harga);
                if (Medis)
                    await db.ExecAsync($"UPDATE {Detail} SET jumlah2=jumlah*(SELECT IF(isi>0,isi,1) FROM databarang WHERE kode_brng=@p1) WHERE no_pengajuan=@p0 AND kode_brng=@p1", no, l.Kode);
            }
            await db.CommitAsync();
            return no;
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
        return await db.QueryAsync($"""
            SELECT h.no_pengajuan,h.tanggal,p.nama AS petugas,h.keterangan,h.status,
                   (SELECT COALESCE(SUM(x.total),0) FROM {Detail} x WHERE x.no_pengajuan=h.no_pengajuan) AS total
            FROM {Header} h LEFT JOIN pegawai p ON p.nik=h.nip
            WHERE h.tanggal BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_pengajuan,h.keterangan,p.nama,h.status) LIKE @p2
            ORDER BY h.tanggal DESC,h.no_pengajuan DESC LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }

    /// <summary>'Proses Pengajuan', 'Disetujui' or 'Ditolak'. Approving an already approved one is refused, as in Khanza.</summary>
    public async Task UbahStatusAsync(string no, string status)
    {
        if (status is not ("Proses Pengajuan" or "Disetujui" or "Ditolak")) throw new ArgumentException("Status tidak dikenal.");
        await using var db = await Db.OpenAsync(settings);
        var now = await db.StrAsync($"SELECT status FROM {Header} WHERE no_pengajuan=@p0", no);
        if (string.IsNullOrEmpty(now)) throw new InvalidOperationException($"Pengajuan {no} tidak ditemukan.");
        if (status == "Disetujui" && now == "Disetujui") throw new InvalidOperationException("Data pengajuan sudah tervalidasi.");
        await db.ExecAsync($"UPDATE {Header} SET status=@p0 WHERE no_pengajuan=@p1", status, no);
    }

    public async Task HapusAsync(string no)
    {
        await using var db = await Db.OpenAsync(settings);
        if (await db.ExecAsync($"DELETE FROM {Header} WHERE no_pengajuan=@p0", no) == 0) throw new InvalidOperationException($"Pengajuan {no} tidak ditemukan.");
    }
}
