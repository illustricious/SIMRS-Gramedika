using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Utd;

/// <summary>
/// Pengambilan BHP medis dan barang penunjang oleh UTD (DlgPengambilanUTD, IPSRSPengambilanPenunjangUTD): stok berkurang,
/// riwayat dicatat, dan dijurnal ke akun pengambilan UTD. Hapus mengembalikan stok dan membalik jurnal. Satu barang per simpan.
/// </summary>
public static class UtdPengambilanSpecs
{
    private static string Petugas => AppSession.CurrentUser?.KodeLegacy ?? "";
    private static string Teks(Dictionary<string, object?> v, string k) => Convert.ToString(v.GetValueOrDefault(k))?.Trim() ?? "";
    private static double Angka(Dictionary<string, object?> v, string k) => Convert.ToDouble(v.GetValueOrDefault(k) ?? 0d);
    private static string Bukti(object? tanggal) => Convert.ToDateTime(tanggal).ToString("yyyy/MM/dd");

    public static readonly MasterSpec Medis = new("Input Pengambilan BHP Medis UTD", "utd_pengambilan_medis",
        [
            new("kode_brng", "Obat/BHP", FieldKind.Lookup, Key: true,
                LookupSql: "SELECT kode_brng AS kode,nama_brng AS nama FROM databarang WHERE status='1' ORDER BY nama_brng"),
            new("kd_bangsal_dr", "Dari Lokasi", FieldKind.Lookup, Required: true,
                LookupSql: "SELECT kd_bangsal AS kode,nm_bangsal AS nama FROM bangsal WHERE status='1' ORDER BY nm_bangsal"),
            new("tanggal", "Waktu", FieldKind.DateTime, Key: true),
            new("jml", "Jumlah", FieldKind.Number, Required: true),
            new("keterangan", "Keterangan", MaxLen: 60),
            new("no_batch", "No.Batch", MaxLen: 20, Key: true, AllowEmptyKey: true),
            new("no_faktur", "No.Faktur Batch", MaxLen: 20, Key: true, AllowEmptyKey: true),
        ],
        """
        SELECT x.*,b.nama_brng,g.nm_bangsal FROM utd_pengambilan_medis x LEFT JOIN databarang b ON b.kode_brng=x.kode_brng
        LEFT JOIN bangsal g ON g.kd_bangsal=x.kd_bangsal_dr
        WHERE x.tanggal>=@p1 AND x.tanggal<DATE_ADD(@p2,INTERVAL 1 DAY) AND CONCAT_WS(' ',x.kode_brng,b.nama_brng,g.nm_bangsal,x.keterangan) LIKE @p0
        ORDER BY x.tanggal DESC LIMIT 2000
        """,
        [("tanggal", "Waktu"), ("kode_brng", "Kode"), ("nama_brng", "Nama"), ("jml", "Jumlah"), ("total", "Total"), ("nm_bangsal", "Dari Lokasi"), ("no_batch", "No.Batch")])
    {
        Period = PeriodFilter.DateRange, CanEdit = false, ComputedColumns = ["hargabeli", "total"],
        BeforeSave = async (db, v, _) =>
        {
            var jml = Angka(v, "jml");
            if (jml <= 0) throw new ArgumentException("Jumlah harus lebih dari nol.");
            string kode = Teks(v, "kode_brng"), batch = Teks(v, "no_batch"), faktur = Teks(v, "no_faktur"), bangsal = Teks(v, "kd_bangsal_dr");
            var hpp = DatabaseSettings.Load().HppColumn;
            var barang = await db.FirstAsync($"SELECT {hpp} AS harga FROM databarang WHERE kode_brng=@p0", kode)
                ?? throw new ArgumentException("Barang tidak ditemukan.");
            var harga = barang.D("harga");
            if (batch.Length > 0)
            {
                var b = await db.FirstAsync($"SELECT {hpp} AS harga,sisa FROM data_batch WHERE kode_brng=@p0 AND no_batch=@p1 AND no_faktur=@p2 FOR UPDATE", kode, batch, faktur)
                    ?? throw new ArgumentException("Batch tidak ditemukan.");
                if (b.D("sisa") < jml) throw new InvalidOperationException($"Sisa batch tidak mencukupi ({b.D("sisa"):0.##}).");
                harga = b.D("harga");
                await db.ExecAsync("UPDATE data_batch SET sisa=sisa-@p0 WHERE kode_brng=@p1 AND no_batch=@p2 AND no_faktur=@p3", jml, kode, batch, faktur);
            }
            await FarmasiBatalService.GeserAsync(db, kode, bangsal, batch, faktur, -jml, "Pengambilan Medis", Petugas,
                $"UTD/BD, {Teks(v, "keterangan")}", "Simpan");
            var total = Math.Round(jml * harga, 2);
            v["no_batch"] = batch; v["no_faktur"] = faktur; v["hargabeli"] = harga; v["total"] = total;
            var akun = await FarmasiBatalService.AkunAsync(db);
            await FarmasiBatalService.JurnalAsync(db, Bukti(v["tanggal"]), $"PENGAMBILAN BHP MEDIS UTD, OLEH {Petugas}",
                new(akun("Pengambilan_Utd"), "PENGAMBILAN BHP MEDIS UTD", total, 0),
                new(akun("Kontra_Pengambilan_Utd"), "PERSEDIAAN BARANG/OBAT/ALKES/BHP", 0, total));
        },
        BeforeDelete = async (db, k) =>
        {
            const string Kunci = "kode_brng=@p0 AND tanggal=@p1 AND no_batch=@p2 AND no_faktur=@p3";
            object?[] a = [k["kode_brng"], k["tanggal"], k["no_batch"], k["no_faktur"]];
            var x = await db.FirstAsync($"SELECT jml,total,kd_bangsal_dr,keterangan FROM utd_pengambilan_medis WHERE {Kunci} FOR UPDATE", a)
                ?? throw new InvalidOperationException("Data sudah tidak ada. Muat ulang daftar.");
            string kode = Teks(k, "kode_brng"), batch = Teks(k, "no_batch"), faktur = Teks(k, "no_faktur");
            await FarmasiBatalService.GeserAsync(db, kode, x.S("kd_bangsal_dr"), batch, faktur, x.D("jml"), "Pengambilan Medis", Petugas, $"UTD/BD, {x.S("keterangan")}");
            if (batch.Length > 0)
                await db.ExecAsync("UPDATE data_batch SET sisa=sisa+@p0 WHERE kode_brng=@p1 AND no_batch=@p2 AND no_faktur=@p3", x.D("jml"), kode, batch, faktur);
            var akun = await FarmasiBatalService.AkunAsync(db);
            await FarmasiBatalService.JurnalAsync(db, Bukti(k["tanggal"]), $"PEMBATALAN PENGAMBILAN BHP MEDIS UTD, OLEH {Petugas}",
                new(akun("Pengambilan_Utd"), "PENGAMBILAN BHP MEDIS UTD", 0, x.D("total")),
                new(akun("Kontra_Pengambilan_Utd"), "PERSEDIAAN BARANG/OBAT/ALKES/BHP", x.D("total"), 0));
        },
        Hint = "Stok lokasi berkurang dan dijurnal. Isi No.Batch bila batch obat aktif. Hapus mengembalikan stok.",
    };

