using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Farmasi;

public sealed record ReturJualLine(string Nota, string Kode, string Nama, string KodeSat, string Satuan,
    double Terjual, double SudahDiretur, double Harga, double Stok, string Lokasi, string Batch = "", string Faktur = "")
{
    public double Sisa => Math.Max(0, Terjual - SudahDiretur);
}

public sealed record ReturJualItem(string Nota, string Kode, string KodeSat, double Harga, double Jumlah,
    string Batch = "", string Faktur = "");

/// <summary>Retur Jual Bebas lunas berdasarkan barang, batch dan faktur pada nota asal.</summary>
public sealed class ReturJualRepository(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Permission = "retur_dari_pembeli";

    public async Task<string> NomorBerikutnyaAsync(DateTime tanggal)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync("SELECT COALESCE(MAX(CAST(RIGHT(no_retur_jual,3) AS UNSIGNED)),0) FROM returjual WHERE tgl_retur=@p0",
            $"RJ{tanggal:yyyyMMdd}", 3, tanggal.Date);
    }

    public async Task<List<Row>> CariNotaAsync(string? cari)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT p.nota_jual,p.tgl_jual,p.no_rkm_medis,p.nm_pasien,p.kd_bangsal,b.nm_bangsal,
                   COALESCE(SUM(d.total),0) total
            FROM penjualan p JOIN detailjual d ON d.nota_jual=p.nota_jual
            LEFT JOIN bangsal b ON b.kd_bangsal=p.kd_bangsal
            WHERE p.jns_jual='Jual Bebas' AND p.status='Sudah Dibayar'
              AND COALESCE(p.ppn,0)=0 AND COALESCE(p.ongkir,0)=0
              AND NOT EXISTS (SELECT 1 FROM obat_racikan_jual x WHERE x.nota_jual=p.nota_jual)
              AND CONCAT_WS(' ',p.nota_jual,p.no_rkm_medis,p.nm_pasien) LIKE @p0
            GROUP BY p.nota_jual,p.tgl_jual,p.no_rkm_medis,p.nm_pasien,p.kd_bangsal,b.nm_bangsal
            ORDER BY p.tgl_jual DESC,p.nota_jual DESC LIMIT 300
            """, $"%{cari?.Trim()}%");
    }

    public async Task<List<ReturJualLine>> BarangNotaAsync(string nota)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        var rows = await db.QueryAsync("""
            SELECT d.nota_jual,d.kode_brng,b.nama_brng,d.kode_sat,COALESCE(s.satuan,'') satuan,d.jumlah,d.h_jual,
                   p.kd_bangsal,COALESCE(g.stok,0) stok,COALESCE(r.qty,0) sudah_retur,
                   d.dis,d.bsr_dis,d.tambahan,d.embalase,d.tuslah,d.no_batch,d.no_faktur
            FROM detailjual d JOIN penjualan p ON p.nota_jual=d.nota_jual
            JOIN databarang b ON b.kode_brng=d.kode_brng LEFT JOIN kodesatuan s ON s.kode_sat=d.kode_sat
            LEFT JOIN gudangbarang g ON g.kode_brng=d.kode_brng AND g.kd_bangsal=p.kd_bangsal
              AND g.no_batch=d.no_batch AND g.no_faktur=d.no_faktur
            LEFT JOIN (
                SELECT kode_brng,no_batch,no_faktur,SUM(jml_retur) qty FROM detreturjual
                WHERE nota_jual=@p0 GROUP BY kode_brng,no_batch,no_faktur
            ) r ON r.kode_brng=d.kode_brng AND r.no_batch=d.no_batch AND r.no_faktur=d.no_faktur
            WHERE d.nota_jual=@p0 AND p.jns_jual='Jual Bebas' AND p.status='Sudah Dibayar'
              AND COALESCE(p.ppn,0)=0 AND COALESCE(p.ongkir,0)=0
              AND NOT EXISTS (SELECT 1 FROM obat_racikan_jual x WHERE x.nota_jual=p.nota_jual)
            ORDER BY b.nama_brng,d.no_batch,d.no_faktur
            """, nota);
        if (rows.Any(AdaBiayaTambahan))
            throw new InvalidOperationException("Nota memiliki diskon atau biaya tambahan; proses retur melalui Khanza.");
        return rows.Select(r => new ReturJualLine(r.S("nota_jual"), r.S("kode_brng"), r.S("nama_brng"), r.S("kode_sat"),
            r.S("satuan"), r.D("jumlah"), r.D("sudah_retur"), r.D("h_jual"), r.D("stok"), r.S("kd_bangsal"),
            r.S("no_batch"), r.S("no_faktur")))
            .Where(x => x.Sisa > 0).ToList();
    }

    public async Task<List<Row>> DaftarAsync(DateTime from, DateTime to, string? cari)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT h.no_retur_jual,h.tgl_retur,h.no_rkm_medis,p.nm_pasien,pt.nama petugas,b.nm_bangsal,
                   COUNT(d.kode_brng) jumlah_item,SUM(d.subtotal) total
            FROM returjual h JOIN detreturjual d ON d.no_retur_jual=h.no_retur_jual
            LEFT JOIN pasien p ON p.no_rkm_medis=h.no_rkm_medis LEFT JOIN petugas pt ON pt.nip=h.nip
            LEFT JOIN bangsal b ON b.kd_bangsal=h.kd_bangsal
            WHERE h.tgl_retur BETWEEN @p0 AND @p1
              AND CONCAT_WS(' ',h.no_retur_jual,h.no_rkm_medis,p.nm_pasien,pt.nama,b.nm_bangsal) LIKE @p2
            GROUP BY h.no_retur_jual,h.tgl_retur,h.no_rkm_medis,p.nm_pasien,pt.nama,b.nm_bangsal
            ORDER BY h.tgl_retur DESC,h.no_retur_jual DESC LIMIT 3000
            """, from.Date, to.Date, $"%{cari?.Trim()}%");
    }

    public async Task SimpanAsync(string noRetur, DateTime tanggal, string nip, string nota,
        IReadOnlyList<ReturJualItem> items)
    {
        PastikanIzin();
        noRetur = noRetur.Trim();
        var clean = items.Where(x => x.Jumlah > 0).ToList();
        if (noRetur.Length == 0 || nip.Length == 0 || nota.Length == 0 || clean.Count == 0)
            throw new ArgumentException("Nomor retur, petugas, nota asal, dan minimal satu jumlah retur wajib diisi.");
        if (items.Any(x => !double.IsFinite(x.Jumlah) || x.Jumlah < 0) ||
            clean.Any(x => x.Nota != nota || (x.Batch.Length == 0) != (x.Faktur.Length == 0)) ||
            clean.Select(x => (x.Kode.ToUpperInvariant(), x.Batch.ToUpperInvariant(), x.Faktur.ToUpperInvariant())).Distinct().Count() != clean.Count)
            throw new ArgumentException("Item retur harus berasal dari nota yang dipilih dan tidak boleh ganda.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var sale = await db.FirstAsync("""
            SELECT no_rkm_medis,kd_bangsal FROM penjualan
            WHERE nota_jual=@p0 AND jns_jual='Jual Bebas' AND status='Sudah Dibayar'
              AND COALESCE(ppn,0)=0 AND COALESCE(ongkir,0)=0 FOR UPDATE
            """, nota)
            ?? throw new InvalidOperationException("Nota asal tidak ditemukan, belum lunas, atau bukan Jual Bebas.");
        if (await db.CountAsync("SELECT COUNT(*) FROM obat_racikan_jual WHERE nota_jual=@p0", nota) != 0)
            throw new InvalidOperationException("Retur nota racikan diproses melalui Khanza.");
        var rm = sale.S("no_rkm_medis");
        var lokasi = sale.S("kd_bangsal");
        if (await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0 AND status='1'", nip) != 1)
            throw new InvalidOperationException("Petugas tidak aktif atau tidak ditemukan.");
        if (await db.CountAsync("SELECT COUNT(*) FROM returjual WHERE no_retur_jual=@p0", noRetur) > 0)
            throw new InvalidOperationException($"Nomor retur {noRetur} sudah digunakan.");

        var account = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
        var returAccount = account.GetValueOrDefault("Retur_Dari_pembeli", "");
        var contraAccount = account.GetValueOrDefault("Kontra_Retur_Dari_Pembeli", "");
        if (returAccount.Length == 0 || contraAccount.Length == 0)
            throw new InvalidOperationException("Rekening Retur Dari Pembeli belum diatur pada set_akun.");
        await db.ExecAsync("INSERT INTO returjual(no_retur_jual,tgl_retur,nip,no_rkm_medis,kd_bangsal) VALUES(@p0,@p1,@p2,@p3,@p4)",
            noRetur, tanggal.Date, nip, rm, lokasi);
        double total = 0;
        var now = (await db.FirstAsync("SELECT NOW() waktu"))!.Dt("waktu")!.Value;
        foreach (var item in clean.OrderBy(x => x.Kode, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(x => x.Batch, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Faktur, StringComparer.OrdinalIgnoreCase))
        {
            var sumber = await db.QueryAsync("""
                SELECT kode_sat,jumlah,h_jual,dis,bsr_dis,tambahan,embalase,tuslah FROM detailjual
                WHERE nota_jual=@p0 AND kode_brng=@p1 AND no_batch=@p2 AND no_faktur=@p3 FOR UPDATE
                """, nota, item.Kode, item.Batch, item.Faktur);
            if (sumber.Count != 1 || AdaBiayaTambahan(sumber[0]))
                throw new InvalidOperationException($"Rincian asal {item.Kode} dan batchnya tidak tunggal atau memiliki biaya tambahan.");
            var sold = sumber[0];
            var previousRows = await db.QueryAsync("""
                SELECT jml_retur FROM detreturjual WHERE nota_jual=@p0 AND kode_brng=@p1 AND no_batch=@p2 AND no_faktur=@p3 FOR UPDATE
                """, nota, item.Kode, item.Batch, item.Faktur);
            var already = previousRows.Sum(x => x.D("jml_retur"));
            if (item.Jumlah > sold.D("jumlah") - already || item.Harga != sold.D("h_jual"))
                throw new InvalidOperationException($"Jumlah atau harga retur {item.Kode} melebihi sisa barang pada nota.");
            var stock = await KunciStokAsync(db, item.Kode, lokasi, item.Batch, item.Faktur);
            var before = stock?.D("stok") ?? 0;
            var after = before + item.Jumlah;
            await UbahSisaBatchAsync(db, item.Kode, item.Batch, item.Faktur, item.Jumlah);
            await db.ExecAsync("""
                INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur) VALUES(@p0,@p1,@p2,@p3,@p4)
                ON DUPLICATE KEY UPDATE stok=stok+@p2
                """, item.Kode, lokasi, item.Jumlah, item.Batch, item.Faktur);
            var subtotal = item.Harga * item.Jumlah;
            await db.ExecAsync("INSERT INTO detreturjual(no_retur_jual,nota_jual,kode_brng,kode_sat,jml_jual,h_jual,jml_retur,h_retur,subtotal,no_batch,no_faktur) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p5,@p7,@p8,@p9)",
                noRetur, nota, item.Kode, sold["kode_sat"], sold.D("jumlah"), sold.D("h_jual"), item.Jumlah, subtotal, item.Batch, item.Faktur);
            await db.ExecAsync("""
                INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan)
                VALUES(@p0,@p1,@p2,0,@p3,'Retur Jual',@p4,@p5,@p6,@p7,'Simpan',@p8,@p9,@p10)
                """, item.Kode, before, item.Jumlah, after, tanggal.Date, now.TimeOfDay, user.KodeLegacy, lokasi, item.Batch, item.Faktur, $"{noRetur} {nota} {rm}");
            total += subtotal;
        }
        if (total <= 0) throw new InvalidOperationException("Nilai retur harus lebih dari nol.");
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, noRetur, $"RETUR PENJUALAN DI {lokasi}, OLEH {user.KodeLegacy}",
            [new(returAccount, "RETUR PENJUALAN", 0, total), new(contraAccount, "KAS DI TANGAN", total, 0)]);
        await db.CommitAsync();
    }

    public async Task HapusAsync(string noRetur, string petugasKode)
    {
        PastikanIzin();
        if (!user.IsAdminUtama) throw new InvalidOperationException("Pembatalan retur hanya boleh dilakukan Admin Utama.");
        var no = noRetur.Trim();
        if (no.Length == 0) throw new ArgumentException("Pilih dokumen retur yang akan dibatalkan.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var header = await db.FirstAsync("SELECT kd_bangsal FROM returjual WHERE no_retur_jual=@p0 FOR UPDATE", no)
            ?? throw new InvalidOperationException("Dokumen retur sudah tidak ada.");
        var lokasi = header.S("kd_bangsal");
        var lines = await db.QueryAsync("""
            SELECT kode_brng,jml_retur,no_batch,no_faktur FROM detreturjual WHERE no_retur_jual=@p0
            ORDER BY kode_brng,no_batch,no_faktur FOR UPDATE
            """, no);
        if (lines.Count == 0) throw new InvalidOperationException("Rincian retur kosong; pembatalan dihentikan.");
        if (lines.Any(x => (x.S("no_batch").Length == 0) != (x.S("no_faktur").Length == 0) || x.D("jml_retur") <= 0))
            throw new InvalidOperationException("Rincian retur tidak lengkap atau mengandung jumlah yang tidak valid.");

        var jurnal = await db.FirstAsync("""
            SELECT no_jurnal FROM jurnal WHERE no_bukti=@p0 AND keterangan LIKE 'RETUR PENJUALAN%'
            ORDER BY tgl_jurnal DESC,jam_jurnal DESC,no_jurnal DESC LIMIT 1 FOR UPDATE
            """, no) ?? throw new InvalidOperationException("Jurnal retur asal tidak ditemukan; rekonsiliasi dahulu di Khanza.");
        var akunAsal = await db.QueryAsync("SELECT kd_rek,debet,kredit FROM detailjurnal WHERE no_jurnal=@p0 FOR UPDATE", jurnal.S("no_jurnal"));
        var total = Convert.ToDouble(await db.ScalarAsync("SELECT COALESCE(SUM(subtotal),0) FROM detreturjual WHERE no_retur_jual=@p0", no) ?? 0d);
        if (akunAsal.Count == 0 || Math.Abs(akunAsal.Sum(x => x.D("debet")) - total) > 0.01
            || Math.Abs(akunAsal.Sum(x => x.D("kredit")) - total) > 0.01)
            throw new InvalidOperationException("Jurnal asal tidak cocok dengan nilai retur; rekonsiliasi dahulu di Khanza.");

        var now = (await db.FirstAsync("SELECT NOW() waktu"))!.Dt("waktu")!.Value;
        foreach (var line in lines)
        {
            var qty = line.D("jml_retur");
            var kode = line.S("kode_brng");
            var batch = line.S("no_batch");
            var faktur = line.S("no_faktur");
            var stock = await KunciStokAsync(db, kode, lokasi, batch, faktur);
            if (stock is null || stock.D("stok") < qty)
                throw new InvalidOperationException($"Stok {line.S("kode_brng")} tidak cukup untuk membatalkan retur.");
            var after = stock.D("stok") - qty;
            await UbahSisaBatchAsync(db, kode, batch, faktur, -qty);
            await db.ExecAsync("""
                UPDATE gudangbarang SET stok=@p0 WHERE kode_brng=@p1 AND kd_bangsal=@p2 AND no_batch=@p3 AND no_faktur=@p4
                """, after, kode, lokasi, batch, faktur);
            await db.ExecAsync("""
                INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan)
                VALUES(@p0,@p1,0,@p2,@p3,'Retur Jual',@p4,@p5,@p6,@p7,'Hapus',@p8,@p9,@p10)
                """, kode, stock.D("stok"), qty, after, now.Date, now.TimeOfDay, petugasKode, lokasi, batch, faktur, no);
        }

        await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, $"BATAL RETUR PENJUALAN DI {lokasi}, OLEH {user.KodeLegacy}",
            akunAsal.Select(x => new JurnalLine(x.S("kd_rek"), "Pembatalan Retur Penjualan", x.D("kredit"), x.D("debet"))));
        await db.ExecAsync("DELETE FROM returjual WHERE no_retur_jual=@p0", no);
        await db.CommitAsync();
    }

    private static bool AdaBiayaTambahan(Row r) =>
        r.D("dis") != 0 || r.D("bsr_dis") != 0 || r.D("tambahan") != 0 || r.D("embalase") != 0 || r.D("tuslah") != 0;

    private static Task<Row?> KunciStokAsync(Db db, string kode, string lokasi, string batch, string faktur) =>
        db.FirstAsync("""
            SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3 FOR UPDATE
            """, kode, lokasi, batch, faktur);

    private static async Task UbahSisaBatchAsync(Db db, string kode, string batch, string faktur, double jumlah)
    {
        if (batch.Length == 0) return;
        if (await db.ExecAsync("""
                UPDATE data_batch SET sisa=sisa+@p0 WHERE kode_brng=@p1 AND no_batch=@p2 AND no_faktur=@p3
                    AND sisa IS NOT NULL AND sisa+@p0>=0
                """, jumlah, kode, batch, faktur) != 1)
            throw new InvalidOperationException($"Batch {batch} faktur {faktur} untuk {kode} tidak ditemukan atau sisanya tidak cukup.");
    }

    private void PastikanIzin()
    {
        if (!user.HasPermission(Permission)) throw new InvalidOperationException("Akun tidak memiliki hak retur dari pembeli.");
    }
}
