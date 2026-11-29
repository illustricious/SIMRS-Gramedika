using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class KasirObatLangsungReturTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_OBAT_KASIR_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_obat_kasir_fixture.";
        }
    }

    [FixtureFact]
    public async Task ObatLangsungDanReturRanapTersimpanAman()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_obat_kasir_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_OBAT_KASIR_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var id = Guid.NewGuid().ToString("N")[..7].ToUpperInvariant();
        var noRawat = "RI/" + Guid.NewGuid().ToString("N")[..14].ToUpperInvariant();
        var noRm = "RM" + id; var nip = "PT" + id; var barang = "OB" + id; var satuan = "S" + id[..3];
        const string lokasi = "B.U";
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien,tgl_lahir) VALUES(@p0,'Pasien Uji Retur', '1990-01-01')", noRm);
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES(@p0,'Petugas Uji Retur','1')", nip);
        await db.ExecAsync("INSERT INTO bangsal(kd_bangsal,nm_bangsal,status) VALUES(@p0,'Bangsal Uji Retur','1')", lokasi);
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES(@p0,'Tablet')", satuan);
        await db.ExecAsync("INSERT INTO databarang(kode_brng,nama_brng,kode_sat,status,h_beli) VALUES(@p0,'Obat Uji Retur',@p1,'1',3000)", barang, satuan);
        await db.ExecAsync("""
            INSERT INTO reg_periksa(no_reg,no_rawat,tgl_registrasi,jam_reg,kd_dokter,no_rkm_medis,biaya_reg,stts,status_lanjut,kd_pj,status_bayar)
            VALUES('001',@p0,CURRENT_DATE,'07:00:00','DR',@p1,0,'Sudah','Ranap','BPJ','Belum Bayar')
            """, noRawat, noRm);
        await db.ExecAsync("INSERT INTO detail_pemberian_obat(tgl_perawatan,jam,no_rawat,kode_brng,h_beli,jml,total,status,kd_bangsal,no_batch,no_faktur) VALUES(CURRENT_DATE,'08:00:00',@p0,@p1,3000,3,9000,'Ranap',@p2,'','')", noRawat, barang, lokasi);
        await db.ExecAsync("INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur) VALUES(@p0,@p1,2,'','')", barang, lokasi);

        var user = new AuthenticatedUser { UserId = nip,
            Permissions = new HashSet<string> { "billing_ranap", "retur_dari_pembeli" } };
        await using var ctx = SimrsGramedikaDbContextFactory.Create(settings);
        var kasir = new KasirRepository(ctx);
        await db.ExecAsync("INSERT INTO tagihan_obat_langsung(no_rawat,besar_tagihan) VALUES(@p0,1000),(@p0,2000)", noRawat);
        await kasir.SimpanTagihanObatLangsungAsync(noRawat, 25_000, user);
        Assert.Equal(25_000m, await kasir.MuatTagihanObatLangsungAsync(noRawat));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM tagihan_obat_langsung WHERE no_rawat=@p0", noRawat));

        var item = Assert.Single(await kasir.DaftarObatBisaDireturAsync(noRawat));
        Assert.Equal(3m, item.Sisa);
        Assert.Equal(3000m, item.HargaBeli);
        var nomor = await kasir.NomorReturObatBerikutnyaAsync(noRawat);
        await kasir.SimpanReturObatAsync(noRawat, noRm, nomor, DateTime.Today, [new(item, 2)], true, user);
        Assert.Equal(nomor, Assert.Single(await kasir.DaftarReturObatKunjunganAsync(noRawat)).Nomor);
        Assert.Equal(4, await db.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch='' AND no_faktur=''", barang, lokasi));
        Assert.Equal(6000, await db.CountAsync("SELECT subtotal FROM detreturjual WHERE no_retur_jual=@p0", nomor));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM riwayat_barang_medis WHERE kode_brng=@p0 AND posisi='Retur Jual' AND status='Simpan'", barang));
        Assert.Equal(1m, Assert.Single(await kasir.DaftarObatBisaDireturAsync(noRawat)).Sisa);
        await kasir.BatalkanReturObatAsync(noRawat, nomor, true, user);
        Assert.Equal(2, await db.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch='' AND no_faktur=''", barang, lokasi));
        Assert.Equal(3m, Assert.Single(await kasir.DaftarObatBisaDireturAsync(noRawat)).Sisa);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM returjual WHERE no_retur_jual=@p0", nomor));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM riwayat_barang_medis WHERE kode_brng=@p0 AND posisi='Retur Jual' AND status='Hapus'", barang));
        nomor = await kasir.NomorReturObatBerikutnyaAsync(noRawat);
        await kasir.SimpanReturObatAsync(noRawat, noRm, nomor, DateTime.Today, [new(item, 2)], true, user);
        var nomorGagal = await kasir.NomorReturObatBerikutnyaAsync(noRawat);
        await Assert.ThrowsAsync<InvalidOperationException>(() => kasir.SimpanReturObatAsync(
            noRawat, noRm, nomorGagal, DateTime.Today, [new(item, 2)], true, user));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM returjual WHERE LEFT(no_retur_jual,17)=@p0", noRawat));

        var noRawatRalan = "RJ/" + Guid.NewGuid().ToString("N")[..14].ToUpperInvariant();
        await db.ExecAsync("""
            INSERT INTO reg_periksa(no_reg,no_rawat,tgl_registrasi,jam_reg,kd_dokter,no_rkm_medis,biaya_reg,stts,status_lanjut,kd_pj,status_bayar)
            VALUES('002',@p0,CURRENT_DATE,'09:00:00','DR',@p1,0,'Sudah','Ralan','BPJ','Belum Bayar')
            """, noRawatRalan, noRm);
        await db.ExecAsync("INSERT INTO detail_pemberian_obat(tgl_perawatan,jam,no_rawat,kode_brng,h_beli,jml,total,status,kd_bangsal,no_batch,no_faktur) VALUES(CURRENT_DATE,'10:00:00',@p0,@p1,3000,2,6000,'Ralan',@p2,'','')", noRawatRalan, barang, lokasi);
        var barangRalan = Assert.Single(await kasir.DaftarObatBisaDireturAsync(noRawatRalan, ranap: false));
        var nomorRalan = await kasir.NomorReturObatBerikutnyaAsync(noRawatRalan);
        await kasir.SimpanReturObatAsync(noRawatRalan, noRm, nomorRalan, DateTime.Today, [new(barangRalan, 1)], false, user);
        Assert.Equal(1m, Assert.Single(await kasir.DaftarObatBisaDireturAsync(noRawatRalan, ranap: false)).Sisa);
        await kasir.BatalkanReturObatAsync(noRawatRalan, nomorRalan, false, user);
        Assert.Equal(2m, Assert.Single(await kasir.DaftarObatBisaDireturAsync(noRawatRalan, ranap: false)).Sisa);

        await kasir.SimpanTagihanObatLangsungAsync(noRawat, 0, user);
        Assert.Equal(0m, await kasir.MuatTagihanObatLangsungAsync(noRawat));
        await db.ExecAsync("UPDATE reg_periksa SET status_bayar='Sudah Bayar' WHERE no_rawat=@p0", noRawat);
        ctx.ChangeTracker.Clear();
        await Assert.ThrowsAsync<InvalidOperationException>(() => kasir.SimpanTagihanObatLangsungAsync(noRawat, 100, user));
        await Assert.ThrowsAsync<InvalidOperationException>(() => kasir.BatalkanReturObatAsync(noRawat, nomor, true, user));
    }
}
