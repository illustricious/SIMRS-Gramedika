using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class TokoPenerimaanTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_TOKO_PENERIMAAN_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_toko_penerimaan_fixture.";
        }
    }

    [FixtureFact]
    public async Task PengajuanSuratPenerimaan_BerurutanSampaiStokDanJurnal()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_toko_penerimaan_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_TOKO_PENERIMAAN_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO tokobarang(kode_brng,nama_brng,kode_sat,jenis,stok,dasar,h_beli,distributor,grosir,retail,status) VALUES('T1','Gula','PCS','J1',10,600,650,700,800,1000,'1')");
        await db.ExecAsync("INSERT INTO tokosuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier Toko')");
        await db.ExecAsync("INSERT INTO pegawai(nik,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('5PN','Penerimaan Toko'),('PPN','PPN Masukan'),('HUT','Hutang Toko')");
        await db.ExecAsync("INSERT INTO set_akun(Penerimaan_Toko,Kontra_Penerimaan_Toko,PPN_Masukan) VALUES('5PN','HUT','PPN')");
        var tgl = new DateTime(2026, 12, 8);

        var ajuan = new LogistikPengajuanService(settings, LogistikGudang.Toko);
        Assert.Equal(650d, (await ajuan.BarangAsync("gula")).Single().Harga);
        var noAjuan = await ajuan.SimpanAsync(tgl, "P1", "Stok menipis", [new("T1", 5, 640)]);
        Assert.Equal("PBNM20261208001", noAjuan);
        await ajuan.UbahStatusAsync(noAjuan, "Disetujui");
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM toko_detail_pengajuan_barang"));

        var surat = new LogistikSuratPemesananService(settings, LogistikGudang.Toko);
        Assert.Equal(noAjuan, (await surat.PengajuanDisetujuiAsync()).Single().No);
        Assert.Equal(640d, (await surat.BacaPengajuanAsync(noAjuan)).Single().Harga);
        var noSurat = await surat.SimpanAsync(new("S1", "P1", tgl, 11, 500), [new("T1", 5, 1000, 10, false)]);
        Assert.Equal("SPT20261208001", noSurat);

        var terima = new TokoPenerimaanService(settings);
        Assert.Equal(noSurat, (await terima.SuratTerbukaAsync()).Single().No);
        var isi = await terima.BacaSuratAsync(noSurat);
        Assert.Equal("S1", isi.Suplier);
        Assert.Equal(11d, isi.PpnPersen);
        Assert.Equal(1000d, isi.Baris.Single().Harga);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));

        var h = new LogistikTerimaHeader(noSurat, "S1", "P1", tgl, tgl, tgl.AddDays(30), 11, 500);
        TokoBeliBaris B(string k, double j) => new(k, j, 1000, 10, true, 660, 750, 850, 1100);
        await Assert.ThrowsAsync<ArgumentException>(() => terima.SimpanAsync(h with { NoOrder = "" }, [B("T1", 5)], "P1", true));
        await Assert.ThrowsAsync<InvalidOperationException>(() => terima.SimpanAsync(h, [B("T1", 5), B("TIDAKADA", 1)], "P1", true));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM tokopemesanan"));

        var no = await terima.SimpanAsync(h, [B("T1", 5)], "P1", true);
        Assert.Equal("PNT20261208001", no);
        var head = await db.FirstAsync("SELECT * FROM tokopemesanan WHERE no_faktur=@p0", no);
        Assert.Equal("Belum Dibayar", head!.S("status"));
        Assert.Equal(4500d + 495 + 500, Convert.ToDouble(head["tagihan"]));
        Assert.Equal(15d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'")));
        Assert.Equal(660d, Convert.ToDouble(await db.ScalarAsync("SELECT dasar FROM tokobarang WHERE kode_brng='T1'")));
        Assert.Equal("Penerimaan", await db.StrAsync("SELECT posisi FROM toko_riwayat_barang WHERE kode_brng='T1'"));
        Assert.Equal(5000d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE kd_rek='5PN'")));
        Assert.Equal(5495d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE kd_rek='HUT'")));
        Assert.Single(await terima.DaftarAsync(tgl, tgl, ""));
        await surat.UbahStatusAsync(noSurat, "Sudah Datang");
        Assert.Empty(await terima.SuratTerbukaAsync());
    }
}
