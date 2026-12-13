using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

/// <summary>One hibah line: barang, quantity and the value per unit given by the donor.</summary>
public sealed record LogistikHibahBaris(string Kode, double Jumlah, double HargaHibah);

/// <summary>
/// Hibah barang non medis / dapur (legacy IPSRSHibah, DapurHibah): header + detail, stock raised, riwayat 'Hibah',
/// journal (debit Hibah_*, credit Kontra_Hibah_*), one transaction. Non medis accounts come from set_akun, dapur from set_akun2.
/// </summary>
public class LogistikHibahService(DatabaseSettings settings, LogistikGudang gudang)
{
    private bool Dapur => gudang == LogistikGudang.Dapur;
    private string Prefix => Dapur ? "dapur" : "ipsrs";
    private string Barang => Prefix + "barang";
    private string Header => Prefix + "_hibah";
    private string Detail => Prefix + "_detail_hibah";
    private string Riwayat => Dapur ? "dapur_riwayat_barang" : "ipsrs_riwayat_barang";

    public static double Total(IEnumerable<LogistikHibahBaris> baris) => baris.Where(b => b.Jumlah > 0).Sum(b => b.Jumlah * b.HargaHibah);

    public async Task<string> NomorBerikutnyaAsync(DateTime t)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_hibah,3),SIGNED)),0) FROM {Header} WHERE tgl_hibah=@p0",
            (Dapur ? "HD" : "HN") + t.ToString("yyyyMMdd"), 3, t.Date);
    }

    /// <summary>Asal hibah (pemberi), shared by both warehouses.</summary>
    public async Task<List<(string Kode, string Nama)>> PemberiAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT kode_pemberi,nama_pemberi FROM pemberihibah ORDER BY nama_pemberi"))
            .Select(r => (r.S("kode_pemberi"), r.S("nama_pemberi"))).ToList();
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

    /// <summary>Returns the new no_hibah. petugas = akses.getkode() recorded in riwayat and the journal text.</summary>
    public async Task<string> SimpanAsync(DateTime tanggal, string pemberi, string nip, string keterangan, IReadOnlyList<LogistikHibahBaris> baris, string petugas)
    {
        if (string.IsNullOrWhiteSpace(pemberi)) throw new ArgumentException("Asal hibah wajib diisi.");
        if (string.IsNullOrWhiteSpace(nip)) throw new ArgumentException("Petugas wajib diisi.");
        if (string.IsNullOrWhiteSpace(keterangan)) throw new ArgumentException("Keterangan wajib diisi.");
        if (keterangan.Trim().Length > 100) throw new ArgumentException("Keterangan maksimal 100 karakter.");
        var dipakai = baris.Where(b => b.Jumlah > 0).ToList();
        if (dipakai.Count == 0) throw new ArgumentException("Belum ada barang yang dihibahkan.");
        if (dipakai.Any(b => b.HargaHibah < 0)) throw new ArgumentException("Harga hibah tidak valid.");
        if (dipakai.GroupBy(b => b.Kode).Any(g => g.Count() > 1)) throw new ArgumentException("Satu barang hanya boleh satu baris per hibah.");
        var ttl = Total(dipakai);
        if (ttl <= 0) throw new ArgumentException("Total hibah harus lebih dari 0.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var no = await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_hibah,3),SIGNED)),0) FROM {Header} WHERE tgl_hibah=@p0",
                (Dapur ? "HD" : "HN") + tanggal.ToString("yyyyMMdd"), 3, tanggal.Date);
            await db.ExecAsync($"INSERT INTO {Header}(no_hibah,kode_pemberi,nip,tgl_hibah,totalhibah,keterangan) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)",
                no, pemberi, nip, tanggal.Date, ttl, keterangan.Trim());
            foreach (var l in dipakai)
            {
                var b = await db.FirstAsync($"SELECT kode_sat, stok FROM {Barang} WHERE kode_brng=@p0 FOR UPDATE", l.Kode)
                    ?? throw new InvalidOperationException($"Barang {l.Kode} tidak ditemukan.");
                var stok = Convert.ToDouble(b["stok"] ?? 0d);
                await db.ExecAsync($"INSERT INTO {Detail}(no_hibah,kode_brng,kode_sat,jumlah,h_hibah,subtotalhibah) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)",
                    no, l.Kode, b.S("kode_sat"), l.Jumlah, l.HargaHibah, l.Jumlah * l.HargaHibah);
                await db.ExecAsync($"""
                    INSERT INTO {Riwayat}(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
                    VALUES(@p0,@p1,@p2,0,@p3,'Hibah',CURRENT_DATE(),CURRENT_TIME(),@p4,'Simpan')
                    """, l.Kode, stok, l.Jumlah, stok + l.Jumlah, petugas);
                await db.ExecAsync($"UPDATE {Barang} SET stok=stok+@p0 WHERE kode_brng=@p1", l.Jumlah, l.Kode);
            }
            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, Dapur ? "set_akun2" : "set_akun");
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no,
                (Dapur ? "HIBAH BARANG DAPUR" : "HIBAH BARANG NON MEDIS") + ", OLEH " + petugas,
                [new(akun.GetValueOrDefault(Dapur ? "Hibah_Dapur" : "Hibah_Non_Medis", ""), Dapur ? "PERSEDIAAN BARANG DAPUR" : "PERSEDIAAN BARANG NON MEDIS", ttl, 0),
                 new(akun.GetValueOrDefault(Dapur ? "Kontra_Hibah_Dapur" : "Kontra_Hibah_Non_Medis", ""), "PENDAPATAN HIBAH", 0, ttl)]);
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
            SELECT h.no_hibah,h.tgl_hibah,s.nama_pemberi,p.nama AS petugas,h.keterangan,x.kode_brng,b.nama_brng,x.jumlah,x.h_hibah,x.subtotalhibah,h.totalhibah
            FROM {Header} h JOIN {Detail} x ON x.no_hibah=h.no_hibah
            LEFT JOIN {Barang} b ON b.kode_brng=x.kode_brng LEFT JOIN pemberihibah s ON s.kode_pemberi=h.kode_pemberi LEFT JOIN petugas p ON p.nip=h.nip
            WHERE h.tgl_hibah BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_hibah,h.keterangan,s.nama_pemberi,p.nama,x.kode_brng,b.nama_brng) LIKE @p2
            ORDER BY h.tgl_hibah DESC,h.no_hibah DESC,b.nama_brng LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }
}
