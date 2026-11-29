using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class ReturJualTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_RETUR_JUAL_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_retur_jual_fixture.";
        }
    }

    [FixtureFact]
    public async Task ReturMembatasiQtyMengembalikanStokDanMembuatJurnalAtomik()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_retur_jual_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_RETUR_JUAL_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var suffix = Guid.NewGuid().ToString("N")[..7].ToUpperInvariant();
        var rm = "RM" + suffix; var nip = "PT" + suffix; var barang = "OB" + suffix;
        var nota = "PJ" + suffix; var retur = "RJ" + suffix; var satuan = "S" + suffix;
        var user = new AuthenticatedUser { UserId = nip, Permissions = new HashSet<string> { ReturJualRepository.Permission } };
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES(@p0,'Pasien Fixture Retur')", rm);
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES(@p0,'Petugas Fixture Retur','1')", nip);
        await db.ExecAsync("INSERT INTO bangsal(kd_bangsal,nm_bangsal,status) VALUES('F.A','Farmasi Fixture','1')");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES(@p0,'Tablet')", satuan);
        await db.ExecAsync("INSERT INTO databarang(kode_brng,nama_brng,kode_sat,status) VALUES(@p0,'Obat Fixture Retur',@p1,'1')", barang, satuan);
        await db.ExecAsync("INSERT INTO penjualan(nota_jual,tgl_jual,nip,no_rkm_medis,nm_pasien,keterangan,jns_jual,ongkir,ppn,status,kd_bangsal) VALUES(@p0,CURRENT_DATE,@p1,@p2,'Pasien Fixture Retur','fixture','Jual Bebas',0,0,'Sudah Dibayar','F.A')", nota, nip, rm);
        await db.ExecAsync("INSERT INTO detailjual(nota_jual,kode_brng,kode_sat,h_jual,h_beli,jumlah,subtotal,dis,bsr_dis,tambahan,embalase,tuslah,aturan_pakai,total,no_batch,no_faktur) VALUES(@p0,@p1,@p2,5000,3000,3,15000,0,0,0,0,0,'',15000,'','')", nota, barang, satuan);
        await db.ExecAsync("INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur) VALUES(@p0,'F.A',2,'','')", barang);
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('RTJ','Retur Pembeli Fixture'),('KASJ','Kas Fixture')");
        await db.ExecAsync("INSERT INTO set_akun(Retur_Dari_pembeli,Kontra_Retur_Dari_Pembeli) VALUES('RTJ','KASJ')");

        var repo = new ReturJualRepository(settings, user);
        Assert.Single(await repo.BarangNotaAsync(nota));
        await repo.SimpanAsync(retur, DateTime.Today, nip, nota, [new(nota, barang, satuan, 5000, 2)]);
        Assert.Equal(4, await db.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal='F.A'", barang));
        Assert.Equal(10000, await db.CountAsync("SELECT subtotal FROM detreturjual WHERE no_retur_jual=@p0", retur));
        Assert.Equal(10000, await db.CountAsync("SELECT debet FROM detailjurnal WHERE kd_rek='KASJ' AND no_jurnal=(SELECT no_jurnal FROM jurnal WHERE no_bukti=@p0)", retur));
        Assert.Single(await repo.BarangNotaAsync(nota));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(retur + "X", DateTime.Today, nip, nota,
            [new(nota, barang, satuan, 5000, 2)]));
        Assert.Equal(4, await db.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal='F.A'", barang));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM returjual WHERE no_retur_jual=@p0", retur + "X"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.HapusAsync(retur, nip));
        var admin = new ReturJualRepository(settings, new AuthenticatedUser { UserId = nip, IsAdminUtama = true });
        await admin.HapusAsync(retur, "Admin Utama");
        Assert.Equal(2, await db.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal='F.A'", barang));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM returjual WHERE no_retur_jual=@p0", retur));
        Assert.Equal(0, await db.CountAsync("SELECT SUM(debet)-SUM(kredit) FROM detailjurnal WHERE kd_rek='KASJ' AND no_jurnal IN (SELECT no_jurnal FROM jurnal WHERE no_bukti=@p0)", retur));
    }
}
