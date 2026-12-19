using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class LogistikBatalTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_LOGISTIK_BATAL_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_logistik_batal_fixture.";
        }
    }

    [FixtureFact]
    public async Task BatalNonMedisDanDapur_StokDanJurnalKembali_DanYangTerpakaiDitolak()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_logistik_batal_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_LOGISTIK_BATAL_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('PCS','Pcs')");
        await db.ExecAsync("INSERT INTO ipsrsbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('B1','Kertas','PCS','J1',10,1000,'1')");
        await db.ExecAsync("INSERT INTO dapurbarang(kode_brng,nama_brng,kode_sat,jenis,stok,harga,status) VALUES('B1','Beras','PCS','Kering',10,1000,'1')");
        await db.ExecAsync("INSERT INTO ipsrssuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier')");
        await db.ExecAsync("INSERT INTO dapursuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier')");
        await db.ExecAsync("INSERT INTO pemberihibah(kode_pemberi,nama_pemberi) VALUES('H1','Pemberi')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES('P1','Petugas Uji')");

        // Tiap kolom set_akun/set_akun2 mendapat rekening sendiri supaya jurnal balik ke rekening yang salah ketahuan.
        var nomor = 0;
        async Task Isi(string tabel, params string[] kolom)
        {
            var kode = kolom.Select(_ => "R" + (nomor++).ToString("00")).ToArray();
            foreach (var k in kode) await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES(@p0,@p0)", k);
            await db.ExecAsync($"INSERT INTO {tabel}({string.Join(',', kolom)}) VALUES({string.Join(',', kode.Select(k => $"'{k}'"))})");
        }
        await Isi("set_akun", "Pengadaan_Ipsrs", "Pengadaan_Dapur", "PPN_Masukan", "Penerimaan_NonMedis", "Kontra_Penerimaan_NonMedis",
            "Stok_Keluar_Ipsrs", "Kontra_Stok_Keluar_Ipsrs", "Stok_Keluar_Dapur", "Kontra_Stok_Keluar_Dapur", "Retur_Beli_Non_Medis",
            "Kontra_Retur_Beli_Non_Medis", "Hibah_Non_Medis", "Kontra_Hibah_Non_Medis");
        await Isi("set_akun2", "Penerimaan_Dapur", "Kontra_Penerimaan_Dapur", "Retur_Beli_Dapur", "Kontra_Retur_Beli_Dapur", "Hibah_Dapur", "Kontra_Hibah_Dapur");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('KAS','Kas')");
        await db.ExecAsync("INSERT INTO akun_bayar(nama_bayar,kd_rek,ppn) VALUES('Kas Tunai','KAS',0)");
        var tgl = new DateTime(2026, 12, 4);

        foreach (var gudang in new[] { LogistikGudang.NonMedis, LogistikGudang.Dapur })
        {
            var p = gudang == LogistikGudang.Dapur ? "dapur" : "ipsrs";
            var batal = new LogistikBatalService(settings, gudang);
            async Task<double> Stok() => Convert.ToDouble(await db.ScalarAsync($"SELECT stok FROM {p}barang WHERE kode_brng='B1'"));
            async Task Pulih()
            {
                Assert.Equal(10d, await Stok());
                Assert.Equal(0, await db.CountAsync(
                    "SELECT COUNT(*) FROM (SELECT kd_rek FROM detailjurnal GROUP BY kd_rek HAVING ABS(SUM(debet)-SUM(kredit))>0.001) x"));
            }

            var faktur = await new LogistikPengadaanService(settings, gudang).SimpanAsync(
                new LogistikBeliHeader("S1", "P1", tgl, "Kas Tunai", 10, 500), [new("B1", 5, 1000, 0, false)], "P1", false);
            var retur = await new LogistikReturBeliService(settings, gudang).SimpanAsync(tgl, "S1", "P1", "rusak", [new("B1", 2, 1000, faktur)], "P1");
            await Assert.ThrowsAsync<InvalidOperationException>(() => batal.PengadaanAsync(faktur, "P1"));
            await batal.ReturBeliAsync(retur, "P1");
            await batal.PengadaanAsync(faktur, "P1");
            await Pulih();
            await Assert.ThrowsAsync<InvalidOperationException>(() => batal.PengadaanAsync(faktur, "P1"));

            var terima = await new LogistikPenerimaanService(settings, gudang).SimpanAsync(
                new LogistikTerimaHeader("-", "S1", "P1", tgl, tgl, tgl, 10, 0), [new("B1", 5, 1000, 0, false)], "P1", false);
            await db.ExecAsync($"UPDATE {p}pemesanan SET status='Sudah Dibayar'");
            await Assert.ThrowsAsync<InvalidOperationException>(() => batal.PenerimaanAsync(terima, "P1"));
            await db.ExecAsync($"UPDATE {p}pemesanan SET status='Belum Dibayar'");
            await db.ExecAsync($"UPDATE {p}barang SET stok=1");
            await Assert.ThrowsAsync<InvalidOperationException>(() => batal.PenerimaanAsync(terima, "P1"));
            await db.ExecAsync($"UPDATE {p}barang SET stok=15");
            await batal.PenerimaanAsync(terima, "P1");
            await Pulih();

            var keluar = await new LogistikStokKeluarService(settings, gudang).SimpanAsync(tgl, "P1", "pakai", [new("B1", 3)], "P1");
            Assert.Equal(7d, await Stok());
            await batal.StokKeluarAsync(keluar, "P1");
            await Pulih();

            var hibah = await new LogistikHibahService(settings, gudang).SimpanAsync(tgl, "H1", "P1", "hibah", [new("B1", 4, 1000)], "P1");
            await batal.HibahAsync(hibah, "P1");
            await Pulih();

            foreach (var t in new[] { p + "pembelian", p + "detailbeli", p + "pemesanan", p + "detailpesan", p + "pengeluaran",
                         p + "detailpengeluaran", p + "returbeli", p + "_detail_returbeli", p + "_hibah", p + "_detail_hibah" })
                Assert.Equal(0, await db.CountAsync($"SELECT COUNT(*) FROM {t}"));
            Assert.Equal(5, await db.CountAsync($"SELECT COUNT(*) FROM {p}_riwayat_barang WHERE status='Hapus'"));
        }
    }
}
