using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

/// <summary>
/// Batal (hapus) transaksi gudang non medis dan dapur seperti jendela <c>IPSRSCari*</c> / <c>DapurCari*</c> Khanza:
/// stok dikembalikan, riwayat berstatus 'Hapus', jurnal balik ke rekening yang sama dengan saat simpan, lalu dokumen dihapus.
/// Beda dari Java (lebih ketat): faktur yang sudah punya retur atau pembayaran ditolak, stok tidak boleh menjadi minus,
/// dan penerimaan hanya bisa dibatalkan selama Belum Dibayar. Harga barang yang diubah saat masuk tidak dikembalikan (seperti Java).
/// </summary>
public class LogistikBatalService(DatabaseSettings settings, LogistikGudang gudang)
{
    private bool Dapur => gudang == LogistikGudang.Dapur;
    private string Prefix => gudang == LogistikGudang.Toko
        ? throw new InvalidOperationException("Transaksi Toko dibatalkan lewat TokoBatalService.")
        : Dapur ? "dapur" : "ipsrs";
    private string Barang => Prefix + "barang";
    private string Riwayat => Prefix + "_riwayat_barang";
    private string ReturDetail => Prefix + "_detail_returbeli";

    public Task PengadaanAsync(string faktur, string petugas) => JalankanAsync(async db =>
    {
        string header = Prefix + "pembelian", detail = Prefix + "detailbeli";
        var h = await db.FirstAsync($"SELECT kd_rek,total,ppn,meterai,tagihan FROM {header} WHERE no_faktur=@p0 FOR UPDATE", faktur) ?? Hilang(faktur);
        await TolakAsync(db, $"SELECT COUNT(*) FROM {ReturDetail} WHERE no_faktur=@p0", faktur, "Faktur ini sudah punya retur ke suplier. Batalkan returnya dulu.");
        await StokDetailAsync(db, detail, "no_faktur", "jumlah", faktur, -1, "Pengadaan", petugas);
        var akun = await AkunAsync(db, "set_akun");
        await JurnalAsync(db, faktur, (Dapur ? "PEMBATALAN PEMBELIAN BARANG DAPUR" : "PEMBATALAN PEMBELIAN BARANG NON MEDIS DAN PENUNJANG (LAB & RAD)") + ", OLEH " + petugas,
            new(akun(Dapur ? "Pengadaan_Dapur" : "Pengadaan_Ipsrs"), "PEMBELIAN", 0, Angka(h, "total") + Angka(h, "meterai")),
            new(akun("PPN_Masukan"), "PPN Masukan", 0, Angka(h, "ppn")),
            new(h.S("kd_rek"), "KAS KELUAR", Angka(h, "tagihan"), 0));
        await HapusAsync(db, header, detail, "no_faktur", faktur);
    });

    public Task PenerimaanAsync(string faktur, string petugas) => JalankanAsync(async db =>
    {
        string header = Prefix + "pemesanan", detail = Prefix + "detailpesan", bayar = Dapur ? "bayar_pemesanan_dapur" : "bayar_pemesanan_non_medis";
        var h = await db.FirstAsync($"SELECT total2,ppn,meterai,tagihan,status FROM {header} WHERE no_faktur=@p0 FOR UPDATE", faktur) ?? Hilang(faktur);
        if (h.S("status") != "Belum Dibayar") throw new InvalidOperationException($"Faktur berstatus {h.S("status")} tidak bisa dibatalkan.");
        await TolakAsync(db, $"SELECT COUNT(*) FROM {bayar} WHERE no_faktur=@p0", faktur, "Faktur ini sudah punya pembayaran.");
        await TolakAsync(db, $"SELECT COUNT(*) FROM {ReturDetail} WHERE no_faktur=@p0", faktur, "Faktur ini sudah punya retur ke suplier. Batalkan returnya dulu.");
        await StokDetailAsync(db, detail, "no_faktur", "jumlah", faktur, -1, "Penerimaan", petugas);
        var akun = await AkunAsync(db, "set_akun");
        var akun2 = Dapur ? await AkunAsync(db, "set_akun2") : akun;
        await JurnalAsync(db, faktur, (Dapur ? "BATAL TRANSAKSI PENERIMAAN BARANG DAPUR" : "BATAL TRANSAKSI PENERIMAAN BARANG NON MEDIS") + ", OLEH " + petugas,
            new(akun2(Dapur ? "Penerimaan_Dapur" : "Penerimaan_NonMedis"), "PERSEDIAAN BARANG", 0, Angka(h, "total2") + Angka(h, "meterai")),
            new(akun("PPN_Masukan"), "PPN Masukan", 0, Angka(h, "ppn")),
            new(akun2(Dapur ? "Kontra_Penerimaan_Dapur" : "Kontra_Penerimaan_NonMedis"), "HUTANG BARANG", Angka(h, "tagihan"), 0));
        await HapusAsync(db, header, detail, "no_faktur", faktur);
    });

