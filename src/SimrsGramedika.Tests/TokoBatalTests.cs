using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class TokoBatalTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_TOKO_BATAL_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_toko_batal_fixture.";
        }
    }

    [FixtureFact]
    public async Task BatalSemuaTransaksi_StokDanJurnalKembali_DanYangTerpakaiDitolak()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_toko_batal_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_TOKO_BATAL_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO tokobarang(kode_brng,nama_brng,kode_sat,jenis,stok,dasar,h_beli,distributor,grosir,retail,status) VALUES('T1','Gula','PCS','J1',10,600,600,700,800,1000,'1')");
        await db.ExecAsync("INSERT INTO tokomember(no_member,nama) VALUES('M1','Member Uji')");
        await db.ExecAsync("INSERT INTO tokosuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier Uji')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");
        var akunSet = new[] { "Penjualan_Toko", "HPP_Barang_Toko", "Persediaan_Barang_Toko", "Piutang_Toko", "Kontra_Piutang_Toko", "Pengadaan_Toko",
            "PPN_Masukan", "Penerimaan_Toko", "Kontra_Penerimaan_Toko", "Retur_Beli_Toko", "Kontra_Retur_Beli_Toko", "Retur_Jual_Toko",
            "Kontra_Retur_Jual_Toko", "Retur_Piutang_Toko", "Kontra_Retur_Piutang_Toko" };
        var kode = akunSet.Select((_, i) => "R" + i.ToString("00")).ToArray();
        foreach (var k in kode.Append("KAS")) await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES(@p0,@p0)", k);
        await db.ExecAsync($"INSERT INTO set_akun({string.Join(',', akunSet)}) VALUES({string.Join(',', kode.Select(k => $"'{k}'"))})");
        await db.ExecAsync("INSERT INTO akun_bayar(nama_bayar,kd_rek,ppn) VALUES('Kas Tunai','KAS',0)");

        var tgl = new DateTime(2026, 12, 4);
        var batal = new TokoBatalService(settings);
        async Task<double> Stok() => Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM tokobarang WHERE kode_brng='T1'"));
        // Setiap rekening harus kembali nol: jurnal batal membalik jurnal asal.
        async Task JurnalNihil() => Assert.Equal(0, await db.CountAsync(
            "SELECT COUNT(*) FROM (SELECT kd_rek FROM detailjurnal GROUP BY kd_rek HAVING ABS(SUM(debet)-SUM(kredit))>0.001) x"));
        TokoBeliBaris[] beli = [new("T1", 5, 600, 0, false, 600, 700, 800, 1000)];

        // Pengadaan lalu retur ke suplier: pengadaan tidak bisa dibatalkan sebelum returnya.
        var faktur = await new TokoPengadaanService(settings).SimpanAsync(new TokoBeliHeader("S1", "P1", tgl, "Kas Tunai", 10, 500), beli, "P1", false);
        var returBeli = await new TokoReturBeliService(settings).SimpanAsync(tgl, "S1", "P1", "rusak", [new("T1", 2, 600, faktur)], "P1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => batal.PengadaanAsync(faktur, "P1"));
        await batal.ReturBeliAsync(returBeli, "P1");
        await batal.PengadaanAsync(faktur, "P1");
        Assert.Equal(10d, await Stok());
        await JurnalNihil();
        await Assert.ThrowsAsync<InvalidOperationException>(() => batal.PengadaanAsync(faktur, "P1"));

        // Penerimaan: hanya selama Belum Dibayar, dan stok tidak boleh minus.
        var terima = await new TokoPenerimaanService(settings).SimpanAsync(
            new LogistikTerimaHeader("-", "S1", "P1", tgl, tgl, tgl, 10, 0), beli, "P1", false);
        await db.ExecAsync("UPDATE tokopemesanan SET status='Sudah Dibayar'");
        await Assert.ThrowsAsync<InvalidOperationException>(() => batal.PenerimaanAsync(terima, "P1"));
        await db.ExecAsync("UPDATE tokopemesanan SET status='Belum Dibayar'");
        await db.ExecAsync("UPDATE tokobarang SET stok=1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => batal.PenerimaanAsync(terima, "P1"));
        await db.ExecAsync("UPDATE tokobarang SET stok=15");
        await batal.PenerimaanAsync(terima, "P1");
        Assert.Equal(10d, await Stok());
        await JurnalNihil();

        // Penjualan lalu retur jual.
        var jual = await new TokoPenjualanService(settings).SimpanAsync(
            new TokoJualHeader(tgl, "P1", "M1", "uji", "Retail", 100, 10, "Kas Tunai"), [new("T1", 3, 1000, 0, 0)], "P1");
        var returJual = await new TokoReturJualService(settings).SimpanAsync(new TokoReturJualHeader(tgl, "P1", "M1", "rusak"), [new("T1", jual, 1, 1000)], "P1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => batal.PenjualanAsync(jual, "P1"));
        await batal.ReturJualAsync(returJual, "P1");
        await batal.PenjualanAsync(jual, "P1");
        Assert.Equal(10d, await Stok());
        await JurnalNihil();

        // Piutang, cicilan, dan retur piutang.
        var piutang = await new TokoPiutangService(settings).SimpanAsync(
            new TokoPiutangHeader(tgl, "P1", "M1", "uji", "Retail", 0, 500, tgl.AddDays(30)), [new("T1", 4, 1000, 0)], "P1");
        await new TokoBayarPiutangService(settings).SimpanAsync(new TokoBayarPiutangInput(tgl, "M1", piutang, 1000, "cicil", "Kas Tunai"), "P1");
        var returPiutang = await new TokoReturPiutangService(settings).SimpanAsync(
            new TokoReturPiutangHeader(tgl, "P1", "M1", "rusak"), [new("T1", piutang, 1, 1000)], "P1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => batal.PiutangAsync(piutang, "P1"));
        var cicilan = Assert.Single(await new TokoBayarPiutangService(settings).DaftarAsync(tgl, tgl, ""));
        await batal.BayarPiutangAsync(tgl, cicilan.S("no_member"), piutang, cicilan.S("kd_rek"), cicilan.S("kd_rek_kontra"), "P1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => batal.PiutangAsync(piutang, "P1"));
        await batal.ReturPiutangAsync(returPiutang, "P1");
        await batal.PiutangAsync(piutang, "P1");
        Assert.Equal(10d, await Stok());
        await JurnalNihil();

        foreach (var t in new[] { "tokopembelian", "tokoreturbeli", "tokopemesanan", "tokopenjualan", "tokoreturjual", "tokopiutang",
                     "toko_bayar_piutang", "tokoreturpiutang", "toko_detail_beli", "toko_detail_jual", "toko_detail_piutang" })
            Assert.Equal(0, await db.CountAsync($"SELECT COUNT(*) FROM {t}"));
        Assert.True(await db.CountAsync("SELECT COUNT(*) FROM toko_riwayat_barang WHERE status='Hapus'") >= 7);
    }
}
