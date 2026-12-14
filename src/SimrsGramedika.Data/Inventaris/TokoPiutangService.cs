using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

public sealed record TokoPiutangBaris(string Kode, double Jumlah, double Harga, double DiskonPersen);

public sealed record TokoPiutangHeader(DateTime Tanggal, string Nip, string NoMember, string Catatan, string JenisJual, double Ongkir, double UangMuka, DateTime TglTempo);

/// <summary>
/// Penjualan kredit toko (legacy TokoPiutang): nota piutang, detail, stok keluar, riwayat 'Piutang', dan jurnal
/// (debit Piutang_Toko, kredit Kontra_Piutang_Toko sebesar sisa piutang = tagihan - uang muka). Satu transaksi.
/// Beda dari Khanza (lebih akurat): uang muka tidak boleh melebihi tagihan, jatuh tempo tidak boleh sebelum tanggal nota,
/// dan nota yang lunas oleh uang muka tidak membuat jurnal bernilai nol.
/// </summary>
public class TokoPiutangService(DatabaseSettings settings)
{
    private readonly TokoPenjualanService _jual = new(settings);

    /// <summary>total baris = jumlah*harga - jumlah*harga*dis/100 (tanpa pembulatan); tagihan = total + ongkir; sisa = tagihan - uang muka.</summary>
    public static (double Subtotal, double Total, double Tagihan, double Sisa) Hitung(IEnumerable<TokoPiutangBaris> baris, double ongkir, double uangMuka)
    {
        double sub = 0, ttl = 0;
        foreach (var b in baris.Where(b => b.Jumlah > 0))
        {
            var s = b.Jumlah * b.Harga;
            sub += s;
            ttl += s - s * (b.DiskonPersen / 100);
        }
        return (sub, ttl, ttl + ongkir, ttl + ongkir - uangMuka);
    }

    public Task<string> NomorBerikutnyaAsync(DateTime t) => NomorAsync(t);

