using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class LogistikDokumenTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_DOKUMEN_LOGISTIK_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_dokumen_logistik_fixture.";
        }
    }

    private static async Task<(DatabaseSettings, Db)> SiapAsync()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_dokumen_logistik_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_DOKUMEN_LOGISTIK_FIXTURE_PORT")!) };
        var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT IGNORE INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT IGNORE INTO ipsrsbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('N1','Kertas','PCS','J1',10,1000,'1'),('N2','Tinta','PCS','J1',5,2000,'1')");
        await db.ExecAsync("INSERT IGNORE INTO dapurbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('D1','Beras','PCS','Kering',20,500,'1')");
        await db.ExecAsync("INSERT IGNORE INTO ipsrssuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier IP')");
        await db.ExecAsync("INSERT IGNORE INTO dapursuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier DP')");
        await db.ExecAsync("INSERT IGNORE INTO pegawai(nik,nama) VALUES('P1','Pegawai Uji')");
        return (settings, db);
    }

    [FixtureFact]
    public async Task SuratPemesanan_SimpanStatusHapusDanDariPengajuan()
    {
        var (settings, db) = await SiapAsync();
        await using var _ = db;
        var tgl = new DateTime(2026, 12, 6);
        var svc = new LogistikSuratPemesananService(settings, LogistikGudang.NonMedis);
        var h = new LogistikSuratHeader("S1", "P1", tgl, 11, 500);

        Assert.Equal("SPM20261206001", await svc.NomorBerikutnyaAsync(tgl));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h with { Suplier = "" }, [new("N1", 1, 1000, 0, false)]));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(h, [new("N1", 0, 1000, 0, false)]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(h, [new("N1", 2, 1000, 0, false), new("TIDAKADA", 1, 10, 0, false)]));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM surat_pemesanan_non_medis WHERE tanggal='2026-12-06'"));

        var no = await svc.SimpanAsync(h, [new("N1", 10, 1100, 10, false), new("N2", 2, 2000, 0, false)]);
        Assert.Equal("SPM20261206001", no);
        var head = await db.FirstAsync("SELECT * FROM surat_pemesanan_non_medis WHERE no_pemesanan=@p0", no);
        Assert.Equal(15000d, Convert.ToDouble(head!["subtotal"]));
        Assert.Equal(1100d, Convert.ToDouble(head["potongan"]));
        Assert.Equal(13900d, Convert.ToDouble(head["total"]));
        Assert.Equal(1529d, Convert.ToDouble(head["ppn"]));
        Assert.Equal(13900d + 1529 + 500, Convert.ToDouble(head["tagihan"]));
        Assert.Equal("Proses Pesan", head.S("status"));
        Assert.Equal(2, await db.CountAsync("SELECT COUNT(*) FROM detail_surat_pemesanan_non_medis WHERE no_pemesanan='SPM20261206001'"));
        // no stock effect.
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));
        Assert.Single(await svc.DaftarAsync(tgl, tgl, "Suplier"));

        await svc.UbahStatusAsync(no, "Sudah Datang");
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.UbahStatusAsync(no, "Sudah Datang"));
        await svc.UbahStatusAsync(no, "Proses Pesan");
        await Assert.ThrowsAsync<ArgumentException>(() => svc.UbahStatusAsync(no, "Apa saja"));
        Assert.Equal("Proses Pesan", await db.StrAsync("SELECT status FROM surat_pemesanan_non_medis WHERE no_pemesanan=@p0", no));

        // a surat built from an approved pengajuan.
        var ajuan = new LogistikPengajuanService(settings, LogistikGudang.NonMedis);
        var np = await ajuan.SimpanAsync(tgl, "P1", "kebutuhan bulanan", [new("N2", 3, 1900)]);
        Assert.Empty(await svc.PengajuanDisetujuiAsync());
        await ajuan.UbahStatusAsync(np, "Disetujui");
        var buka = Assert.Single(await svc.PengajuanDisetujuiAsync());
        Assert.Equal(np, buka.No);
        var baris = Assert.Single(await svc.BacaPengajuanAsync(np));
        Assert.Equal(("N2", 3d, 1900d), (baris.Item.Kode, baris.Jumlah, baris.Harga));

        await svc.HapusAsync(no);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM detail_surat_pemesanan_non_medis WHERE no_pemesanan='SPM20261206001'"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.HapusAsync(no));

        var dapur = new LogistikSuratPemesananService(settings, LogistikGudang.Dapur);
        Assert.Equal("SPD20261206001", await dapur.SimpanAsync(h with { PpnPersen = 0, Meterai = 0 }, [new("D1", 4, 500, 0, false)]));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM surat_pemesanan_non_medis WHERE tanggal='2026-12-06'"));
    }

    [FixtureFact]
    public async Task Permintaan_SimpanStatusDanHapus()
    {
        var (settings, db) = await SiapAsync();
        await using var _ = db;
        var tgl = new DateTime(2026, 12, 7);
        var svc = new LogistikPermintaanService(settings, LogistikGudang.NonMedis);

        Assert.Equal("PN261207001", await svc.NomorBerikutnyaAsync(tgl));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(tgl, " ", "P1", [new("N1", 1, "")]));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(tgl, "IGD", "P1", [new("N1", 0, "")]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(tgl, "IGD", "P1", [new("N1", 1, ""), new("TIDAKADA", 1, "")]));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM permintaan_non_medis WHERE tanggal='2026-12-07'"));

        var no = await svc.SimpanAsync(tgl, "IGD", "P1", [new("N1", 3, "untuk cetak"), new("N2", 1, "")]);
        Assert.Equal("PN261207001", no);
        Assert.Equal("Baru", await db.StrAsync("SELECT status FROM permintaan_non_medis WHERE no_permintaan=@p0", no));
        Assert.Equal(2, (await svc.DetailAsync(no)).Count);
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));
        var daftar = Assert.Single(await svc.DaftarAsync(tgl, tgl, "IGD"));
        Assert.Equal(2d, Convert.ToDouble(daftar["jumlah_barang"]));
        await svc.UbahStatusAsync(no, "Disetujui");
        Assert.Equal("Disetujui", await db.StrAsync("SELECT status FROM permintaan_non_medis WHERE no_permintaan=@p0", no));
        await svc.UbahStatusAsync(no, "Tidak Disetujui");
        await Assert.ThrowsAsync<ArgumentException>(() => svc.UbahStatusAsync(no, "Baru"));
        await svc.HapusAsync(no);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM detail_permintaan_non_medis WHERE no_permintaan='PN261207001'"));

        var dapur = new LogistikPermintaanService(settings, LogistikGudang.Dapur);
        Assert.Equal("PD261207001", await dapur.SimpanAsync(tgl, "Gizi", "P1", [new("D1", 5, "")]));
    }

    [FixtureFact]
    public async Task Pengajuan_SimpanStatusDanHapus()
    {
        var (settings, db) = await SiapAsync();
        await using var _ = db;
        var tgl = new DateTime(2026, 12, 8);
        var svc = new LogistikPengajuanService(settings, LogistikGudang.NonMedis);

        Assert.Equal("PBNM20261208001", await svc.NomorBerikutnyaAsync(tgl));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(tgl, "P1", " ", [new("N1", 1, 1000)]));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(tgl, "P1", "ket", [new("N1", 0, 1000)]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(tgl, "P1", "ket", [new("N1", 1, 1000), new("TIDAKADA", 1, 10)]));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM pengajuan_barang_nonmedis WHERE tanggal='2026-12-08'"));

        var no = await svc.SimpanAsync(tgl, "P1", "kebutuhan", [new("N1", 4, 900), new("N2", 1, 1800)]);
        Assert.Equal("PBNM20261208001", no);
        Assert.Equal("Proses Pengajuan", await db.StrAsync("SELECT status FROM pengajuan_barang_nonmedis WHERE no_pengajuan=@p0", no));
        Assert.Equal(3600d, Convert.ToDouble(await db.ScalarAsync("SELECT total FROM detail_pengajuan_barang_nonmedis WHERE kode_brng='N1'")));
        var daftar = Assert.Single(await svc.DaftarAsync(tgl, tgl, "kebutuhan"));
        Assert.Equal(5400d, Convert.ToDouble(daftar["total"]));
        await svc.UbahStatusAsync(no, "Disetujui");
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.UbahStatusAsync(no, "Disetujui"));
        await svc.UbahStatusAsync(no, "Ditolak");
        await svc.UbahStatusAsync(no, "Proses Pengajuan");
        await svc.HapusAsync(no);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM detail_pengajuan_barang_nonmedis WHERE no_pengajuan='PBNM20261208001'"));

        var dapur = new LogistikPengajuanService(settings, LogistikGudang.Dapur);
        Assert.Equal("PBD20261208001", await dapur.SimpanAsync(tgl, "P1", "beras", [new("D1", 10, 450)]));
    }
}
