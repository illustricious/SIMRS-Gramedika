using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class PenjualanRacikanTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_RACIKAN_JUAL_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_racikan_jual_fixture.";
        }
    }

    [FixtureFact]
    public async Task PenjualanRacikanMenulisRacikanDetailStokJurnalDanBisaDiverifikasi()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_racikan_jual_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_RACIKAN_JUAL_FIXTURE_PORT")!) };
        await using var sql = await Db.OpenAsync(settings);
        await sql.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        await sql.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES ('RM','Pasien Sintetis')");
        await sql.ExecAsync("INSERT INTO bangsal(kd_bangsal,nm_bangsal,status) VALUES ('F.A','Farmasi Uji','1')");
        await sql.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES ('PT','Petugas Uji','1')");
        await sql.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES ('TB','Tablet')");
        await sql.ExecAsync("INSERT INTO databarang(kode_brng,nama_brng,status,jualbebas,dasar,kode_sat) VALUES ('OB','Obat Satu','1',5000,3000,'TB'),('OC','Obat Dua','1',5000,3000,'TB')");
        await sql.ExecAsync("INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur) VALUES ('OB','F.A',6,'',''),('OC','F.A',6,'','')");
        await sql.ExecAsync("INSERT INTO metode_racik(kd_racik,nm_racik) VALUES ('R1','Puyer')");
        await sql.ExecAsync("INSERT INTO set_nota(verifikasi_penjualan_di_kasir,tampilkan_ppnobat_ralan) VALUES ('No','No')");
        await sql.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES ('KAS','Kas'),('PEND','Penjualan'),('HPP','HPP'),('STOK','Stok')");
        await sql.ExecAsync("INSERT INTO akun_bayar(nama_bayar,kd_rek,ppn) VALUES ('Tunai','KAS',0)");
        await sql.ExecAsync("INSERT INTO set_akun(Penjualan_Obat,HPP_Obat_Jual_Bebas,Persediaan_Obat_Jual_Bebas) VALUES ('PEND','HPP','STOK')");
        var user = new AuthenticatedUser { UserId = "PT", Permissions = new HashSet<string> { "penjualan_obat", "kasir_ralan" } };
        var sale = new PenjualanTunaiService(settings, user);
        var biasa = new PenjualanLineInput("OB", 1, 5000, 0, 0, null, null);
        var racikObat = new PenjualanLineInput("OC", 2, 5000, 0, 0, null, null);
        var racik = new PenjualanRacikanInput("Puyer Batuk", "R1", 10, "3 x 1 bungkus", "Sesudah makan", [racikObat]);

        // Barang yang sama di baris biasa dan racikan ditolak (satu nota tidak boleh punya dua baris yang sama).
        await Assert.ThrowsAsync<ArgumentException>(() => sale.SimpanAsync([biasa], "Uji", "PT", "RM", "F.A", "Tunai", 99999, false,
            [racik with { Items = [biasa] }]));
        // Metode tidak dikenal: semuanya batal.
        await Assert.ThrowsAsync<InvalidOperationException>(() => sale.SimpanAsync([biasa], "Uji", "PT", "RM", "F.A", "Tunai", 99999, false,
            [racik with { KdRacik = "ZZ" }]));
        // Racikan tanpa nama atau tanpa obat ditolak.
        await Assert.ThrowsAsync<ArgumentException>(() => sale.SimpanAsync([biasa], "Uji", "PT", "RM", "F.A", "Tunai", 99999, false, [racik with { NamaRacik = " " }]));
        await Assert.ThrowsAsync<ArgumentException>(() => sale.SimpanAsync([biasa], "Uji", "PT", "RM", "F.A", "Tunai", 99999, false, [racik with { Items = [] }]));
        Assert.Equal((0, 12), (await sql.CountAsync("SELECT COUNT(*) FROM penjualan"), await sql.CountAsync("SELECT SUM(stok) FROM gudangbarang")));

        // Total 5000 + 2x5000 = 15000; uang kurang ditolak, cukup tersimpan.
        await Assert.ThrowsAsync<InvalidOperationException>(() => sale.SimpanAsync([biasa], "Uji", "PT", "RM", "F.A", "Tunai", 14999, false, [racik]));
        var nota = await sale.SimpanAsync([biasa], "Uji", "PT", "RM", "F.A", "Tunai", 15000, false, [racik]);
        Assert.Equal((1, 2, 1), (
            await sql.CountAsync("SELECT COUNT(*) FROM obat_racikan_jual WHERE nota_jual=@p0", nota),
            await sql.CountAsync("SELECT COUNT(*) FROM detailjual WHERE nota_jual=@p0", nota),
            await sql.CountAsync("SELECT COUNT(*) FROM detail_obat_racikan_jual WHERE nota_jual=@p0 AND no_racik='1' AND kode_brng='OC'", nota)));
        Assert.Equal(("Puyer Batuk", "R1", 10, "3 x 1 bungkus", "Sesudah makan"), (
            await sql.StrAsync("SELECT nama_racik FROM obat_racikan_jual WHERE nota_jual=@p0", nota),
            await sql.StrAsync("SELECT kd_racik FROM obat_racikan_jual WHERE nota_jual=@p0", nota),
            await sql.CountAsync("SELECT jml_dr FROM obat_racikan_jual WHERE nota_jual=@p0", nota),
            await sql.StrAsync("SELECT aturan_pakai FROM obat_racikan_jual WHERE nota_jual=@p0", nota),
            await sql.StrAsync("SELECT keterangan FROM obat_racikan_jual WHERE nota_jual=@p0", nota)));
        Assert.Equal((5, 4), (
            await sql.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng='OB'"), await sql.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng='OC'")));
        Assert.Equal((15000, 9000, 9000), (
            await sql.CountAsync("SELECT debet FROM detailjurnal WHERE kd_rek='KAS'"),
            await sql.CountAsync("SELECT debet FROM detailjurnal WHERE kd_rek='HPP'"),
            await sql.CountAsync("SELECT kredit FROM detailjurnal WHERE kd_rek='STOK'")));

        // Mode verifikasi Kasir: nota berracikan disimpan menunggu, lalu diverifikasi (stok dan jurnal baru terjadi saat itu).
        await sql.ExecAsync("UPDATE set_nota SET verifikasi_penjualan_di_kasir='Yes'");
        var menunggu = await sale.SimpanAsync([], "Uji", "PT", "RM", "F.A", "", 0, true, [racik with { Items = [new("OC", 1, 5000, 0, 0, null, null)] }]);
        Assert.Equal(("Belum Dibayar", 4), (await sql.StrAsync("SELECT status FROM penjualan WHERE nota_jual=@p0", menunggu),
            await sql.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng='OC'")));
        await sale.VerifikasiAsync(menunggu, "Tunai", 5000);
        Assert.Equal(("Sudah Dibayar", 3, 1), (await sql.StrAsync("SELECT status FROM penjualan WHERE nota_jual=@p0", menunggu),
            await sql.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng='OC'"),
            await sql.CountAsync("SELECT COUNT(*) FROM obat_racikan_jual WHERE nota_jual=@p0", menunggu)));

        // Retur satu bahan racikan dari nota lunas: stok kembali, racikan tetap tercatat, jurnal retur terposting.
        await sql.ExecAsync("UPDATE set_akun SET Retur_Dari_pembeli='PEND',Kontra_Retur_Dari_Pembeli='KAS'");
        var retur = new ReturJualRepository(settings, new AuthenticatedUser { UserId = "PT", Permissions = new HashSet<string> { ReturJualRepository.Permission } });
        Assert.Contains(await retur.CariNotaAsync(nota), r => r.S("nota_jual") == nota);
        var bahan = Assert.Single(await retur.BarangNotaAsync(nota), x => x.Kode == "OC");
        Assert.Equal(2d, bahan.Sisa);
        var no = await retur.NomorBerikutnyaAsync(DateTime.Today);
        await retur.SimpanAsync(no, DateTime.Today, "PT", nota, [new(nota, "OC", bahan.KodeSat, bahan.Harga, 1)]);
        Assert.Equal((4, 1, 5000), (
            await sql.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng='OC'"),
            await sql.CountAsync("SELECT COUNT(*) FROM obat_racikan_jual WHERE nota_jual=@p0", nota),
            await sql.CountAsync("SELECT SUM(subtotal) FROM detreturjual WHERE no_retur_jual=@p0", no)));
        Assert.Equal(1d, Assert.Single(await retur.BarangNotaAsync(nota), x => x.Kode == "OC").Sisa);
        await Assert.ThrowsAsync<InvalidOperationException>(() => retur.SimpanAsync(no + "X", DateTime.Today, "PT", nota,
            [new(nota, "OC", bahan.KodeSat, bahan.Harga, 2)]));
    }
}
