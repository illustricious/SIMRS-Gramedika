using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

/// <summary>Barang toko yang bisa dijual: Harga sudah mengikuti jenis jual (distributor/grosir/retail), Dasar adalah harga pokok (HPP).</summary>
public sealed record TokoJualBarang(string Kode, string Nama, string Jenis, string Satuan, double Harga, double Stok, double Dasar);

/// <summary>Satu baris penjualan. Harga boleh diubah kasir (Khanza: kolom harga bisa diedit); Tambahan adalah biaya tambahan per baris.</summary>
public sealed record TokoJualBaris(string Kode, double Jumlah, double Harga, double DiskonPersen, double Tambahan);

public sealed record TokoJualHeader(DateTime Tanggal, string Nip, string NoMember, string Catatan, string JenisJual, double Ongkir, double PpnPersen, string NamaAkunBayar);

/// <summary>
/// Penjualan toko / minimarket / koperasi (legacy TokoPenjualan): nota, detail, stok keluar, riwayat 'Penjualan', dan jurnal
/// (debit akun bayar, kredit Penjualan_Toko sebesar tagihan; debit HPP_Barang_Toko, kredit Persediaan_Barang_Toko sebesar HPP).
/// Satu transaksi. Hitungan mengikuti Khanza: diskon baris = subtotal*dis/100 tanpa pembulatan, ppn = ppn%*total baris.
/// </summary>
public class TokoPenjualanService(DatabaseSettings settings)
{
    public static readonly string[] JenisJual = ["Distributor", "Grosir", "Retail"];

    /// <summary>total baris = jumlah*harga - diskon + tambahan; PPN dihitung dari jumlah total baris; tagihan = total + ppn + ongkir.</summary>
    public static (double Subtotal, double Total, double Ppn, double Tagihan, double Hpp) Hitung(
        IEnumerable<TokoJualBaris> baris, IReadOnlyDictionary<string, double>? dasar, double ppnPersen, double ongkir)
    {
        double sub = 0, ttl = 0, hpp = 0;
        foreach (var b in baris.Where(b => b.Jumlah > 0))
        {
            var s = b.Jumlah * b.Harga;
            sub += s;
            ttl += s - s * (b.DiskonPersen / 100) + b.Tambahan;
            if (dasar is not null && dasar.TryGetValue(b.Kode, out var d)) hpp += d * b.Jumlah;
        }
        var ppn = ppnPersen > 0 ? ppnPersen / 100 * ttl : 0;
        return (sub, ttl, ppn, ttl + ppn + ongkir, hpp);
    }

