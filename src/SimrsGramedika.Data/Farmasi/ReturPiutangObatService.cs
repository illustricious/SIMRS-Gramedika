using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Farmasi;

/// <summary>Satu baris nota piutang obat yang bisa diretur: sisa = jumlah nota dikurangi retur sebelumnya.</summary>
public sealed record ReturPiutangRincian(string Nota, string Kode, string Nama, string KodeSat, string Satuan, string NoBatch, string NoFaktur,
    double JumlahPiutang, double HargaPiutang, double SudahRetur)
{
    public double Sisa => Math.Max(0, JumlahPiutang - SudahRetur);
}

public sealed record ReturPiutangBaris(string Nota, string Kode, string NoBatch, string NoFaktur, double Jumlah, double HargaRetur);

public sealed record ReturPiutangHeader(DateTime Tanggal, string Nip, string NoRm, string KdBangsal);

/// <summary>
/// Retur Piutang Obat &amp; BHP (DlgReturPiutang dan DlgCariReturPiutang): barang kembali ke stok depo, riwayat 'Retur Piutang', batch,
/// dan jurnal Retur_Piutang_Obat / Kontra_Retur_Piutang_Obat. Beda dari Java: obat dipilih dari rincian nota piutang pasien itu (nota, batch,
/// dan harga asal terisi dan diperiksa), jumlah retur tidak boleh melebihi sisa nota, satu transaksi, dan batal dibuat dari jurnal asal
/// serta ditolak bila stok depo sudah terpakai.
/// </summary>
public sealed class ReturPiutangObatService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "retur_piutang_pasien";
    private bool Batch => settings.AktifkanBatchObat;

    public static double Total(IEnumerable<ReturPiutangBaris> baris) => baris.Where(b => b.Jumlah > 0).Sum(b => b.Jumlah * b.HargaRetur);

    public async Task<(List<(string Kode, string Nama)> Petugas, List<(string Kode, string Nama)> Lokasi)> ReferensiAsync()
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        var petugas = (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama")).Select(r => (r.S("nip"), r.S("nama"))).ToList();
        var lokasi = (await db.QueryAsync("SELECT kd_bangsal,nm_bangsal FROM bangsal WHERE status='1' ORDER BY nm_bangsal")).Select(r => (r.S("kd_bangsal"), r.S("nm_bangsal"))).ToList();
        return (petugas, lokasi);
    }

    public async Task<string> NomorBerikutnyaAsync(DateTime t)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(no_retur_piutang,3),SIGNED)),0) FROM returpiutang WHERE tgl_retur=@p0",
            "RP" + t.ToString("yyMMdd"), 3, t.Date);
    }

    public async Task<List<Row>> NotaPasienAsync(string noRm)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT nota_piutang,tgl_piutang,sisapiutang,kd_bangsal FROM piutang WHERE no_rkm_medis=@p0 ORDER BY tgl_piutang DESC,nota_piutang DESC LIMIT 300
            """, noRm);
    }

    public async Task<List<ReturPiutangRincian>> RincianAsync(string nota)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("""
            SELECT d.nota_piutang,d.kode_brng,b.nama_brng,d.kode_sat,s.satuan,d.no_batch,d.no_faktur,d.jumlah,
                   IF(d.jumlah>0,d.total/d.jumlah,d.h_jual) AS harga,
                   IFNULL((SELECT SUM(x.jml_retur) FROM detreturpiutang x WHERE x.nota_piutang=d.nota_piutang AND x.kode_brng=d.kode_brng
                           AND x.no_batch=d.no_batch AND x.no_faktur=d.no_faktur),0) AS sudah
            FROM detailpiutang d JOIN databarang b ON b.kode_brng=d.kode_brng LEFT JOIN kodesatuan s ON s.kode_sat=d.kode_sat
            WHERE d.nota_piutang=@p0 ORDER BY b.nama_brng
            """, nota)).Select(r => new ReturPiutangRincian(r.S("nota_piutang"), r.S("kode_brng"), r.S("nama_brng"), r.S("kode_sat"), r.S("satuan"),
            r.S("no_batch"), r.S("no_faktur"), r.D("jumlah"), r.D("harga"), r.D("sudah"))).ToList();
    }

    public async Task<string> SimpanAsync(ReturPiutangHeader h, IReadOnlyList<ReturPiutangBaris> baris)
    {
        PastikanIzin();
        if (h.NoRm.Length == 0 || h.Nip.Length == 0 || h.KdBangsal.Length == 0) throw new ArgumentException("Pasien, petugas, dan lokasi wajib dipilih.");
        var dipakai = baris.Where(b => b.Jumlah > 0).ToList();
        if (dipakai.Count == 0) throw new ArgumentException("Belum ada obat yang diretur.");
        if (dipakai.Any(b => b.HargaRetur < 0 || double.IsNaN(b.HargaRetur))) throw new ArgumentException("Harga retur tidak valid.");
        if (dipakai.GroupBy(b => (b.Nota, b.Kode, b.NoBatch, b.NoFaktur)).Any(g => g.Count() > 1)) throw new ArgumentException("Obat, nota, dan batch yang sama muncul lebih dari sekali.");
        var total = Total(dipakai);
        if (total <= 0) throw new ArgumentException("Total retur harus lebih dari 0.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            if (await db.CountAsync("SELECT COUNT(*) FROM pasien WHERE no_rkm_medis=@p0", h.NoRm) != 1) throw new InvalidOperationException("Pasien tidak ditemukan.");
            if (await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0 AND status='1'", h.Nip) != 1) throw new InvalidOperationException("Petugas tidak valid.");
            var lokasi = await db.StrAsync("SELECT nm_bangsal FROM bangsal WHERE kd_bangsal=@p0 AND status='1'", h.KdBangsal);
            if (lokasi.Length == 0) throw new InvalidOperationException("Lokasi tidak valid.");
            var pasien = await db.StrAsync("SELECT nm_pasien FROM pasien WHERE no_rkm_medis=@p0", h.NoRm);
            var no = await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(no_retur_piutang,3),SIGNED)),0) FROM returpiutang WHERE tgl_retur=@p0",
                "RP" + h.Tanggal.ToString("yyMMdd"), 3, h.Tanggal.Date);
            await db.ExecAsync("INSERT INTO returpiutang(no_retur_piutang,tgl_retur,nip,no_rkm_medis,kd_bangsal) VALUES(@p0,@p1,@p2,@p3,@p4)",
                no, h.Tanggal.Date, h.Nip, h.NoRm, h.KdBangsal);

            foreach (var l in dipakai.OrderBy(x => x.Kode).ThenBy(x => x.NoBatch).ThenBy(x => x.NoFaktur))
            {
                var asal = await db.FirstAsync("""
                    SELECT d.kode_sat,d.jumlah,d.h_jual,d.no_batch,d.no_faktur,
                           IFNULL((SELECT SUM(x.jml_retur) FROM detreturpiutang x WHERE x.nota_piutang=d.nota_piutang AND x.kode_brng=d.kode_brng
                                   AND x.no_batch=d.no_batch AND x.no_faktur=d.no_faktur),0) AS sudah
                    FROM piutang p JOIN detailpiutang d ON d.nota_piutang=p.nota_piutang
                    WHERE p.nota_piutang=@p0 AND p.no_rkm_medis=@p1 AND d.kode_brng=@p2 AND d.no_batch=@p3 AND d.no_faktur=@p4 FOR UPDATE
                    """, l.Nota, h.NoRm, l.Kode, l.NoBatch, l.NoFaktur)
                    ?? throw new InvalidOperationException($"Nota {l.Nota} bukan milik pasien ini atau tidak memuat obat {l.Kode} batch {l.NoBatch}.");
                if (l.Jumlah > asal.D("jumlah") - asal.D("sudah") + 0.000001)
                    throw new InvalidOperationException($"Retur {l.Kode} {l.Jumlah:0.##} melebihi sisa nota {asal.D("jumlah") - asal.D("sudah"):0.##}.");
                var gBatch = Batch ? l.NoBatch : ""; var gFaktur = Batch ? l.NoFaktur : "";
                await db.ExecAsync("""
                    INSERT INTO detreturpiutang(no_retur_piutang,nota_piutang,kode_brng,kode_sat,jml_piutang,h_piutang,jml_retur,h_retur,subtotal,no_batch,no_faktur)
                    VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10)
                    """, no, l.Nota, l.Kode, asal.S("kode_sat"), asal.D("jumlah"), asal.D("h_jual"), l.Jumlah, l.HargaRetur, l.Jumlah * l.HargaRetur, l.NoBatch, l.NoFaktur);
                if (Batch && await db.ExecAsync("UPDATE data_batch SET sisa=sisa+@p0 WHERE no_batch=@p1 AND kode_brng=@p2 AND no_faktur=@p3", l.Jumlah, l.NoBatch, l.Kode, l.NoFaktur) != 1)
                    throw new InvalidOperationException($"Batch {l.NoBatch} {l.Kode} tidak ditemukan.");
                var stok = await db.FirstAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3 FOR UPDATE",
                    l.Kode, h.KdBangsal, gBatch, gFaktur);
                var awal = stok?.D("stok") ?? 0;
                await db.ExecAsync("""
                    INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur) VALUES(@p0,@p1,@p2,@p3,@p4) ON DUPLICATE KEY UPDATE stok=stok+@p2
                    """, l.Kode, h.KdBangsal, l.Jumlah, gBatch, gFaktur);
                await db.ExecAsync("""
                    INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan)
                    VALUES(@p0,@p1,@p2,0,@p3,'Retur Piutang',@p4,CURRENT_TIME(),@p5,@p6,'Simpan',@p7,@p8,@p9)
                    """, l.Kode, awal, l.Jumlah, awal + l.Jumlah, h.Tanggal.Date, user.KodeLegacy ?? "", h.KdBangsal, gBatch, gFaktur, $"{no} {h.NoRm} {pasien}");
            }

            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, $"RETUR PIUTANG DI {lokasi.ToUpperInvariant()}, OLEH {user.KodeLegacy}",
            [
                new(akun.GetValueOrDefault("Retur_Piutang_Obat", ""), "RETUR PIUTANG", total, 0),
                new(akun.GetValueOrDefault("Kontra_Retur_Piutang_Obat", ""), "KAS DI TANGAN", 0, total),
            ]);
            await db.CommitAsync();
            return no;
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public async Task HapusAsync(string noRetur)
    {
        PastikanIzin();
        var no = noRetur.Trim();
        if (no.Length == 0) throw new ArgumentException("Pilih retur yang akan dibatalkan.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var header = await db.FirstAsync("SELECT kd_bangsal FROM returpiutang WHERE no_retur_piutang=@p0 FOR UPDATE", no)
                ?? throw new InvalidOperationException("Retur sudah tidak ada.");
            var lokasi = header.S("kd_bangsal");
            var lines = await db.QueryAsync("SELECT kode_brng,jml_retur,subtotal,no_batch,no_faktur FROM detreturpiutang WHERE no_retur_piutang=@p0 FOR UPDATE", no);
            if (lines.Count == 0) throw new InvalidOperationException("Rincian retur kosong; pembatalan dihentikan.");
            var total = lines.Sum(x => x.D("subtotal"));
            var jurnal = await db.FirstAsync("""
                SELECT no_jurnal FROM jurnal WHERE no_bukti=@p0 AND keterangan LIKE 'RETUR PIUTANG%' ORDER BY tgl_jurnal DESC,jam_jurnal DESC,no_jurnal DESC LIMIT 1 FOR UPDATE
                """, no) ?? throw new InvalidOperationException("Jurnal retur asal tidak ditemukan; batalkan lewat Khanza setelah rekonsiliasi.");
            var akunAsal = await db.QueryAsync("SELECT kd_rek,debet,kredit FROM detailjurnal WHERE no_jurnal=@p0 FOR UPDATE", jurnal.S("no_jurnal"));
            if (akunAsal.Count == 0 || Math.Abs(akunAsal.Sum(x => x.D("debet")) - total) > 0.01 || Math.Abs(akunAsal.Sum(x => x.D("kredit")) - total) > 0.01)
                throw new InvalidOperationException("Jurnal asal tidak cocok dengan nilai retur; batalkan lewat Khanza setelah rekonsiliasi.");

            foreach (var line in lines)
            {
                var kode = line.S("kode_brng"); var qty = line.D("jml_retur");
                var gBatch = Batch ? line.S("no_batch") : ""; var gFaktur = Batch ? line.S("no_faktur") : "";
                var stok = await db.FirstAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3 FOR UPDATE",
                    kode, lokasi, gBatch, gFaktur);
                var sebelum = stok?.D("stok") ?? 0;
                if (sebelum + 0.000001 < qty)
                    throw new InvalidOperationException($"Stok {kode} sisa {sebelum:0.##}, kurang dari {qty:0.##} hasil retur; sebagian sudah terpakai, retur tidak bisa dibatalkan.");
                if (Batch && await db.ExecAsync("UPDATE data_batch SET sisa=sisa-@p0 WHERE no_batch=@p1 AND kode_brng=@p2 AND no_faktur=@p3", qty, line.S("no_batch"), kode, line.S("no_faktur")) != 1)
                    throw new InvalidOperationException($"Batch {line.S("no_batch")} {kode} tidak ditemukan.");
                await db.ExecAsync("UPDATE gudangbarang SET stok=stok-@p0 WHERE kode_brng=@p1 AND kd_bangsal=@p2 AND no_batch=@p3 AND no_faktur=@p4", qty, kode, lokasi, gBatch, gFaktur);
                await db.ExecAsync("""
                    INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan)
                    VALUES(@p0,@p1,0,@p2,@p3,'Retur Piutang',CURRENT_DATE(),CURRENT_TIME(),@p4,@p5,'Hapus',@p6,@p7,@p8)
                    """, kode, sebelum, qty, sebelum - qty, user.KodeLegacy ?? "", lokasi, gBatch, gFaktur, no);
            }
            await db.ExecAsync("DELETE FROM returpiutang WHERE no_retur_piutang=@p0", no);
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, $"BATAL RETUR PIUTANG DI {lokasi}, OLEH {user.KodeLegacy}",
                akunAsal.Select(x => new JurnalLine(x.S("kd_rek"), "Pembatalan Retur Piutang", x.D("kredit"), x.D("debet"))));
            await db.CommitAsync();
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public async Task<List<Row>> DaftarAsync(DateTime dari, DateTime sampai, string? cari)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT h.no_retur_piutang,h.tgl_retur,p.no_rkm_medis,p.nm_pasien,pt.nama AS petugas,bg.nm_bangsal,x.nota_piutang,x.kode_brng,b.nama_brng,
                   x.no_batch,x.jml_retur,x.h_retur,x.subtotal
            FROM returpiutang h JOIN detreturpiutang x ON x.no_retur_piutang=h.no_retur_piutang JOIN pasien p ON p.no_rkm_medis=h.no_rkm_medis
            LEFT JOIN databarang b ON b.kode_brng=x.kode_brng LEFT JOIN petugas pt ON pt.nip=h.nip LEFT JOIN bangsal bg ON bg.kd_bangsal=h.kd_bangsal
            WHERE h.tgl_retur BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_retur_piutang,p.no_rkm_medis,p.nm_pasien,pt.nama,x.nota_piutang,x.kode_brng,b.nama_brng) LIKE @p2
            ORDER BY h.tgl_retur DESC,h.no_retur_piutang DESC,b.nama_brng LIMIT 2000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }

    private void PastikanIzin()
    {
        if (!user.HasPermission(Izin)) throw new InvalidOperationException("Hak akses Retur Piutang Pasien diperlukan.");
    }
}
