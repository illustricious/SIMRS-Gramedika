using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class PiutangObatTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PIUTANG_OBAT_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_piutang_obat_fixture.";
        }
    }

    [FixtureFact]
    public async Task SimpanMencatatStokDanJurnalSertaRollbackJikaStokBerubah()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_piutang_obat_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PIUTANG_OBAT_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES('RM01','Pasien Sintetis')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES('PT01','Petugas Sintetis','1')");
        await db.ExecAsync("INSERT INTO bangsal(kd_bangsal,nm_bangsal,status) VALUES('F.A','Farmasi','1')");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('TAB','Tablet')");
        await db.ExecAsync("INSERT INTO databarang(kode_brng,nama_brng,kode_sat,status) VALUES('OB01','Obat Sintetis','TAB','1'),('OB02','Obat Kedua','TAB','1')");
        await db.ExecAsync("INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur) VALUES('OB01','F.A',10,'',''),('OB02','F.A',1,'','')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('PIO','Piutang'),('KPO','Kontra Piutang')");
        await db.ExecAsync("INSERT INTO set_akun(Piutang_Obat,Kontra_Piutang_Obat) VALUES('PIO','KPO')");
        var repo = new PiutangObatRepository(settings);
        var header = new PiutangHeader("PD01", DateTime.Today, DateTime.Today.AddDays(30), "PT01", "RM01", "Pasien Sintetis", "", "Jual Bebas", "F.A", "Farmasi", 10, 1000, 2000);
        PiutangObatLine Line(string kode, double jumlah) => new() { Kode = kode, Nama = kode, KodeSatuan = "TAB", Satuan = "Tablet", HargaJual = 5000, HargaBeli = 3000, Stok = 10, Jumlah = jumlah, DiskonPersen = 10 };
        await repo.SimpanAsync(header, [Line("OB01", 2)], "PT01");
        var ditemukan = await repo.CariNotaAsync(DateTime.Today, DateTime.Today, "Obat Sintetis");
        Assert.Single(ditemukan);
        Assert.Equal("PD01", ditemukan[0].S("nota_piutang"));
        Assert.Empty(await repo.CariNotaAsync(DateTime.Today.AddDays(-2), DateTime.Today.AddDays(-1), "PD01"));
        Assert.Empty(await repo.CariNotaAsync(DateTime.Today, DateTime.Today, "tidak ditemukan"));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.CariNotaAsync(DateTime.Today, DateTime.Today.AddDays(-1), ""));
        var rincian = await repo.RincianNotaAsync("PD01");
        Assert.Single(rincian);
        Assert.Equal("OB01", rincian[0].S("kode_brng"));
        Assert.Equal(9000, rincian[0].D("total"));
        var notaCetak = await repo.HeaderNotaAsync("PD01");
        Assert.NotNull(notaCetak);
        Assert.Equal("Pasien Sintetis", notaCetak.S("nm_pasien"));
        Assert.Equal(900, notaCetak.D("ppn"));
        Assert.Equal(1000, notaCetak.D("ongkir"));
        Assert.Equal(2000, notaCetak.D("uangmuka"));
        Assert.Equal(8900, notaCetak.D("sisapiutang"));
        Assert.Null(await repo.HeaderNotaAsync("TIDAK ADA"));
        await db.ExecAsync("INSERT INTO bayar_piutang(tgl_bayar,no_rkm_medis,besar_cicilan,catatan,no_rawat,kd_rek,kd_rek_kontra,diskon_piutang,kd_rek_diskon_piutang,tidak_terbayar,kd_rek_tidak_terbayar) VALUES(CURRENT_DATE,'RM01',2000,'Cicilan sintetis','PD01','PIO','KPO',500,'PIO',400,'KPO')");
        var sesudahBayar = Assert.Single(await repo.CariNotaAsync(DateTime.Today, DateTime.Today, "PD01"));
        Assert.Equal(8900, sesudahBayar.D("sisapiutang"));
        Assert.Equal(6000, sesudahBayar.D("sisa_terkini"));
        var service = new PiutangPasienService(settings, new AuthenticatedUser { Permissions = new HashSet<string> { PiutangPasienService.Izin } });
        var cicilan = Assert.Single(await service.RiwayatAsync("PD01"));
        Assert.Equal(2000m, cicilan.Cicilan);
        Assert.Equal(500m, cicilan.Diskon);
        Assert.Equal(400m, cicilan.TidakTerbayar);
        var tanpaIzin = new PiutangPasienService(settings, new AuthenticatedUser());
        await Assert.ThrowsAsync<InvalidOperationException>(() => tanpaIzin.RiwayatAsync("PD01"));
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('KAS','Kas'),('BNK','Bank'),('DSK','Diskon'),('HPS','Tak Terbayar')");
        await db.ExecAsync("INSERT INTO akun_bayar VALUES('Tunai','KAS',0),('Transfer','BNK',0)");
        await db.ExecAsync("UPDATE set_akun SET Diskon_Piutang='DSK',Piutang_Tidak_Terbayar='HPS'");
        var user = new AuthenticatedUser { UserId = "uji", Permissions = new HashSet<string> { PiutangPasienService.Izin } };
        var bayar = new BayarPiutangObatService(settings, user);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new BayarPiutangObatService(settings, new()).BayarAsync("PD01", 6000, "Tunai", 1000, 0, 0, "uji"));
        await Assert.ThrowsAsync<ArgumentException>(() => bayar.BayarAsync("PD01", 6000, "Tunai", 6000, 1, 0, "uji"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => bayar.BayarAsync("PD01", 6000, "Tidak Ada", 1000, 0, 0, "uji"));
        async Task<bool> CobaBayar(string akun)
        {
            try { await bayar.BayarAsync("PD01", 6000, akun, 3000, 500, 500, "Cicilan uji"); return true; }
            catch (InvalidOperationException) { return false; }
        }
        var hasil = await Task.WhenAll(CobaBayar("Tunai"), CobaBayar("Transfer"));
        Assert.Single(hasil.Where(x => x));
        Assert.Equal(2000, Assert.Single(await repo.CariNotaAsync(DateTime.Today, DateTime.Today, "PD01")).D("sisa_terkini"));
        Assert.Equal(2, await db.CountAsync("SELECT COUNT(*) FROM bayar_piutang WHERE no_rawat='PD01'"));
        Assert.Equal(4000, await db.CountAsync("SELECT kredit FROM detailjurnal WHERE kd_rek='PIO' AND no_jurnal=(SELECT no_jurnal FROM jurnal WHERE no_bukti='PD01' AND keterangan LIKE 'BAYAR PIUTANG%')"));
        Assert.Equal(500, await db.CountAsync("SELECT debet FROM detailjurnal WHERE kd_rek='DSK' AND no_jurnal=(SELECT no_jurnal FROM jurnal WHERE no_bukti='PD01' AND keterangan LIKE 'BAYAR PIUTANG%')"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => bayar.BayarAsync("PD01", 6000, "Tunai", 1000, 0, 0, "usang"));
        var tercatat = (await service.RiwayatAsync("PD01")).Single(x => x.Catatan == "Cicilan uji");
        await Assert.ThrowsAsync<InvalidOperationException>(() => new BayarPiutangObatService(settings, new()).BatalkanAsync("PD01", tercatat));
        await Assert.ThrowsAsync<InvalidOperationException>(() => bayar.BatalkanAsync("PD01", tercatat with { Diskon = 999 }));
        // Rekening yang hilang membuat jurnal pembalik gagal; penghapusan pembayaran harus ikut rollback.
        await db.ExecAsync("DELETE FROM rekening WHERE kd_rek='DSK'");
        var gagalJurnal = await Assert.ThrowsAsync<MySqlConnector.MySqlException>(() => bayar.BatalkanAsync("PD01", tercatat));
        Assert.Equal(1452, gagalJurnal.Number);
        Assert.Equal(2, await db.CountAsync("SELECT COUNT(*) FROM bayar_piutang WHERE no_rawat='PD01'"));
        Assert.Equal(2000, Assert.Single(await repo.CariNotaAsync(DateTime.Today, DateTime.Today, "PD01")).D("sisa_terkini"));
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('DSK','Diskon')");
        await db.ExecAsync("UPDATE set_akun SET Piutang_Obat='KPO',Diskon_Piutang='KPO'");
        await bayar.BatalkanAsync("PD01", tercatat);
        Assert.Equal(6000, Assert.Single(await repo.CariNotaAsync(DateTime.Today, DateTime.Today, "PD01")).D("sisa_terkini"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM bayar_piutang WHERE no_rawat='PD01'"));
        Assert.Equal(4000, await db.CountAsync("SELECT debet FROM detailjurnal WHERE kd_rek='PIO' AND no_jurnal=(SELECT no_jurnal FROM jurnal WHERE no_bukti='PD01' AND keterangan LIKE 'PEMBATALAN BAYAR PIUTANG%')"));
        Assert.Equal(500, await db.CountAsync("SELECT kredit FROM detailjurnal WHERE kd_rek='DSK' AND no_jurnal=(SELECT no_jurnal FROM jurnal WHERE no_bukti='PD01' AND keterangan LIKE 'PEMBATALAN BAYAR PIUTANG%')"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => bayar.BatalkanAsync("PD01", tercatat));
        Assert.Equal(8, await db.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng='OB01'"));
        Assert.Equal(8900, await db.CountAsync("SELECT sisapiutang FROM piutang WHERE nota_piutang='PD01'"));
        Assert.Equal(8900, await db.CountAsync("SELECT debet FROM detailjurnal WHERE kd_rek='PIO' AND no_jurnal=(SELECT no_jurnal FROM jurnal WHERE no_bukti='PD01' AND keterangan LIKE 'PIUTANG DI %')"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM riwayat_barang_medis WHERE kode_brng='OB01' AND posisi='Piutang'"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(header with { Nota = "PD02" }, [Line("OB01", 1), Line("OB02", 2)], "PT01"));
        Assert.Equal(8, await db.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng='OB01'"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM piutang WHERE nota_piutang='PD02'"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM detailpiutang WHERE nota_piutang='PD02'"));
        var pembatal = new AuthenticatedUser { UserId = "uji", Permissions = new HashSet<string> { "piutang_obat" } };
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BatalkanNotaAsync("PD01", new AuthenticatedUser()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BatalkanNotaAsync("PD01", pembatal));
        Assert.Equal(8, await db.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng='OB01'"));
        await db.ExecAsync("DELETE FROM bayar_piutang WHERE no_rawat='PD01'");
        await repo.BatalkanNotaAsync("PD01", pembatal);
        Assert.Equal(10, await db.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng='OB01'"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM piutang WHERE nota_piutang='PD01'"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM detailpiutang WHERE nota_piutang='PD01'"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM riwayat_barang_medis WHERE kode_brng='OB01' AND posisi='Piutang' AND status='Hapus'"));
        Assert.Equal(8900, await db.CountAsync("SELECT kredit FROM detailjurnal WHERE kd_rek='PIO' AND no_jurnal=(SELECT no_jurnal FROM jurnal WHERE no_bukti='PD01' AND keterangan LIKE 'BATAL PIUTANG OBAT%')"));
    }
}