    public async Task<string> NomorBerikutnyaAsync(DateTime t)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(nota_jual,5),SIGNED)),0) FROM tokopenjualan WHERE tgl_jual=@p0",
            "TJ" + t.ToString("yyyyMMdd"), 5, t.Date);
    }

    /// <summary>Member toko, dan akun bayar beserta PPN-nya (Khanza memakai akun_bayar.ppn sebagai PPN awal).</summary>
    public async Task<(List<(string Kode, string Nama)> Member, List<(string Nama, double Ppn)> AkunBayar)> ReferensiAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        var mem = (await db.QueryAsync("SELECT no_member,nama FROM tokomember ORDER BY nama")).Select(r => (r.S("no_member"), r.S("nama"))).ToList();
        var akun = (await db.QueryAsync("SELECT nama_bayar,ppn FROM akun_bayar ORDER BY nama_bayar"))
            .Select(r => (r.S("nama_bayar"), Convert.ToDouble(r["ppn"] ?? 0d))).ToList();
        return (mem, akun);
    }

    /// <summary>Barang aktif yang masih ada stoknya (stok &gt; 0), seperti tampil() Java.</summary>
    public async Task<List<TokoJualBarang>> BarangAsync(string? cari, string jenisJual)
    {
        var kolom = jenisJual switch { "Distributor" => "distributor", "Grosir" => "grosir", "Retail" => "retail", _ => throw new ArgumentException("Jenis jual tidak dikenal.") };
        await using var db = await Db.OpenAsync(settings);
        var like = "%" + (cari ?? "").Trim() + "%";
        var rows = await db.QueryAsync($"""
            SELECT b.kode_brng, b.nama_brng, COALESCE(j.nm_jenis,'') AS nm_jenis, b.kode_sat, b.{kolom} AS harga, b.stok, b.dasar
            FROM tokobarang b LEFT JOIN tokojenisbarang j ON j.kd_jenis=b.jenis
            WHERE b.stok>0 AND b.status='1' AND (b.kode_brng LIKE @p0 OR b.nama_brng LIKE @p0 OR j.nm_jenis LIKE @p0)
            ORDER BY b.nama_brng LIMIT 500
            """, like);
        return rows.Select(r => new TokoJualBarang(r.S("kode_brng"), r.S("nama_brng"), r.S("nm_jenis"), r.S("kode_sat"),
            Convert.ToDouble(r["harga"] ?? 0d), Convert.ToDouble(r["stok"] ?? 0d), Convert.ToDouble(r["dasar"] ?? 0d))).ToList();
    }

    /// <summary>Mengembalikan nomor nota baru. petugas = kode login (akses.getkode) yang dicatat di riwayat dan jurnal.</summary>
    public async Task<string> SimpanAsync(TokoJualHeader h, IReadOnlyList<TokoJualBaris> baris, string petugas)
    {
        if (string.IsNullOrWhiteSpace(h.NoMember)) throw new ArgumentException("Member wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.Nip)) throw new ArgumentException("Petugas wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.NamaAkunBayar)) throw new ArgumentException("Akun bayar wajib diisi.");
        if (!JenisJual.Contains(h.JenisJual)) throw new ArgumentException("Jenis jual tidak dikenal.");
        if (h.Ongkir < 0 || h.PpnPersen < 0) throw new ArgumentException("Ongkir dan PPN tidak boleh negatif.");
        var dipakai = baris.Where(b => b.Jumlah > 0).ToList();
        if (dipakai.Count == 0) throw new ArgumentException("Belum ada barang yang dijual.");
        if (dipakai.Any(b => b.Harga < 0 || b.Tambahan < 0 || b.DiskonPersen < 0 || b.DiskonPersen > 100)) throw new ArgumentException("Harga, diskon, atau biaya tambahan tidak valid.");
        if (dipakai.GroupBy(b => b.Kode).Any(g => g.Count() > 1)) throw new ArgumentException("Satu barang hanya boleh satu baris per nota.");
        var catatan = (h.Catatan ?? "").Trim();
        if (catatan.Length > 40) catatan = catatan[..40];

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var akunBayar = await db.StrAsync("SELECT kd_rek FROM akun_bayar WHERE nama_bayar=@p0", h.NamaAkunBayar);
            if (string.IsNullOrEmpty(akunBayar)) throw new InvalidOperationException($"Akun bayar {h.NamaAkunBayar} belum punya rekening.");
            var nmMember = await db.StrAsync("SELECT nama FROM tokomember WHERE no_member=@p0", h.NoMember);
            if (string.IsNullOrEmpty(nmMember)) throw new InvalidOperationException($"Member {h.NoMember} tidak ditemukan.");

            // Kunci barang dulu, baru hitung HPP dari harga dasar yang tersimpan (bukan dari layar).
            var info = new Dictionary<string, Row>();
            var dasar = new Dictionary<string, double>();
            foreach (var l in dipakai)
            {
                var b = await db.FirstAsync("SELECT nama_brng, kode_sat, stok, dasar, status FROM tokobarang WHERE kode_brng=@p0 FOR UPDATE", l.Kode)
                    ?? throw new InvalidOperationException($"Barang {l.Kode} tidak ditemukan.");
                var stok = Convert.ToDouble(b["stok"] ?? 0d);
                if (l.Jumlah > stok) throw new InvalidOperationException($"Stok {b.S("nama_brng")} tidak mencukupi (sisa {stok:0.##}).");
                info[l.Kode] = b;
                dasar[l.Kode] = Convert.ToDouble(b["dasar"] ?? 0d);
            }
            var t = Hitung(dipakai, dasar, h.PpnPersen, h.Ongkir);
            if (t.Total <= 0) throw new ArgumentException("Total penjualan harus lebih dari 0.");

            var no = await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(nota_jual,5),SIGNED)),0) FROM tokopenjualan WHERE tgl_jual=@p0",
                "TJ" + h.Tanggal.ToString("yyyyMMdd"), 5, h.Tanggal.Date);
            await db.ExecAsync("""
                INSERT INTO tokopenjualan(nota_jual,tgl_jual,nip,no_member,nm_member,keterangan,jns_jual,ongkir,ppn,kd_rek,total,nama_bayar)
                VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11)
                """, no, h.Tanggal.Date, h.Nip, h.NoMember, nmMember, catatan, h.JenisJual, h.Ongkir, t.Ppn, akunBayar, t.Tagihan, h.NamaAkunBayar);
            foreach (var l in dipakai)
            {
                var b = info[l.Kode];
                var sub = l.Jumlah * l.Harga;
                var besar = sub * (l.DiskonPersen / 100);
                var total = sub - besar + l.Tambahan;
                var stok = Convert.ToDouble(b["stok"] ?? 0d);
                await db.ExecAsync("""
                    INSERT INTO toko_detail_jual(nota_jual,kode_brng,kode_sat,h_jual,h_beli,jumlah,subtotal,dis,bsr_dis,tambahan,total)
                    VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10)
                    """, no, l.Kode, b.S("kode_sat"), l.Harga, dasar[l.Kode], l.Jumlah, sub, l.DiskonPersen, besar, l.Tambahan, total);
                await db.ExecAsync("""
                    INSERT INTO toko_riwayat_barang(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
                    VALUES(@p0,@p1,0,@p2,@p3,'Penjualan',CURRENT_DATE(),CURRENT_TIME(),@p4,'Simpan')
                    """, l.Kode, stok, l.Jumlah, stok - l.Jumlah, petugas);
                await db.ExecAsync("UPDATE tokobarang SET stok=stok-@p0 WHERE kode_brng=@p1", l.Jumlah, l.Kode);
            }
            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
            List<JurnalLine> jurnal =
            [
                new(akun.GetValueOrDefault("Penjualan_Toko", ""), "PENJUALAN TOKO", 0, t.Tagihan),
                new(akunBayar, h.NamaAkunBayar, t.Tagihan, 0),
                new(akun.GetValueOrDefault("HPP_Barang_Toko", ""), "HPP Barang Toko", t.Hpp, 0),
                new(akun.GetValueOrDefault("Persediaan_Barang_Toko", ""), "Persediaan Barang Toko", 0, t.Hpp),
            ];
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, "PENJUALAN TOKO / MINIMARKET / KOPERASI, OLEH " + petugas, jurnal);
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
        return await db.QueryAsync("""
            SELECT h.nota_jual,h.tgl_jual,h.nm_member,p.nama AS petugas,h.jns_jual,x.kode_brng,b.nama_brng,x.jumlah,x.h_jual,x.dis,x.total,h.ongkir,h.ppn,h.total AS tagihan,h.nama_bayar
            FROM tokopenjualan h JOIN toko_detail_jual x ON x.nota_jual=h.nota_jual
            LEFT JOIN tokobarang b ON b.kode_brng=x.kode_brng LEFT JOIN petugas p ON p.nip=h.nip
            WHERE h.tgl_jual BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.nota_jual,h.nm_member,p.nama,x.kode_brng,b.nama_brng) LIKE @p2
            ORDER BY h.tgl_jual DESC,h.nota_jual DESC,b.nama_brng LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }
}
