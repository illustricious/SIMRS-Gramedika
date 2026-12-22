using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Farmasi;

/// <summary>
/// Batal transaksi gudang farmasi seperti jendela <c>DlgCari*</c> Khanza: stok dikembalikan, riwayat berstatus 'Hapus',
/// jurnal balik ke rekening set_akun yang sama, lalu dokumen dihapus. Beda dari Java (lebih ketat): faktur yang sudah
/// diretur atau dibayar ditolak, dan stok tidak boleh menjadi minus.
/// </summary>
public static class FarmasiBatalService
{
    private static string S(Dictionary<string, object?> k, string n) => Convert.ToString(k[n]) ?? "";

    public static Task PengadaanAsync(DatabaseSettings settings, Dictionary<string, object?> keys, string petugas) => JalankanAsync(settings, async db =>
    {
        var no = S(keys, "no_faktur");
        var h = await db.FirstAsync("SELECT total2,ppn,tagihan,kd_bangsal,kd_rek FROM pembelian WHERE no_faktur=@p0 FOR UPDATE", no) ?? Hilang(no);
        await TolakAsync(db, "SELECT COUNT(*) FROM detreturbeli WHERE no_faktur=@p0", no, "Faktur ini sudah punya retur ke suplier. Batalkan returnya dulu.");
        await TarikMasukanAsync(db, settings, "detailbeli", no, h.S("kd_bangsal"), "Pengadaan", petugas);
        var akun = await AkunAsync(db);
        await JurnalAsync(db, no, $"BATAL PEMBELIAN, OLEH {petugas}",
            new(akun("Pengadaan_Obat"), "PENGADAAN OBAT", 0, h.D("total2")),
            new(akun("PPN_Masukan"), "PPN Masukan Obat", 0, h.D("ppn")),
            new(h.S("kd_rek"), "AKUN BAYAR", h.D("tagihan"), 0));
        await db.ExecAsync("DELETE FROM detailbeli WHERE no_faktur=@p0", no);
        await db.ExecAsync("DELETE FROM pembelian WHERE no_faktur=@p0", no);
    });

    public static Task PenerimaanAsync(DatabaseSettings settings, Dictionary<string, object?> keys, string petugas) => JalankanAsync(settings, async db =>
    {
        var no = S(keys, "no_faktur");
        var h = await db.FirstAsync("SELECT total2,meterai,ppn,tagihan,kd_bangsal,status FROM pemesanan WHERE no_faktur=@p0 FOR UPDATE", no) ?? Hilang(no);
        if (h.S("status") != "Belum Dibayar") throw new InvalidOperationException($"Faktur berstatus {h.S("status")} tidak bisa dibatalkan.");
        await TolakAsync(db, "SELECT COUNT(*) FROM bayar_pemesanan WHERE no_faktur=@p0", no, "Faktur ini sudah punya pembayaran.");
        await TolakAsync(db, "SELECT COUNT(*) FROM detreturbeli WHERE no_faktur=@p0", no, "Faktur ini sudah punya retur ke suplier. Batalkan returnya dulu.");
        await TarikMasukanAsync(db, settings, "detailpesan", no, h.S("kd_bangsal"), "Penerimaan", petugas);
        var akun = await AkunAsync(db);
        await JurnalAsync(db, no, $"BATAL TRANSAKSI PENERIMAAN BARANG, OLEH {petugas}",
            new(akun("Pemesanan_Obat"), "PERSEDIAAN BARANG", 0, h.D("total2") + h.D("meterai")),
            new(akun("PPN_Masukan"), "PPN Masukan Obat", 0, h.D("ppn")),
            new(akun("Kontra_Pemesanan_Obat"), "HUTANG USAHA", h.D("tagihan"), 0));
        await db.ExecAsync("DELETE FROM detailpesan WHERE no_faktur=@p0", no);
        await db.ExecAsync("DELETE FROM pemesanan WHERE no_faktur=@p0", no);
    });

