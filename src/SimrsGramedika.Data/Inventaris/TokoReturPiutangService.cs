using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

/// <summary>Satu baris retur piutang: NotaPiutang adalah nota piutang asal; HargaRetur awalnya harga dasar barang (boleh diubah).</summary>
public sealed record TokoReturPiutangBaris(string Kode, string NotaPiutang, double Jumlah, double HargaRetur);

public sealed record TokoReturPiutangHeader(DateTime Tanggal, string Nip, string NoMember, string Catatan);

/// <summary>
/// Retur piutang toko (legacy TokoReturPiutang): barang kembali ke stok (riwayat 'Retur Piutang'), jurnal debit Retur_Piutang_Toko dan
/// kredit Kontra_Retur_Piutang_Toko sebesar total. Satu transaksi. Beda dari Khanza (lebih akurat): nota asal wajib ada, milik member itu,
/// dan memuat barangnya; Java menerima nota kosong dan menolak retur bila jumlah melebihi stok saat ini, padahal retur justru menambah stok.
/// </summary>
public class TokoReturPiutangService(DatabaseSettings settings)
{
    public static double Hitung(IEnumerable<TokoReturPiutangBaris> baris) => baris.Where(b => b.Jumlah > 0).Sum(b => b.Jumlah * b.HargaRetur);