    public static readonly MasterSpec Penunjang = new("Input Pengambilan Penunjang UTD", "utd_pengambilan_penunjang",
        [
            new("kode_brng", "Barang", FieldKind.Lookup, Key: true,
                LookupSql: "SELECT kode_brng AS kode,nama_brng AS nama FROM ipsrsbarang WHERE status='1' ORDER BY nama_brng"),
            new("nip", "Petugas", FieldKind.Lookup, Key: true, LookupSql: "SELECT nip AS kode,nama FROM petugas WHERE status='1' ORDER BY nama"),
            new("tanggal", "Waktu", FieldKind.DateTime, Key: true),
            new("jml", "Jumlah", FieldKind.Number, Required: true),
            new("keterangan", "Keterangan", MaxLen: 60),
        ],
        """
        SELECT x.*,b.nama_brng,p.nama AS petugas FROM utd_pengambilan_penunjang x LEFT JOIN ipsrsbarang b ON b.kode_brng=x.kode_brng
        LEFT JOIN petugas p ON p.nip=x.nip
        WHERE x.tanggal>=@p1 AND x.tanggal<DATE_ADD(@p2,INTERVAL 1 DAY) AND CONCAT_WS(' ',x.kode_brng,b.nama_brng,p.nama,x.keterangan) LIKE @p0
        ORDER BY x.tanggal DESC LIMIT 2000
        """,
        [("tanggal", "Waktu"), ("kode_brng", "Kode"), ("nama_brng", "Nama"), ("jml", "Jumlah"), ("total", "Total"), ("petugas", "Petugas")])
    {
        Period = PeriodFilter.DateRange, CanEdit = false, ComputedColumns = ["harga", "total"],
        BeforeSave = async (db, v, _) =>
        {
            var jml = Angka(v, "jml");
            if (jml <= 0) throw new ArgumentException("Jumlah harus lebih dari nol.");
            var harga = await StokAsync(db, Teks(v, "kode_brng"), -jml, "Simpan");
            var total = Math.Round(jml * harga, 2);
            v["harga"] = harga; v["total"] = total;
            var akun = await FarmasiBatalService.AkunAsync(db);
            await FarmasiBatalService.JurnalAsync(db, Bukti(v["tanggal"]), $"PENGAMBILAN BARANG NON MEDIS UTD, OLEH {Petugas}",
                new(akun("Pengambilan_Penunjang_Utd"), "PENGAMBILAN BARANG NON MEDIS UTD", total, 0),
                new(akun("Kontra_Pengambilan_Penunjang_Utd"), "PERSEDIAAN BARANG NON MEDIS", 0, total));
        },
        BeforeDelete = async (db, k) =>
        {
            var x = await db.FirstAsync("SELECT jml,total FROM utd_pengambilan_penunjang WHERE kode_brng=@p0 AND nip=@p1 AND tanggal=@p2 FOR UPDATE",
                    k["kode_brng"], k["nip"], k["tanggal"])
                ?? throw new InvalidOperationException("Data sudah tidak ada. Muat ulang daftar.");
            await StokAsync(db, Teks(k, "kode_brng"), x.D("jml"), "Hapus");
            var akun = await FarmasiBatalService.AkunAsync(db);
            await FarmasiBatalService.JurnalAsync(db, Bukti(k["tanggal"]), $"PEMBATALAN PENGAMBILAN BARANG NON MEDIS UTD, OLEH {Petugas}",
                new(akun("Pengambilan_Penunjang_Utd"), "PENGAMBILAN BARANG NON MEDIS UTD", 0, x.D("total")),
                new(akun("Kontra_Pengambilan_Penunjang_Utd"), "PERSEDIAAN BARANG NON MEDIS", x.D("total"), 0));
        },
        Hint = "Stok non medis berkurang dan dijurnal. Hapus mengembalikan stok.",
    };

    /// <summary>Ubah stok barang non medis sebanyak <paramref name="ubah"/>; mengembalikan harga barang.</summary>
    private static async Task<double> StokAsync(Db db, string kode, double ubah, string status)
    {
        var b = await db.FirstAsync("SELECT nama_brng,stok,harga FROM ipsrsbarang WHERE kode_brng=@p0 FOR UPDATE", kode)
            ?? throw new ArgumentException("Barang tidak ditemukan.");
        var awal = b.D("stok");
        if (awal + ubah < 0) throw new InvalidOperationException($"Stok {b.S("nama_brng")} tidak mencukupi (sisa {awal:0.##}).");
        await db.ExecAsync("""
            INSERT INTO ipsrs_riwayat_barang(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,status)
            VALUES(@p0,@p1,@p2,@p3,@p4,'Pengambilan UTD',CURRENT_DATE(),CURRENT_TIME(),@p5,@p6)
            """, kode, awal, Math.Max(ubah, 0), Math.Max(-ubah, 0), awal + ubah, Petugas, status);
        await db.ExecAsync("UPDATE ipsrsbarang SET stok=stok+@p0 WHERE kode_brng=@p1", ubah, kode);
        return b.D("harga");
    }
}