    public static Task PenjualanAsync(DatabaseSettings settings, Dictionary<string, object?> keys, string petugas) => JalankanAsync(settings, async db =>
    {
        var no = S(keys, "nota_jual");
        var h = await db.FirstAsync("SELECT status,ongkir,ppn,kd_bangsal,kd_rek FROM penjualan WHERE nota_jual=@p0 FOR UPDATE", no) ?? Hilang(no);
        await TolakAsync(db, "SELECT COUNT(*) FROM detreturjual WHERE nota_jual=@p0", no, "Nota ini sudah punya retur dari pembeli.");
        // Nota yang belum diverifikasi kasir belum memotong stok dan belum dijurnal.
        if (h.S("status") == "Sudah Dibayar")
        {
            await KembalikanAsync(db, "detailjual", "nota_jual", no, h.S("kd_bangsal"), "Penjualan", petugas);
            var t = (await db.FirstAsync("SELECT COALESCE(SUM(total),0) AS jual,COALESCE(SUM(h_beli*jumlah),0) AS hpp FROM detailjual WHERE nota_jual=@p0", no))!;
            double jual = t.D("jual") + h.D("ongkir"), ppn = h.D("ppn"), hpp = t.D("hpp");
            var akun = await AkunAsync(db);
            await JurnalAsync(db, no, $"BATAL PENJUALAN, OLEH {petugas}",
                new(akun("Penjualan_Obat"), "PENJUALAN", jual, 0),
                new(ppn > 0 ? akun("PPN_Keluaran") : "", "PPN KELUARAN", ppn, 0),
                new(h.S("kd_rek"), "KAS DI TANGAN", 0, jual + ppn),
                new(akun("HPP_Obat_Jual_Bebas"), "HPP Obat Jual Bebas", 0, hpp),
                new(akun("Persediaan_Obat_Jual_Bebas"), "Persediaan Obat Jual Bebas", hpp, 0));
            await db.ExecAsync("DELETE FROM tagihan_sadewa WHERE no_nota=@p0", no);
        }
        await db.ExecAsync("DELETE FROM detailjual WHERE nota_jual=@p0", no);
        await db.ExecAsync("DELETE FROM penjualan WHERE nota_jual=@p0", no);
    });

    public static Task StokKeluarAsync(DatabaseSettings settings, Dictionary<string, object?> keys, string petugas) => JalankanAsync(settings, async db =>
    {
        var no = S(keys, "no_keluar");
        var h = await db.FirstAsync("SELECT kd_bangsal FROM pengeluaran_obat_bhp WHERE no_keluar=@p0 FOR UPDATE", no) ?? Hilang(no);
        await KembalikanAsync(db, "detail_pengeluaran_obat_bhp", "no_keluar", no, h.S("kd_bangsal"), "Stok Keluar", petugas);
        var total = (await db.FirstAsync("SELECT COALESCE(SUM(total),0) AS total FROM detail_pengeluaran_obat_bhp WHERE no_keluar=@p0", no))!.D("total");
        var akun = await AkunAsync(db);
        await JurnalAsync(db, no, $"PEMBATALAN STOK KELUAR BARANG MEDIS/OBAT/ALKES/BHP, OLEH {petugas}",
            new(akun("Stok_Keluar_Medis"), "PERSEDIAAN BARANG", total, 0),
            new(akun("Kontra_Stok_Keluar_Medis"), "KONTRA PERSEDIAAN BARANG", 0, total));
        await db.ExecAsync("DELETE FROM detail_pengeluaran_obat_bhp WHERE no_keluar=@p0", no);
        await db.ExecAsync("DELETE FROM pengeluaran_obat_bhp WHERE no_keluar=@p0", no);
    });

    public static Task PermintaanAsync(DatabaseSettings settings, Dictionary<string, object?> keys, string petugas) => JalankanAsync(settings, async db =>
    {
        var no = S(keys, "no_permintaan");
        var h = await db.FirstAsync("SELECT status FROM permintaan_medis WHERE no_permintaan=@p0 FOR UPDATE", no) ?? Hilang(no);
        if (h.S("status") != "Baru") throw new InvalidOperationException($"Permintaan berstatus {h.S("status")} tidak bisa dihapus.");
        await db.ExecAsync("DELETE FROM detail_permintaan_medis WHERE no_permintaan=@p0", no);
        await db.ExecAsync("DELETE FROM permintaan_medis WHERE no_permintaan=@p0", no);
    });

    public static Task MutasiAsync(DatabaseSettings settings, Dictionary<string, object?> keys, string petugas) => JalankanAsync(settings, async db =>
    {
        const string Kunci = "kode_brng=@p0 AND kd_bangsaldari=@p1 AND kd_bangsalke=@p2 AND tanggal=@p3 AND no_batch=@p4 AND no_faktur=@p5";
        object?[] a = [keys["kode_brng"], keys["kd_bangsaldari"], keys["kd_bangsalke"], keys["tanggal"], keys["no_batch"], keys["no_faktur"]];
        var h = await db.FirstAsync($"SELECT jml,keterangan FROM mutasibarang WHERE {Kunci} FOR UPDATE", a) ?? Hilang(S(keys, "kode_brng"));
        var kode = S(keys, "kode_brng"); var batch = S(keys, "no_batch"); var faktur = S(keys, "no_faktur");
        var jml = h.D("jml");
        await GeserAsync(db, kode, S(keys, "kd_bangsalke"), batch, faktur, -jml, "Mutasi", petugas, h.S("keterangan"));
        await GeserAsync(db, kode, S(keys, "kd_bangsaldari"), batch, faktur, jml, "Mutasi", petugas, h.S("keterangan"));
        await db.ExecAsync($"DELETE FROM mutasibarang WHERE {Kunci}", a);
    });

