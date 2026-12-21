using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class ReturPiutangObatTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_RETUR_PIUTANG_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_retur_piutang_fixture.";
        }
    }

    [FixtureFact]
    public async Task ReturPiutangObatMenambahStokMenjurnalDanBatalDitolakBilaTerpakai()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_retur_piutang_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_RETUR_PIUTANG_FIXTURE_PORT")!),
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var s = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var barang = "RP" + s; var bangsal = "RB" + s[..3]; var rm = "RR" + s[..4]; var nip = "P" + s[..5]; var nota = "NP" + s;
        var sat = "S" + s[..3];
        var rekRetur = "R1" + s[..4]; var rekKas = "R2" + s[..4];
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES(@p0,'Tablet')", sat);
        await db.ExecAsync("INSERT INTO bangsal(kd_bangsal,nm_bangsal,status) VALUES(@p0,'Depo Retur','1')", bangsal);
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES(@p0,'Pasien Retur')", rm);
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES(@p0,'Petugas Retur','1')", nip);
        await db.ExecAsync("INSERT INTO databarang(kode_brng,nama_brng,status) VALUES(@p0,'Obat Retur','1')", barang);
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES(@p0,'Retur Piutang'),(@p1,'Kas')", rekRetur, rekKas);
        await db.ExecAsync("DELETE FROM set_akun");
        await db.ExecAsync("INSERT INTO set_akun(Retur_Piutang_Obat,Kontra_Retur_Piutang_Obat) VALUES(@p0,@p1)", rekRetur, rekKas);
        await db.ExecAsync("INSERT INTO piutang(nota_piutang,tgl_piutang,nip,no_rkm_medis,nm_pasien,catatan,jns_jual,ppn,ongkir,uangmuka,sisapiutang,status,tgltempo,kd_bangsal) VALUES(@p0,CURRENT_DATE(),@p1,@p2,'Pasien Retur','',  'Jual Bebas',0,0,0,10000,'UMUM',CURRENT_DATE(),@p3)", nota, nip, rm, bangsal);
        await db.ExecAsync("INSERT INTO detailpiutang(nota_piutang,kode_brng,kode_sat,h_jual,h_beli,jumlah,subtotal,dis,bsr_dis,total,no_batch,no_faktur,aturan_pakai) VALUES(@p0,@p1,@p2,1000,500,10,10000,0,0,10000,'','','')", nota, barang, sat);

        var user = new AuthenticatedUser { UserId = nip, Permissions = new HashSet<string> { ReturPiutangObatService.Izin } };
        var svc = new ReturPiutangObatService(settings, user);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ReturPiutangObatService(settings, new AuthenticatedUser()).RincianAsync(nota));

        var rincian = Assert.Single(await svc.RincianAsync(nota));
        Assert.Equal((10d, 1000d, 0d, 10d), (rincian.JumlahPiutang, rincian.HargaPiutang, rincian.SudahRetur, rincian.Sisa));

        var header = new ReturPiutangHeader(DateTime.Today, nip, rm, bangsal);
        // Melebihi sisa, pasien lain, dan baris kosong ditolak.
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(header, [new(nota, barang, "", "", 11, 1000)]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(header with { NoRm = "TIDAKADA" }, [new(nota, barang, "", "", 1, 1000)]));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.SimpanAsync(header, [new(nota, barang, "", "", 0, 1000)]));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM returpiutang WHERE no_rkm_medis=@p0", rm));

        // Retur 4 @900 = 3600: stok depo +4, riwayat, jurnal.
        var no = await svc.SimpanAsync(header, [new(nota, barang, "", "", 4, 900)]);
        Assert.StartsWith("RP" + DateTime.Today.ToString("yyMMdd"), no);
        Assert.Equal((4d, 3600d), (
            Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch='' AND no_faktur=''", barang, bangsal)),
            Convert.ToDouble(await db.ScalarAsync("SELECT subtotal FROM detreturpiutang WHERE no_retur_piutang=@p0", no))));
        Assert.Equal(("Retur Piutang", "Simpan"), (
            await db.StrAsync("SELECT posisi FROM riwayat_barang_medis WHERE kode_brng=@p0", barang),
            await db.StrAsync("SELECT status FROM riwayat_barang_medis WHERE kode_brng=@p0", barang)));
        Assert.Equal((3600d, 3600d), (
            Convert.ToDouble(await db.ScalarAsync("SELECT debet FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal=(SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", rekRetur, no)),
            Convert.ToDouble(await db.ScalarAsync("SELECT kredit FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal=(SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", rekKas, no))));

        // Sisa nota kini 6; retur 7 ditolak, retur 6 diterima.
        Assert.Equal(6d, Assert.Single(await svc.RincianAsync(nota)).Sisa);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanAsync(header, [new(nota, barang, "", "", 7, 900)]));
        var no2 = await svc.SimpanAsync(header, [new(nota, barang, "", "", 6, 900)]);
        Assert.NotEqual(no, no2);
        Assert.Equal(10d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1", barang, bangsal)));
        Assert.Equal(2, (await svc.DaftarAsync(DateTime.Today, DateTime.Today, barang)).Count);

        // Batal retur kedua ditolak bila stok sudah terpakai; berhasil bila utuh.
        await db.ExecAsync("UPDATE gudangbarang SET stok=2 WHERE kode_brng=@p0 AND kd_bangsal=@p1", barang, bangsal);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.HapusAsync(no2));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM returpiutang WHERE no_retur_piutang=@p0", no2));
        await db.ExecAsync("UPDATE gudangbarang SET stok=10 WHERE kode_brng=@p0 AND kd_bangsal=@p1", barang, bangsal);
        await svc.HapusAsync(no2);
        Assert.Equal((0, 0, 4d), (
            await db.CountAsync("SELECT COUNT(*) FROM returpiutang WHERE no_retur_piutang=@p0", no2),
            await db.CountAsync("SELECT COUNT(*) FROM detreturpiutang WHERE no_retur_piutang=@p0", no2),
            Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1", barang, bangsal))));
        Assert.Equal(0d, Convert.ToDouble(await db.ScalarAsync(
            "SELECT SUM(debet-kredit) FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal IN (SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", rekRetur, no2)));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM riwayat_barang_medis WHERE kode_brng=@p0 AND status='Hapus'", barang));
    }
}
