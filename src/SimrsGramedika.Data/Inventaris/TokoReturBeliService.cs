using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

public sealed record TokoBarangRetur(string Kode, string Nama, string Jenis, string Satuan, double Harga, double Stok);

/// <summary>Satu baris retur.</summary>
public sealed record TokoReturBeliBaris(string Kode, double Jumlah, double HargaRetur, string NoFaktur);

/// <summary>
/// Retur ke suplier barang toko (legacy TokoReturBeli): header + detail, stok berkurang, riwayat 'Retur Beli',
/// jurnal (kredit Retur_Beli_Toko, debit Kontra_Retur_Beli_Toko), satu transaksi. Harga beli yang dicatat adalah harga pokok (dasar) barang.
/// Beda dari Khanza: jumlah di atas stok ditolak saat simpan (Java hanya mengosongkan sel saat mengetik).
/// </summary>
public class TokoReturBeliService(DatabaseSettings settings)
{
    private const string Barang = "tokobarang", Header = "tokoreturbeli", Detail = "toko_detail_returbeli", Suplier = "tokosuplier", Riwayat = "toko_riwayat_barang";

    public static double Total(IEnumerable<TokoReturBeliBaris> baris) => baris.Where(b => b.Jumlah > 0).Sum(b => b.Jumlah * b.HargaRetur);

    public async Task<string> NomorBerikutnyaAsync(DateTime t)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_retur_beli,3),SIGNED)),0) FROM {Header} WHERE tgl_retur=@p0",
            "TRB" + t.ToString("yyyyMMdd"), 3, t.Date);
    }

    public async Task<List<(string Kode, string Nama)>> SuplierAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync($"SELECT kode_suplier,nama_suplier FROM {Suplier} ORDER BY nama_suplier"))
            .Select(r => (r.S("kode_suplier"), r.S("nama_suplier"))).ToList();
    }

    public async Task<List<TokoBarangRetur>> BarangAsync(string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        var like = "%" + (cari ?? "").Trim() + "%";
        var rows = await db.QueryAsync($"""
            SELECT kode_brng, nama_brng, COALESCE(jenis,'') AS jenis, kode_sat, dasar AS harga, stok FROM {Barang}
            WHERE status='1' AND (kode_brng LIKE @p0 OR nama_brng LIKE @p0 OR jenis LIKE @p0) ORDER BY nama_brng LIMIT 500
            """, like);
        return rows.Select(r => new TokoBarangRetur(r.S("kode_brng"), r.S("nama_brng"), r.S("jenis"), r.S("kode_sat"),
            Convert.ToDouble(r["harga"] ?? 0d), Convert.ToDouble(r["stok"] ?? 0d))).ToList();
    }

    /// <summary>Returns the new no_retur_beli. petugas = akses.getkode() recorded in riwayat and the journal text.</summary>
    public async Task<string> SimpanAsync(DateTime tanggal, string suplier, string nip, string catatan, IReadOnlyList<TokoReturBeliBaris> baris, string petugas)
    {
        if (string.IsNullOrWhiteSpace(suplier)) throw new ArgumentException("Suplier wajib diisi.");
        if (string.IsNullOrWhiteSpace(nip)) throw new ArgumentException("Petugas wajib diisi.");
        if (string.IsNullOrWhiteSpace(catatan)) throw new ArgumentException("Catatan wajib diisi.");
        if (catatan.Trim().Length > 40) throw new ArgumentException("Catatan maksimal 40 karakter.");
        var dipakai = baris.Where(b => b.Jumlah > 0).ToList();
        if (dipakai.Count == 0) throw new ArgumentException("Belum ada barang yang diretur.");
        if (dipakai.Any(b => b.HargaRetur < 0)) throw new ArgumentException("Harga retur tidak valid.");
        if (dipakai.GroupBy(b => b.Kode).Any(g => g.Count() > 1)) throw new ArgumentException("Satu barang hanya boleh satu baris per retur.");
        var ttl = Total(dipakai);
        if (ttl <= 0) throw new ArgumentException("Total retur harus lebih dari 0.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var no = await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_retur_beli,3),SIGNED)),0) FROM {Header} WHERE tgl_retur=@p0",
                "TRB" + tanggal.ToString("yyyyMMdd"), 3, tanggal.Date);
            await db.ExecAsync($"INSERT INTO {Header}(no_retur_beli,tgl_retur,nip,kode_suplier,catatan,total) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)",
                no, tanggal.Date, nip, suplier, catatan.Trim(), ttl);
            foreach (var l in dipakai)
            {
                var b = await db.FirstAsync($"SELECT nama_brng, kode_sat, dasar, stok FROM {Barang} WHERE kode_brng=@p0 FOR UPDATE", l.Kode)
                    ?? throw new InvalidOperationException($"Barang {l.Kode} tidak ditemukan.");
                var stok = Convert.ToDouble(b["stok"] ?? 0d);
                if (l.Jumlah > stok) throw new InvalidOperationException($"Stok {b.S("nama_brng")} tidak mencukupi ({stok} < {l.Jumlah}).");
                await db.ExecAsync($"INSERT INTO {Detail}(no_retur_beli,no_faktur,kode_brng,kode_sat,h_beli,h_retur,jml_retur,total) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)",
                    no, l.NoFaktur ?? "", l.Kode, b.S("kode_sat"), Convert.ToDouble(b["dasar"] ?? 0d), l.HargaRetur, l.Jumlah, l.Jumlah * l.HargaRetur);
                await db.ExecAsync($"""
                    INSERT INTO {Riwayat}(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
                    VALUES(@p0,@p1,0,@p2,@p3,'Retur Beli',CURRENT_DATE(),CURRENT_TIME(),@p4,'Simpan')
                    """, l.Kode, stok, l.Jumlah, stok - l.Jumlah, petugas);
                await db.ExecAsync($"UPDATE {Barang} SET stok=stok-@p0 WHERE kode_brng=@p1", l.Jumlah, l.Kode);
            }
            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no,
                "RETUR PEMBELIAN TOKO, OLEH " + petugas,
                [new(akun.GetValueOrDefault("Retur_Beli_Toko", ""), "RETUR PEMBELIAN", 0, ttl),
                 new(akun.GetValueOrDefault("Kontra_Retur_Beli_Toko", ""), "KONTRA RETUR PEMBELIAN", ttl, 0)]);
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
            SELECT h.no_retur_beli,h.tgl_retur,s.nama_suplier,p.nama AS petugas,h.catatan,x.no_faktur,x.kode_brng,b.nama_brng,x.jml_retur,x.h_retur,x.total,h.total AS total_retur
            FROM {Header} h JOIN {Detail} x ON x.no_retur_beli=h.no_retur_beli
            LEFT JOIN {Barang} b ON b.kode_brng=x.kode_brng LEFT JOIN {Suplier} s ON s.kode_suplier=h.kode_suplier LEFT JOIN petugas p ON p.nip=h.nip
            WHERE h.tgl_retur BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_retur_beli,h.catatan,s.nama_suplier,p.nama,x.no_faktur,x.kode_brng,b.nama_brng) LIKE @p2
            ORDER BY h.tgl_retur DESC,h.no_retur_beli DESC,b.nama_brng LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }
}
