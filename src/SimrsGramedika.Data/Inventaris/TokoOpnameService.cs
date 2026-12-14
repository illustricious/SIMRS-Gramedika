using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

/// <summary>
/// Stok opname barang toko (legacy TokoInputStok): satu baris opname per barang per tanggal, stok barang diganti hasil hitung,
/// dan satu baris riwayat (posisi 'Opname'). Nilai selisih memakai harga pokok (dasar). Efek tabel sama dengan Khanza; semua baris satu transaksi.
/// </summary>
public class TokoOpnameService(DatabaseSettings settings)
{
    private const string Barang = "tokobarang", Opname = "tokoopname", Riwayat = "toko_riwayat_barang";

    /// <summary>Active barang; belumOpname lists those with no opname on the date, otherwise those already done (Khanza's two popup choices).</summary>
    public async Task<List<LogistikOpnameBaris>> BarangAsync(DateTime tanggal, string? cari, bool belumOpname)
    {
        await using var db = await Db.OpenAsync(settings);
        var like = "%" + (cari ?? "").Trim() + "%";
        var rows = await db.QueryAsync($"""
            SELECT b.kode_brng, b.nama_brng, COALESCE(b.jenis,'') AS jenis, b.kode_sat, b.dasar AS harga, b.stok
            FROM {Barang} b
            WHERE b.kode_brng {(belumOpname ? "NOT IN" : "IN")} (SELECT o.kode_brng FROM {Opname} o WHERE o.tanggal=@p0) AND b.status='1'
              AND (b.kode_brng LIKE @p1 OR b.nama_brng LIKE @p1 OR b.kode_sat LIKE @p1 OR b.jenis LIKE @p1)
            ORDER BY b.nama_brng LIMIT 500
            """, tanggal.Date, like);
        return rows.Select(r => new LogistikOpnameBaris(r.S("kode_brng"), r.S("nama_brng"), r.S("jenis"), r.S("kode_sat"),
            Convert.ToDouble(r["harga"] ?? 0d), Convert.ToDouble(r["stok"] ?? 0d))).ToList();
    }

    /// <summary>Saves the counted stock (kode → real). Stock is read inside the transaction, so a movement since the list was
    /// shown cannot make the recorded difference wrong.</summary>
    public async Task SimpanAsync(DateTime tanggal, string keterangan, IReadOnlyList<(string Kode, double Real)> baris, string petugas)
    {
        if (string.IsNullOrWhiteSpace(keterangan)) throw new ArgumentException("Keterangan wajib diisi.");
        if (baris.Count == 0) throw new ArgumentException("Belum ada barang yang dihitung.");
        keterangan = keterangan.Trim();
        if (keterangan.Length > 60) keterangan = keterangan[..60];

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            foreach (var (kode, real) in baris)
            {
                if (real < 0) throw new InvalidOperationException($"Stok real {kode} tidak boleh negatif.");
                var b = await db.FirstAsync($"SELECT nama_brng, dasar AS harga, stok FROM {Barang} WHERE kode_brng=@p0 FOR UPDATE", kode)
                    ?? throw new InvalidOperationException($"Barang {kode} tidak ditemukan.");
                if (await db.CountAsync($"SELECT COUNT(*) FROM {Opname} WHERE kode_brng=@p0 AND tanggal=@p1", kode, tanggal.Date) > 0)
                    throw new InvalidOperationException($"{b.S("nama_brng")} sudah diopname pada tanggal tersebut.");
                var harga = Convert.ToDouble(b["harga"] ?? 0d);
                var sistem = Convert.ToDouble(b["stok"] ?? 0d);
                var hilang = Math.Max(sistem - real, 0);
                await db.ExecAsync($"""
                    INSERT INTO {Opname}(kode_brng,dasar,tanggal,stok,`real`,selisih,nomihilang,keterangan)
                    VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)
                    """, kode, harga, tanggal.Date, (int)sistem, (int)real, (int)hilang, hilang * harga, keterangan);
                // catatRiwayat Khanza for 'Opname': stok awal = system stock, masuk = counted, stok akhir = counted.
                await db.ExecAsync($"""
                    INSERT INTO {Riwayat}(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
                    VALUES(@p0,@p1,@p2,0,@p2,'Opname',CURRENT_DATE(),CURRENT_TIME(),@p3,'Simpan')
                    """, kode, sistem, real, petugas);
                await db.ExecAsync($"UPDATE {Barang} SET stok=@p0 WHERE kode_brng=@p1", real, kode);
            }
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
        return await db.QueryAsync($"""
            SELECT o.tanggal,o.kode_brng,b.nama_brng,o.dasar,o.stok,o.`real`,o.selisih,o.nomihilang,o.keterangan
            FROM {Opname} o LEFT JOIN {Barang} b ON b.kode_brng=o.kode_brng
            WHERE o.tanggal BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',o.kode_brng,b.nama_brng,o.keterangan) LIKE @p2
            ORDER BY o.tanggal DESC,b.nama_brng LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }
}
