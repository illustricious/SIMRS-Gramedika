using SimrsGramedika.Config;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class FarmasiBatalTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_FARMASI_BATAL_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_farmasi_batal_fixture.";
        }
    }

    [FixtureFact]
    public async Task BatalDanPengambilanUtd_MengembalikanStokDanJurnal()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_farmasi_batal_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_FARMASI_BATAL_FIXTURE_PORT")!),
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('A','A'),('B','B'),('C','C')");
        await db.ExecAsync("""
            INSERT INTO set_akun(Pengadaan_Obat,PPN_Masukan,Pemesanan_Obat,Kontra_Pemesanan_Obat,Stok_Keluar_Medis,Kontra_Stok_Keluar_Medis,
                Penjualan_Obat,HPP_Obat_Jual_Bebas,Persediaan_Obat_Jual_Bebas,Pengambilan_Utd,Kontra_Pengambilan_Utd,
                Pengambilan_Penunjang_Utd,Kontra_Pengambilan_Penunjang_Utd)
            VALUES('A','C','A','B','A','B','A','B','C','A','B','A','B')
            """);
        await db.ExecAsync("INSERT INTO bangsal(kd_bangsal,nm_bangsal,status) VALUES('G1','Gudang','1'),('G2','Depo','1')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES('P1','Petugas Uji','1')");
        await db.ExecAsync("INSERT INTO databarang(kode_brng,nama_brng,dasar,h_beli,status) VALUES('O1','Obat Uji',100,100,'1')");
        await db.ExecAsync("INSERT INTO ipsrsbarang(kode_brng,nama_brng,stok,harga,status) VALUES('N1','Barang Uji',10,50,'1')");
        await db.ExecAsync("INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur) VALUES('O1','G1',30,'',''),('O1','G2',0,'','')");

        async Task<double> Stok(string lokasi = "G1") =>
            Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM gudangbarang WHERE kode_brng='O1' AND kd_bangsal=@p0 AND no_batch='' AND no_faktur=''", lokasi));
        var kunci = (string k, string v) => new Dictionary<string, object?> { [k] = v };

        // Pengadaan & penerimaan: stok ditarik, dokumen hilang.
        await db.ExecAsync("INSERT INTO pembelian(no_faktur,total2,ppn,tagihan,kd_bangsal,kd_rek) VALUES('PB1',1000,0,1000,'G1','C')");
        await db.ExecAsync("INSERT INTO detailbeli(no_faktur,kode_brng,no_batch,jumlah2) VALUES('PB1','O1','',5)");
        await FarmasiBatalService.PengadaanAsync(settings, kunci("no_faktur", "PB1"), "uji");
        Assert.Equal(25, await Stok());
        await Assert.ThrowsAsync<InvalidOperationException>(() => FarmasiBatalService.PengadaanAsync(settings, kunci("no_faktur", "PB1"), "uji"));
        await db.ExecAsync("INSERT INTO pemesanan(no_faktur,total2,meterai,ppn,tagihan,kd_bangsal,status) VALUES('PS1',500,0,0,500,'G1','Sudah Dibayar')");
        await db.ExecAsync("INSERT INTO detailpesan(no_faktur,kode_brng,no_batch,jumlah2) VALUES('PS1','O1','',100)");
        await Assert.ThrowsAsync<InvalidOperationException>(() => FarmasiBatalService.PenerimaanAsync(settings, kunci("no_faktur", "PS1"), "uji"));
        await db.ExecAsync("UPDATE pemesanan SET status='Belum Dibayar' WHERE no_faktur='PS1'");
        // Stok tidak cukup: seluruh pembatalan dibatalkan.
        await Assert.ThrowsAsync<InvalidOperationException>(() => FarmasiBatalService.PenerimaanAsync(settings, kunci("no_faktur", "PS1"), "uji"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM pemesanan WHERE no_faktur='PS1'"));
        await db.ExecAsync("UPDATE detailpesan SET jumlah2=5 WHERE no_faktur='PS1'");
        await FarmasiBatalService.PenerimaanAsync(settings, kunci("no_faktur", "PS1"), "uji");
        Assert.Equal(20, await Stok());

        // Penjualan & stok keluar: stok kembali.
        await db.ExecAsync("INSERT INTO penjualan(nota_jual,status,ongkir,ppn,kd_bangsal,kd_rek) VALUES('PJ1','Sudah Dibayar',0,0,'G1','C')");
        await db.ExecAsync("INSERT INTO detailjual(nota_jual,kode_brng,jumlah,total,h_beli,no_batch,no_faktur) VALUES('PJ1','O1',3,450,100,'','')");
        await FarmasiBatalService.PenjualanAsync(settings, kunci("nota_jual", "PJ1"), "uji");
        Assert.Equal(23, await Stok());
        await db.ExecAsync("INSERT INTO pengeluaran_obat_bhp(no_keluar,tanggal,kd_bangsal) VALUES('SK1','2026-12-01','G1')");
        await db.ExecAsync("INSERT INTO detail_pengeluaran_obat_bhp(no_keluar,kode_brng,jumlah,total,no_batch,no_faktur) VALUES('SK1','O1',2,200,'','')");
        await FarmasiBatalService.StokKeluarAsync(settings, kunci("no_keluar", "SK1"), "uji");
        Assert.Equal(25, await Stok());

        await db.ExecAsync("INSERT INTO permintaan_medis(no_permintaan,status) VALUES('PM1','Disetujui')");
        await Assert.ThrowsAsync<InvalidOperationException>(() => FarmasiBatalService.PermintaanAsync(settings, kunci("no_permintaan", "PM1"), "uji"));

        // Mutasi G1 -> G2 dibatalkan.
        await db.ExecAsync("INSERT INTO mutasibarang VALUES('O1',4,100,'G1','G2','2026-12-01 08:00:00','uji','','')");
        var repo = new MasterRepository(settings);
        var mutasi = ReferensiTerkait.Tiles["btnMutasiBarang"][0];
        var baris = (await repo.ListAsync(mutasi, "", new DateTime(2026, 12, 1), new DateTime(2026, 12, 1))).Single();
        var k = mutasi.Keys.ToDictionary(f => f.Column, f => baris[f.Column]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.RunActionAsync(mutasi.Actions[0], k, "uji"));
        await db.ExecAsync("UPDATE gudangbarang SET stok=4 WHERE kode_brng='O1' AND kd_bangsal='G2'");
        await repo.RunActionAsync(mutasi.Actions[0], k, "uji");
        Assert.Equal(29, await Stok()); Assert.Equal(0, await Stok("G2"));

        // UTD: ambil lalu hapus.
        var medis = ReferensiTerkait.Tiles["btnPengambilanUTD"][0];
        var waktu = new DateTime(2026, 12, 2, 9, 0, 0);
        await repo.SaveAsync(medis, new() { ["kode_brng"] = "O1", ["kd_bangsal_dr"] = "G1", ["tanggal"] = waktu, ["jml"] = 4d, ["keterangan"] = "uji", ["no_batch"] = "", ["no_faktur"] = "" }, null);
        Assert.Equal(25, await Stok());
        await repo.DeleteAsync(medis, new() { ["kode_brng"] = "O1", ["tanggal"] = waktu, ["no_batch"] = "", ["no_faktur"] = "" });
        Assert.Equal(29, await Stok());

        var penunjang = ReferensiTerkait.Tiles["btnPengambilanPenunjangUTD"][0];
        await repo.SaveAsync(penunjang, new() { ["kode_brng"] = "N1", ["nip"] = "P1", ["tanggal"] = waktu, ["jml"] = 3d, ["keterangan"] = "uji" }, null);
        Assert.Equal(7, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));
        await repo.DeleteAsync(penunjang, new() { ["kode_brng"] = "N1", ["nip"] = "P1", ["tanggal"] = waktu });
        Assert.Equal(10, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM ipsrsbarang WHERE kode_brng='N1'")));

        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM (SELECT no_jurnal FROM detailjurnal GROUP BY no_jurnal HAVING SUM(debet)<>SUM(kredit)) x"));
        // Daftar batal terbuka untuk semua jenis.
        foreach (var tile in new[] { "btnPembelian", "btnPemesanan", "btnPenjualan", "btnStokKeluarMedis", "btnPermintaanMedis" })
            await repo.ListAsync(ReferensiTerkait.Tiles[tile][0], "", DateTime.Today.AddYears(-1), DateTime.Today);
    }
}