    public async Task<string> NomorBerikutnyaAsync(DateTime t)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(no_retur_piutang,3),SIGNED)),0) FROM tokoreturpiutang WHERE tgl_retur=@p0",
            "TRP" + t.ToString("yyyyMMdd"), 3, t.Date);
    }

    public async Task<List<(string Kode, string Nama)>> MemberAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT no_member,nama FROM tokomember ORDER BY nama")).Select(r => (r.S("no_member"), r.S("nama"))).ToList();
    }

    /// <summary>Barang aktif; Harga = harga dasar (HPP) seperti kolom awal Java.</summary>
    public async Task<List<TokoJualBarang>> BarangAsync(string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        var like = "%" + (cari ?? "").Trim() + "%";
        var rows = await db.QueryAsync("""
            SELECT b.kode_brng, b.nama_brng, COALESCE(j.nm_jenis,'') AS nm_jenis, b.kode_sat, b.dasar, b.stok
            FROM tokobarang b LEFT JOIN tokojenisbarang j ON j.kd_jenis=b.jenis
            WHERE b.status='1' AND (b.kode_brng LIKE @p0 OR b.nama_brng LIKE @p0 OR j.nm_jenis LIKE @p0) ORDER BY b.nama_brng LIMIT 500
            """, like);
        return rows.Select(r => new TokoJualBarang(r.S("kode_brng"), r.S("nama_brng"), r.S("nm_jenis"), r.S("kode_sat"),
            Convert.ToDouble(r["dasar"] ?? 0d), Convert.ToDouble(r["stok"] ?? 0d), Convert.ToDouble(r["dasar"] ?? 0d))).ToList();
    }

    public async Task<string> SimpanAsync(TokoReturPiutangHeader h, IReadOnlyList<TokoReturPiutangBaris> baris, string petugas)
    {
        if (string.IsNullOrWhiteSpace(h.NoMember)) throw new ArgumentException("Member wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.Nip)) throw new ArgumentException("Petugas wajib diisi.");
        if (string.IsNullOrWhiteSpace(h.Catatan)) throw new ArgumentException("Catatan wajib diisi.");
        var dipakai = baris.Where(b => b.Jumlah > 0).ToList();
        if (dipakai.Count == 0) throw new ArgumentException("Belum ada barang yang diretur.");
        if (dipakai.Any(b => b.HargaRetur < 0)) throw new ArgumentException("Harga retur tidak valid.");
        if (dipakai.Any(b => string.IsNullOrWhiteSpace(b.NotaPiutang))) throw new ArgumentException("No. nota piutang asal wajib diisi untuk setiap barang.");
        if (dipakai.GroupBy(b => (b.Kode, b.NotaPiutang)).Any(g => g.Count() > 1)) throw new ArgumentException("Satu barang hanya boleh satu baris per nota.");
        var ttl = Hitung(dipakai);
        if (ttl <= 0) throw new ArgumentException("Total retur harus lebih dari 0.");
        var catatan = h.Catatan.Trim();
        if (catatan.Length > 40) catatan = catatan[..40];

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            if (string.IsNullOrEmpty(await db.StrAsync("SELECT no_member FROM tokomember WHERE no_member=@p0", h.NoMember)))
                throw new InvalidOperationException($"Member {h.NoMember} tidak ditemukan.");
            var no = await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(no_retur_piutang,3),SIGNED)),0) FROM tokoreturpiutang WHERE tgl_retur=@p0",
                "TRP" + h.Tanggal.ToString("yyyyMMdd"), 3, h.Tanggal.Date);
            await db.ExecAsync("INSERT INTO tokoreturpiutang(no_retur_piutang,tgl_retur,nip,no_member,catatan,total) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)",
                no, h.Tanggal.Date, h.Nip, h.NoMember, catatan, ttl);
            foreach (var l in dipakai)
            {
                var asal = await db.FirstAsync("""
                    SELECT p.no_member FROM tokopiutang p JOIN toko_detail_piutang d ON d.nota_piutang=p.nota_piutang WHERE p.nota_piutang=@p0 AND d.kode_brng=@p1
                    """, l.NotaPiutang, l.Kode) ?? throw new InvalidOperationException($"Nota {l.NotaPiutang} tidak ada atau tidak memuat barang {l.Kode}.");
                if (asal.S("no_member") != h.NoMember) throw new InvalidOperationException($"Nota {l.NotaPiutang} bukan milik member {h.NoMember}.");
                var b = await db.FirstAsync("SELECT kode_sat, stok, dasar FROM tokobarang WHERE kode_brng=@p0 FOR UPDATE", l.Kode)
                    ?? throw new InvalidOperationException($"Barang {l.Kode} tidak ditemukan.");
                var stok = Convert.ToDouble(b["stok"] ?? 0d);
                await db.ExecAsync("""
                    INSERT INTO toko_detail_returpiutang(no_retur_piutang,nota_piutang,kode_brng,kode_sat,h_piutang,h_retur,jml_retur,total)
                    VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)
                    """, no, l.NotaPiutang, l.Kode, b.S("kode_sat"), Convert.ToDouble(b["dasar"] ?? 0d), l.HargaRetur, l.Jumlah, l.Jumlah * l.HargaRetur);
                await db.ExecAsync("""
                    INSERT INTO toko_riwayat_barang(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
                    VALUES(@p0,@p1,@p2,0,@p3,'Retur Piutang',CURRENT_DATE(),CURRENT_TIME(),@p4,'Simpan')
                    """, l.Kode, stok, l.Jumlah, stok + l.Jumlah, petugas);
                await db.ExecAsync("UPDATE tokobarang SET stok=stok+@p0 WHERE kode_brng=@p1", l.Jumlah, l.Kode);
            }
            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, "RETUR PIUTANG TOKO, OLEH " + petugas,
            [
                new(akun.GetValueOrDefault("Retur_Piutang_Toko", ""), "RETUR PIUTANG", ttl, 0),
                new(akun.GetValueOrDefault("Kontra_Retur_Piutang_Toko", ""), "KONTRA RETUR PIUTANG", 0, ttl),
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
        return await db.QueryAsync("""
            SELECT h.no_retur_piutang,h.tgl_retur,m.nama AS member,p.nama AS petugas,h.catatan,x.nota_piutang,x.kode_brng,b.nama_brng,x.jml_retur,x.h_retur,x.total,h.total AS total_retur
            FROM tokoreturpiutang h JOIN toko_detail_returpiutang x ON x.no_retur_piutang=h.no_retur_piutang
            LEFT JOIN tokobarang b ON b.kode_brng=x.kode_brng LEFT JOIN tokomember m ON m.no_member=h.no_member LEFT JOIN petugas p ON p.nip=h.nip
            WHERE h.tgl_retur BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_retur_piutang,m.nama,p.nama,x.nota_piutang,x.kode_brng,b.nama_brng) LIKE @p2
            ORDER BY h.tgl_retur DESC,h.no_retur_piutang DESC,b.nama_brng LIMIT 1000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }
}