    public Task StokKeluarAsync(string no, string petugas) => JalankanAsync(async db =>
    {
        string header = Prefix + "pengeluaran", detail = Prefix + "detailpengeluaran";
        _ = await db.FirstAsync($"SELECT no_keluar FROM {header} WHERE no_keluar=@p0 FOR UPDATE", no) ?? Hilang(no);
        var total = Angka((await db.FirstAsync($"SELECT COALESCE(SUM(total),0) AS total FROM {detail} WHERE no_keluar=@p0", no))!, "total");
        await StokDetailAsync(db, detail, "no_keluar", "jumlah", no, 1, "Stok Keluar", petugas);
        var akun = await AkunAsync(db, "set_akun");
        var suffix = Dapur ? "Dapur" : "Ipsrs";
        await JurnalAsync(db, no, (Dapur ? "PEMBATALAN PENGGUNAAN BARANG DAPUR" : "PEMBATALAN PENGGUNAAN BARANG NON MEDIS") + ", OLEH " + petugas,
            new(akun("Stok_Keluar_" + suffix), "PERSEDIAAN BARANG", 0, total),
            new(akun("Kontra_Stok_Keluar_" + suffix), "KAS DI TANGAN", total, 0));
        await HapusAsync(db, header, detail, "no_keluar", no);
    });

    public Task ReturBeliAsync(string no, string petugas) => JalankanAsync(async db =>
    {
        var header = Prefix + "returbeli";
        var h = await db.FirstAsync($"SELECT total FROM {header} WHERE no_retur_beli=@p0 FOR UPDATE", no) ?? Hilang(no);
        await StokDetailAsync(db, ReturDetail, "no_retur_beli", "jml_retur", no, 1, "Retur Beli", petugas);
        var akun = await AkunAsync(db, Dapur ? "set_akun2" : "set_akun");
        await JurnalAsync(db, no, (Dapur ? "BATAL TRANSAKSI RETUR BELI BARANG DAPUR" : "BATAL TRANSAKSI RETUR BELI BARANG PENUNJANG/NON MEDIS") + ", OLEH " + petugas,
            new(akun(Dapur ? "Retur_Beli_Dapur" : "Retur_Beli_Non_Medis"), "RETUR PEMBELIAN", Angka(h, "total"), 0),
            new(akun(Dapur ? "Kontra_Retur_Beli_Dapur" : "Kontra_Retur_Beli_Non_Medis"), "KONTRA RETUR PEMBELIAN", 0, Angka(h, "total")));
        await HapusAsync(db, header, ReturDetail, "no_retur_beli", no);
    });

