using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

/// <summary>One line to take out: barang code and quantity.</summary>
public sealed record LogistikKeluarBaris(string Kode, double Jumlah);

/// <summary>
/// Stok keluar barang non medis / dapur (legacy IPSRSPengeluaran, DapurPengeluaran): header + detail, stock reduced, riwayat
/// 'Stok Keluar', and a journal (debit Stok_Keluar_*, credit Kontra_Stok_Keluar_*), all in one transaction.
/// Differs from Khanza: a line above current stock is refused here (Khanza only warns while typing).
/// </summary>
public class LogistikStokKeluarService(DatabaseSettings settings, LogistikGudang gudang)
{
    private bool Dapur => gudang == LogistikGudang.Dapur;
    private string Prefix => Dapur ? "dapur" : "ipsrs";
    private string Barang => Prefix + "barang";
    private string Header => Prefix + "pengeluaran";
    private string Detail => Prefix + "detailpengeluaran";
    private string Riwayat => Dapur ? "dapur_riwayat_barang" : "ipsrs_riwayat_barang";

    public Task<string> NomorBerikutnyaAsync(DateTime tanggal) => NomorAsync(null, tanggal);

    private async Task<string> NomorAsync(Db? open, DateTime t)
    {
        var db = open ?? await Db.OpenAsync(settings);
        try
        {
            return await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_keluar,3),SIGNED)),0) FROM {Header} WHERE tanggal=@p0",
                (Dapur ? "SKD" : "SKNM") + t.ToString("yyMMdd"), 3, t.Date);
        }
        finally { if (open is null) await db.DisposeAsync(); }
    }

    public async Task<List<LogistikOpnameBaris>> BarangAsync(string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        var like = "%" + (cari ?? "").Trim() + "%";
        var rows = await db.QueryAsync($"""
            SELECT kode_brng, nama_brng, COALESCE(jenis,'') AS jenis, kode_sat, harga, stok FROM {Barang}
            WHERE status='1' AND (kode_brng LIKE @p0 OR nama_brng LIKE @p0 OR jenis LIKE @p0) ORDER BY nama_brng LIMIT 500
            """, like);
        return rows.Select(r => new LogistikOpnameBaris(r.S("kode_brng"), r.S("nama_brng"), r.S("jenis"), r.S("kode_sat"),
            Convert.ToDouble(r["harga"] ?? 0d), Convert.ToDouble(r["stok"] ?? 0d))).ToList();
    }

    private string Permintaan => Dapur ? "permintaan_dapur" : "permintaan_non_medis";
    private string PermintaanDetail => Dapur ? "detail_permintaan_dapur" : "detail_permintaan_non_medis";

    /// <summary>Permintaan that were approved (status 'Disetujui'): the source of a stok keluar. Khanza does not track fulfilment, so neither do we.</summary>
    public async Task<List<(string No, string Label)>> PermintaanDisetujuiAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync($"SELECT no_permintaan, tanggal, COALESCE(ruang,'') AS ruang FROM {Permintaan} WHERE status='Disetujui' ORDER BY tanggal DESC, no_permintaan DESC LIMIT 300"))
            .Select(r => (r.S("no_permintaan"), $"{r.S("no_permintaan")} · {r.S("ruang")}")).ToList();
    }

    /// <summary>
    /// Legacy tampil(nopermintaan, keterangan): keterangan "no, Ruangan x, oleh y" and the requested lines. A line asking for more
    /// than the stock comes back with Jumlah 0 and is counted in Kurang (Khanza blanks the cell and warns).
    /// </summary>
    public async Task<(string Keterangan, List<(LogistikOpnameBaris Item, double Jumlah)> Baris, int Kurang)> BacaPermintaanAsync(string noPermintaan)
    {
        await using var db = await Db.OpenAsync(settings);
        var h = await db.FirstAsync($"SELECT h.ruang, COALESCE(p.nama,'') AS nama FROM {Permintaan} h LEFT JOIN pegawai p ON p.nik=h.nip WHERE h.no_permintaan=@p0", noPermintaan)
            ?? throw new InvalidOperationException($"Permintaan {noPermintaan} tidak ditemukan.");
        var rows = await db.QueryAsync($"""
            SELECT b.kode_brng, b.nama_brng, COALESCE(b.jenis,'') AS jenis, b.kode_sat, b.harga, b.stok, d.jumlah
            FROM {PermintaanDetail} d JOIN {Barang} b ON b.kode_brng=d.kode_brng WHERE d.no_permintaan=@p0 ORDER BY b.nama_brng
            """, noPermintaan);
        var baris = new List<(LogistikOpnameBaris, double)>();
        var kurang = 0;
        foreach (var r in rows)
        {
            var stok = Convert.ToDouble(r["stok"] ?? 0d);
            var minta = Convert.ToDouble(r["jumlah"] ?? 0d);
            if (minta > stok) kurang++;
            baris.Add((new LogistikOpnameBaris(r.S("kode_brng"), r.S("nama_brng"), r.S("jenis"), r.S("kode_sat"), Convert.ToDouble(r["harga"] ?? 0d), stok), minta > stok ? 0 : minta));
        }
        var ket = $"{noPermintaan}, Ruangan {h.S("ruang")}, oleh {h.S("nama")}";
        return (ket.Length > 150 ? ket[..150] : ket, baris, kurang);
    }

    /// <summary>Returns the new no_keluar.</summary>
    public async Task<string> SimpanAsync(DateTime tanggal, string nip, string keterangan, IReadOnlyList<LogistikKeluarBaris> baris, string petugas)
    {
        if (string.IsNullOrWhiteSpace(keterangan)) throw new ArgumentException("Keterangan wajib diisi.");
        if (string.IsNullOrWhiteSpace(nip)) throw new ArgumentException("Petugas wajib diisi.");
        if (baris.Count == 0 || baris.All(b => b.Jumlah <= 0)) throw new ArgumentException("Belum ada barang yang dikeluarkan.");
        if (baris.Any(b => b.Jumlah < 0)) throw new ArgumentException("Jumlah tidak boleh negatif.");
        if (baris.GroupBy(b => b.Kode).Any(g => g.Count() > 1)) throw new ArgumentException("Satu barang hanya boleh satu baris per transaksi.");
        keterangan = keterangan.Trim();
        if (keterangan.Length > 150) keterangan = keterangan[..150];

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var no = await NomorAsync(db, tanggal);
            await db.ExecAsync($"INSERT INTO {Header}(no_keluar,tanggal,nip,keterangan) VALUES(@p0,@p1,@p2,@p3)", no, tanggal.Date, nip, keterangan);
            double ttl = 0;
            foreach (var l in baris.Where(b => b.Jumlah > 0))
            {
                var b = await db.FirstAsync($"SELECT nama_brng, kode_sat, harga, stok FROM {Barang} WHERE kode_brng=@p0 FOR UPDATE", l.Kode)
                    ?? throw new InvalidOperationException($"Barang {l.Kode} tidak ditemukan.");
                var stok = Convert.ToDouble(b["stok"] ?? 0d);
                if (l.Jumlah > stok) throw new InvalidOperationException($"Stok {b.S("nama_brng")} tidak mencukupi (sisa {stok:0.##}).");
                var harga = Convert.ToDouble(b["harga"] ?? 0d);
                var total = l.Jumlah * harga;
                ttl += total;
                await db.ExecAsync($"INSERT INTO {Detail}(no_keluar,kode_brng,kode_sat,jumlah,harga,total) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)",
                    no, l.Kode, b.S("kode_sat"), l.Jumlah, harga, total);
                await db.ExecAsync($"""
                    INSERT INTO {Riwayat}(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
                    VALUES(@p0,@p1,0,@p2,@p3,'Stok Keluar',CURRENT_DATE(),CURRENT_TIME(),@p4,'Simpan')
                    """, l.Kode, stok, l.Jumlah, stok - l.Jumlah, petugas);
                await db.ExecAsync($"UPDATE {Barang} SET stok=stok-@p0 WHERE kode_brng=@p1", l.Jumlah, l.Kode);
            }
            if (ttl <= 0) throw new InvalidOperationException("Total pengeluaran 0: barang belum punya harga.");
            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
            var suffix = Dapur ? "Dapur" : "Ipsrs";
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no,
                (Dapur ? "PENGGUNAAN BARANG DAPUR KERING DAN BASAH" : "PENGGUNAAN BARANG NON MEDIS DAN PENUNJANG (LAB & RAD)") + ", OLEH " + petugas,
            [
                new JurnalLine(akun.GetValueOrDefault("Stok_Keluar_" + suffix, ""), "PERSEDIAAN BARANG", ttl, 0),
                new JurnalLine(akun.GetValueOrDefault("Kontra_Stok_Keluar_" + suffix, ""), "KAS DI TANGAN", 0, ttl),
            ]);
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
            SELECT h.no_keluar,h.tanggal,h.nip,p.nama AS petugas,h.keterangan,x.kode_brng,b.nama_brng,x.jumlah,x.harga,x.total
            FROM {Header} h JOIN {Detail} x ON x.no_keluar=h.no_keluar
            LEFT JOIN {Barang} b ON b.kode_brng=x.kode_brng LEFT JOIN petugas p ON p.nip=h.nip
            WHERE h.tanggal BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_keluar,h.nip,p.nama,h.keterangan,x.kode_brng,b.nama_brng) LIKE @p2
            ORDER BY h.tanggal DESC,h.no_keluar DESC,b.nama_brng LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }
}