    // ------------------------------------------------------------------ helpers

    /// <summary>Barang yang dulu masuk (pengadaan/penerimaan) ditarik lagi dari stok, berikut data batch-nya.</summary>
    private static async Task TarikMasukanAsync(Db db, DatabaseSettings settings, string detail, string faktur, string bangsal, string posisi, string petugas)
    {
        foreach (var d in await db.QueryAsync($"SELECT kode_brng,no_batch,jumlah2 AS jml FROM `{detail}` WHERE no_faktur=@p0", faktur))
        {
            var batch = settings.AktifkanBatchObat ? d.S("no_batch") : "";
            await GeserAsync(db, d.S("kode_brng"), bangsal, batch, settings.AktifkanBatchObat ? faktur : "", -d.D("jml"), posisi, petugas, faktur);
            await db.ExecAsync("DELETE FROM data_batch WHERE kode_brng=@p0 AND no_batch=@p1 AND no_faktur=@p2", d.S("kode_brng"), d.S("no_batch"), faktur);
        }
    }

    /// <summary>Barang yang dulu keluar (penjualan/stok keluar) dikembalikan ke stok dan sisa batch.</summary>
    private static async Task KembalikanAsync(Db db, string detail, string kunci, string no, string bangsal, string posisi, string petugas)
    {
        foreach (var d in await db.QueryAsync($"SELECT kode_brng,no_batch,no_faktur,jumlah AS jml FROM `{detail}` WHERE {kunci}=@p0", no))
        {
            await GeserAsync(db, d.S("kode_brng"), bangsal, d.S("no_batch"), d.S("no_faktur"), d.D("jml"), posisi, petugas, no);
            if (d.S("no_batch").Length > 0)
                await db.ExecAsync("UPDATE data_batch SET sisa=sisa+@p0 WHERE kode_brng=@p1 AND no_batch=@p2 AND no_faktur=@p3",
                    d.D("jml"), d.S("kode_brng"), d.S("no_batch"), d.S("no_faktur"));
        }
    }

    internal static async Task GeserAsync(Db db, string kode, string bangsal, string batch, string faktur, double ubah, string posisi,
        string petugas, string keterangan, string status = "Hapus")
    {
        var row = await db.FirstAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3 FOR UPDATE",
            kode, bangsal, batch, faktur);
        var awal = row?.D("stok") ?? 0;
        if (awal + ubah < -0.00001)
            throw new InvalidOperationException($"Stok {kode} di lokasi {bangsal} tidak mencukupi (sisa {awal:0.##}).");
        await db.ExecAsync("""
            INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan)
            VALUES(@p0,@p1,@p2,@p3,@p4,@p5,CURRENT_DATE(),CURRENT_TIME(),@p6,@p7,@p8,@p9,@p10,@p11)
            """, kode, awal, Math.Max(ubah, 0), Math.Max(-ubah, 0), awal + ubah, posisi, petugas, bangsal, status, batch, faktur,
            keterangan.Length > 150 ? keterangan[..150] : keterangan);
        await db.ExecAsync("""
            INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur) VALUES(@p0,@p1,@p2,@p3,@p4)
            ON DUPLICATE KEY UPDATE stok=stok+@p2
            """, kode, bangsal, ubah, batch, faktur);
    }

    private static async Task JalankanAsync(DatabaseSettings settings, Func<Db, Task> kerja)
    {
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        await kerja(db);
        await db.CommitAsync();
    }

    private static Row Hilang(string no) => throw new InvalidOperationException($"Transaksi {no} sudah tidak ada. Muat ulang daftar.");

    private static async Task TolakAsync(Db db, string sql, string no, string pesan)
    {
        if (await db.CountAsync(sql, no) > 0) throw new InvalidOperationException(pesan);
    }

    internal static async Task<Func<string, string>> AkunAsync(Db db)
    {
        var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
        return nama => akun.GetValueOrDefault(nama, "");
    }

    internal static async Task JurnalAsync(Db db, string no, string keterangan, params JurnalLine[] baris)
    {
        var isi = baris.Where(l => l.Debet != 0 || l.Kredit != 0).ToList();
        if (isi.Count > 0) await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, keterangan, isi);
    }
}