    public Task HibahAsync(string no, string petugas) => JalankanAsync(async db =>
    {
        string header = Prefix + "_hibah", detail = Prefix + "_detail_hibah";
        var h = await db.FirstAsync($"SELECT totalhibah FROM {header} WHERE no_hibah=@p0 FOR UPDATE", no) ?? Hilang(no);
        await StokDetailAsync(db, detail, "no_hibah", "jumlah", no, -1, "Hibah", petugas);
        var akun = await AkunAsync(db, Dapur ? "set_akun2" : "set_akun");
        await JurnalAsync(db, no, (Dapur ? "PEMBATALAN HIBAH BARANG DAPUR" : "PEMBATALAN HIBAH BARANG NON MEDIS") + ", OLEH " + petugas,
            new(akun(Dapur ? "Hibah_Dapur" : "Hibah_Non_Medis"), "PERSEDIAAN BARANG", 0, Angka(h, "totalhibah")),
            new(akun(Dapur ? "Kontra_Hibah_Dapur" : "Kontra_Hibah_Non_Medis"), "PENDAPATAN HIBAH", Angka(h, "totalhibah"), 0));
        await HapusAsync(db, header, detail, "no_hibah", no);
    });

    private async Task JalankanAsync(Func<Db, Task> kerja)
    {
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            await kerja(db);
            await db.CommitAsync();
        }
        catch
        {
            await db.DisposeTxAsync();
            throw;
        }
    }

    private static Row Hilang(string no) => throw new InvalidOperationException($"Transaksi {no} sudah tidak ada. Muat ulang daftar.");

    private static double Angka(Row r, string kolom) => Convert.ToDouble(r[kolom] ?? 0d);

    private static async Task TolakAsync(Db db, string sql, string no, string pesan)
    {
        if (await db.CountAsync(sql, no) > 0) throw new InvalidOperationException(pesan);
    }

    /// <summary>Mengubah stok sebanyak arah x jumlah tiap baris detail dan mencatat riwayat 'Hapus'.</summary>
    private async Task StokDetailAsync(Db db, string detail, string kunci, string kolom, string no, int arah, string posisi, string petugas)
    {
        foreach (var d in await db.QueryAsync($"SELECT kode_brng,{kolom} AS jumlah FROM {detail} WHERE {kunci}=@p0", no))
        {
            var kode = d.S("kode_brng");
            var ubah = arah * Angka(d, "jumlah");
            var b = await db.FirstAsync($"SELECT nama_brng,stok FROM {Barang} WHERE kode_brng=@p0 FOR UPDATE", kode)
                ?? throw new InvalidOperationException($"Barang {kode} tidak ditemukan.");
            var stok = Angka(b, "stok");
            if (stok + ubah < 0) throw new InvalidOperationException($"Stok {b.S("nama_brng")} tidak mencukupi untuk membatalkan (sisa {stok:0.##}).");
            await db.ExecAsync($"""
                INSERT INTO {Riwayat}(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
                VALUES(@p0,@p1,@p2,@p3,@p4,@p5,CURRENT_DATE(),CURRENT_TIME(),@p6,'Hapus')
                """, kode, stok, Math.Max(ubah, 0), Math.Max(-ubah, 0), stok + ubah, posisi, petugas);
            await db.ExecAsync($"UPDATE {Barang} SET stok=stok+@p0 WHERE kode_brng=@p1", ubah, kode);
        }
    }

    private static async Task HapusAsync(Db db, string header, string detail, string kunci, string no)
    {
        await db.ExecAsync($"DELETE FROM {detail} WHERE {kunci}=@p0", no);
        await db.ExecAsync($"DELETE FROM {header} WHERE {kunci}=@p0", no);
    }

    private static async Task<Func<string, string>> AkunAsync(Db db, string tabel)
    {
        var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, tabel);
        return nama => akun.GetValueOrDefault(nama, "");
    }

    private static async Task JurnalAsync(Db db, string no, string keterangan, params JurnalLine[] baris)
    {
        var isi = baris.Where(l => l.Debet != 0 || l.Kredit != 0).ToList();
        if (isi.Count > 0) await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, keterangan, isi);
    }
}
