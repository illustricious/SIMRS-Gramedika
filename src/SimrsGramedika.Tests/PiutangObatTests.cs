using SimrsGramedika.Config;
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
        Assert.Equal(8, await db.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng='OB01'"));
        Assert.Equal(8900, await db.CountAsync("SELECT sisapiutang FROM piutang WHERE nota_piutang='PD01'"));
        Assert.Equal(8900, await db.CountAsync("SELECT debet FROM detailjurnal WHERE kd_rek='PIO' AND no_jurnal=(SELECT no_jurnal FROM jurnal WHERE no_bukti='PD01')"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM riwayat_barang_medis WHERE kode_brng='OB01' AND posisi='Piutang'"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(header with { Nota = "PD02" }, [Line("OB01", 1), Line("OB02", 2)], "PT01"));
        Assert.Equal(8, await db.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng='OB01'"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM piutang WHERE nota_piutang='PD02'"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM detailpiutang WHERE nota_piutang='PD02'"));
    }
}