    private async Task<string> NomorAsync(DateTime t)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(nota_piutang,5),SIGNED)),0) FROM tokopiutang WHERE tgl_piutang=@p0",
            "TP" + t.ToString("yyyyMMdd"), 5, t.Date);
    }

    public async Task<List<(string Kode, string Nama)>> MemberAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT no_member,nama FROM tokomember ORDER BY nama")).Select(r => (r.S("no_member"), r.S("nama"))).ToList();
    }

    public Task<List<TokoJualBarang>> BarangAsync(string? cari, string jenisJual) => _jual.BarangAsync(cari, jenisJual);

    public async Task<string> SimpanAsync(TokoPiutangHeader h, IReadOnlyList<TokoPiutangBaris> baris, string petugas)
    {
        if (string.IsNullOrWhiteSpace(h.NoMember)) throw new ArgumentException("Member wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.Nip)) throw new ArgumentException("Petugas wajib diisi.");
        if (!TokoPenjualanService.JenisJual.Contains(h.JenisJual)) throw new ArgumentException("Jenis jual tidak dikenal.");
        if (h.Ongkir < 0 || h.UangMuka < 0) throw new ArgumentException("Ongkir dan uang muka tidak boleh negatif.");
        if (h.TglTempo.Date < h.Tanggal.Date) throw new ArgumentException("Jatuh tempo tidak boleh sebelum tanggal nota.");
        var dipakai = baris.Where(b => b.Jumlah > 0).ToList();
        if (dipakai.Count == 0) throw new ArgumentException("Belum ada barang yang dijual.");
        if (dipakai.Any(b => b.Harga < 0 || b.DiskonPersen < 0 || b.DiskonPersen > 100)) throw new ArgumentException("Harga atau diskon tidak valid.");
        if (dipakai.GroupBy(b => b.Kode).Any(g => g.Count() > 1)) throw new ArgumentException("Satu barang hanya boleh satu baris per nota.");
        var t = Hitung(dipakai, h.Ongkir, h.UangMuka);
        if (t.Total <= 0) throw new ArgumentException("Total piutang harus lebih dari 0.");
        if (h.UangMuka > t.Tagihan) throw new ArgumentException("Uang muka tidak boleh melebihi tagihan.");
        var catatan = (h.Catatan ?? "").Trim();
        if (catatan.Length > 40) catatan = catatan[..40];

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var nmMember = await db.StrAsync("SELECT nama FROM tokomember WHERE no_member=@p0", h.NoMember);
            if (string.IsNullOrEmpty(nmMember)) throw new InvalidOperationException($"Member {h.NoMember} tidak ditemukan.");
            var info = new Dictionary<string, Row>();
            foreach (var l in dipakai)
            {
                var b = await db.FirstAsync("SELECT nama_brng, kode_sat, stok, dasar FROM tokobarang WHERE kode_brng=@p0 FOR UPDATE", l.Kode)
                    ?? throw new InvalidOperationException($"Barang {l.Kode} tidak ditemukan.");
                var stok = Convert.ToDouble(b["stok"] ?? 0d);
                if (l.Jumlah > stok) throw new InvalidOperationException($"Stok {b.S("nama_brng")} tidak mencukupi (sisa {stok:0.##}).");
                info[l.Kode] = b;
            }
            var no = await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(nota_piutang,5),SIGNED)),0) FROM tokopiutang WHERE tgl_piutang=@p0",
                "TP" + h.Tanggal.ToString("yyyyMMdd"), 5, h.Tanggal.Date);
            await db.ExecAsync("""
                INSERT INTO tokopiutang(nota_piutang,tgl_piutang,nip,no_member,nm_member,catatan,jns_jual,ongkir,uangmuka,sisapiutang,tgltempo)
                VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10)
                """, no, h.Tanggal.Date, h.Nip, h.NoMember, nmMember, catatan, h.JenisJual, h.Ongkir, h.UangMuka, t.Sisa, h.TglTempo.Date);
            foreach (var l in dipakai)
            {
                var b = info[l.Kode];
                var sub = l.Jumlah * l.Harga;
                var besar = sub * (l.DiskonPersen / 100);
                var stok = Convert.ToDouble(b["stok"] ?? 0d);
                await db.ExecAsync("""
                    INSERT INTO toko_detail_piutang(nota_piutang,kode_brng,kode_sat,h_jual,h_beli,jumlah,subtotal,dis,bsr_dis,total)
                    VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9)
                    """, no, l.Kode, b.S("kode_sat"), l.Harga, Convert.ToDouble(b["dasar"] ?? 0d), l.Jumlah, sub, l.DiskonPersen, besar, sub - besar);
                await db.ExecAsync("""
                    INSERT INTO toko_riwayat_barang(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
                    VALUES(@p0,@p1,0,@p2,@p3,'Piutang',CURRENT_DATE(),CURRENT_TIME(),@p4,'Simpan')
                    """, l.Kode, stok, l.Jumlah, stok - l.Jumlah, petugas);
                await db.ExecAsync("UPDATE tokobarang SET stok=stok-@p0 WHERE kode_brng=@p1", l.Jumlah, l.Kode);
            }
            if (t.Sisa > 0)
            {
                var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
                await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, "PIUTANG TOKO / MINIMARKET / KOPERASI, OLEH " + petugas,
                [
                    new(akun.GetValueOrDefault("Piutang_Toko", ""), "PIUTANG TOKO", t.Sisa, 0),
                    new(akun.GetValueOrDefault("Kontra_Piutang_Toko", ""), "Persediaan Barang Toko", 0, t.Sisa),
                ]);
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
        return await db.QueryAsync("""
            SELECT h.nota_piutang,h.tgl_piutang,h.nm_member,p.nama AS petugas,h.jns_jual,x.kode_brng,b.nama_brng,x.jumlah,x.h_jual,x.dis,x.total,h.ongkir,h.uangmuka,h.sisapiutang,h.tgltempo
            FROM tokopiutang h JOIN toko_detail_piutang x ON x.nota_piutang=h.nota_piutang
            LEFT JOIN tokobarang b ON b.kode_brng=x.kode_brng LEFT JOIN petugas p ON p.nip=h.nip
            WHERE h.tgl_piutang BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.nota_piutang,h.nm_member,p.nama,x.kode_brng,b.nama_brng) LIKE @p2
            ORDER BY h.tgl_piutang DESC,h.nota_piutang DESC,b.nama_brng LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }
}
