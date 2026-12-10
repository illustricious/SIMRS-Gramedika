using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Farmasi;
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
    public async Task ResepBatchReturSebagianPelunasanDanBatalNotaTerekonsiliasi()
    {
        const string rawat = "2026/11/27/000001", resep = "202611270001";
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_obat_kasir_fixture", User = "root", AktifkanBatchObat = true,
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_OBAT_KASIR_FIXTURE_PORT")!)
        };
        await using var db = await Db.OpenAsync(settings);
        await ValidasiResepTests.SiapkanAsync(db);
        await db.ExecAsync("DELETE FROM resep_dokter WHERE kode_brng='OB2'");
        await db.ExecAsync("DELETE FROM gudangbarang WHERE kode_brng='OB1'");
        await db.ExecAsync("""
            INSERT INTO data_batch(no_batch,kode_brng,tgl_beli,tgl_kadaluarsa,asal,no_faktur,dasar,h_beli,ralan,jumlahbeli,sisa)
            VALUES('B1','OB1',CURRENT_DATE,DATE_ADD(CURRENT_DATE, INTERVAL 1 YEAR),'Penerimaan','F1',850,850,1400,20,20)
            """);
        await db.ExecAsync("INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur) VALUES('OB1','DPJ',10,'B1','F1')");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('KAS','Kas'),('RTR','Retur')");
        await db.ExecAsync("INSERT INTO akun_bayar VALUES('Tunai Uji','KAS',0)");
        await db.ExecAsync("INSERT INTO set_akun(Retur_Dari_pembeli) VALUES('RTR')");
        await db.ExecAsync("INSERT INTO set_nota(tampilkan_ppnobat_ralan) VALUES('No')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES('AP1','Petugas Uji','1')");

        var apoteker = new AuthenticatedUser { UserId = "AP1", Permissions = new HashSet<string> { "beri_obat" } };
        var petugas = new AuthenticatedUser { UserId = "AP1",
            Permissions = new HashSet<string> { "billing_ralan", "retur_dari_pembeli", "hapus_nota_salah" } };
        var farmasi = new ValidasiResepService(settings, apoteker);
        await using var ctx = SimrsGramedikaDbContextFactory.Create(settings);
        var kasir = new KasirRepository(ctx);
        async Task<(long Stok, long Sisa)> StokAsync() =>
            (await db.CountAsync("SELECT stok FROM gudangbarang WHERE kode_brng='OB1' AND no_batch='B1' AND no_faktur='F1'"),
             await db.CountAsync("SELECT sisa FROM data_batch WHERE kode_brng='OB1' AND no_batch='B1' AND no_faktur='F1'"));
        async Task<long[]> SaldoAsync()
        {
            var hasil = new List<long>();
            foreach (var akun in new[] { "KAS", "RTR", "SUS", "PDP", "HPP", "PSD" })
                hasil.Add(await db.CountAsync("""
                    SELECT COALESCE(SUM(d.debet-d.kredit),0) FROM detailjurnal d JOIN jurnal j USING(no_jurnal)
                    WHERE j.no_bukti=@p0 AND d.kd_rek=@p1
                    """, rawat, akun));
            return hasil.ToArray();
        }

        var baris = Assert.Single((await farmasi.RincianAsync(resep)).Baris);
        Assert.Equal(2800d, await farmasi.ValidasiAsync(resep,
            [new(baris.Kode, 2, 0, 0, baris.Harga, baris.NoBatch, baris.NoFaktur)]));
        Assert.Equal((8L, 18L), await StokAsync());
        var saldoPemberian = await SaldoAsync();
        Assert.Equal(new long[] { 0, 0, 2800, -2800, 1700, -1700 }, saldoPemberian);

        var obat = Assert.Single(await kasir.DaftarObatBisaDireturAsync(rawat, ranap: false));
        var nomorRetur = await kasir.NomorReturObatBerikutnyaAsync(rawat);
        await kasir.SimpanReturObatAsync(rawat, "000001", nomorRetur, DateTime.Today, [new(obat, 1)], false, petugas);
        Assert.Equal((9L, 19L), await StokAsync());
        var ditolak = await Assert.ThrowsAsync<InvalidOperationException>(() => farmasi.BatalAsync(resep));
        Assert.Contains("sudah diretur di Kasir", ditolak.Message);
        Assert.Equal((9L, 19L), await StokAsync());
        Assert.Equal(saldoPemberian, await SaldoAsync());
        await farmasi.SerahkanAsync(resep);

        var tagihan = Assert.IsType<KasirBillItem>(await kasir.GetBillAsync(rawat));
        Assert.Equal(1950m, tagihan.Total);
        ctx.ChangeTracker.Clear();
        var nota = await kasir.BayarRalanAsync(tagihan, "Tunai Uji", petugas);
        ctx.ChangeTracker.Clear();
        var kuitansi = Assert.IsType<KasirKuitansi>(await kasir.MuatKuitansiAsync(rawat));
        Assert.Equal(nota, kuitansi.Tagihan.NoNota);
        Assert.Equal(1950m, Assert.Single(kuitansi.Pembayaran).Jumlah);
        Assert.Equal(-850m, Assert.Single(kuitansi.Tagihan.Rincian, x => x.Jenis == "Retur Obat").Total);
        Assert.Equal(new long[] { 1950, 850, 0, -2800, 850, -850 }, await SaldoAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => kasir.BatalkanReturObatAsync(rawat, nomorRetur, false, petugas));

        var rencana = await kasir.RencanaBatalNotaAsync(rawat, petugas);
        await kasir.BatalkanNotaAsync(rencana, petugas);
        ctx.ChangeTracker.Clear();
        Assert.Null(await kasir.MuatKuitansiAsync(rawat));
        Assert.Equal(1950m, Assert.IsType<KasirBillItem>(await kasir.GetBillAsync(rawat)).Total);
        Assert.Equal(saldoPemberian, await SaldoAsync());
        Assert.Equal((9L, 19L), await StokAsync());
        Assert.Equal(nomorRetur, Assert.Single(await kasir.DaftarReturObatKunjunganAsync(rawat)).Nomor);

        await kasir.BatalkanReturObatAsync(rawat, nomorRetur, false, petugas);
        Assert.Equal((8L, 18L), await StokAsync());
        Assert.Equal(2800m, Assert.IsType<KasirBillItem>(await kasir.GetBillAsync(rawat)).Total);
        Assert.Equal(saldoPemberian, await SaldoAsync());

        var baru = Assert.IsType<KasirBillItem>(await kasir.GetBillAsync(rawat));
        var notaUntukRetur = await kasir.BayarRalanAsync(baru, "Tunai Uji", petugas);
        var rencanaRetur = await kasir.RencanaBatalNotaAsync(rawat, petugas);
        var nomorKoreksi = await kasir.NomorReturObatBerikutnyaAsync(rawat);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            kasir.KoreksiNotaDanReturObatAsync(rencanaRetur, nomorKoreksi, DateTime.Today, [new(obat, 3)], petugas));
        Assert.Equal(notaUntukRetur, (await kasir.MuatKuitansiAsync(rawat))!.Tagihan.NoNota);
        Assert.Equal((8L, 18L), await StokAsync());
        await kasir.KoreksiNotaDanReturObatAsync(rencanaRetur, nomorKoreksi, DateTime.Today, [new(obat, 1)], petugas);
        Assert.Null(await kasir.MuatKuitansiAsync(rawat));
        Assert.Equal((9L, 19L), await StokAsync());
        Assert.Equal(saldoPemberian, await SaldoAsync());
        Assert.Equal(1950m, Assert.IsType<KasirBillItem>(await kasir.GetBillAsync(rawat)).Total);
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

        // Bayi rawat gabung: retur dicatat pada kunjungan bayi dan ikut tagihan ibu; ditolak bila tagihan ibu sudah diverifikasi.
        var noRawatBayi = "RI/" + Guid.NewGuid().ToString("N")[..14].ToUpperInvariant();
        await db.ExecAsync("""
            INSERT INTO reg_periksa(no_reg,no_rawat,tgl_registrasi,jam_reg,kd_dokter,no_rkm_medis,biaya_reg,stts,status_lanjut,kd_pj,status_bayar)
            VALUES('003',@p0,CURRENT_DATE,'11:00:00','DR',@p1,0,'Sudah','Ranap','BPJ','Belum Bayar')
            """, noRawatBayi, noRm);
        await db.ExecAsync("INSERT INTO ranap_gabung(no_rawat,no_rawat2) VALUES(@p0,@p1)", noRawat, noRawatBayi);
        await db.ExecAsync("INSERT INTO detail_pemberian_obat(tgl_perawatan,jam,no_rawat,kode_brng,h_beli,jml,total,status,kd_bangsal,no_batch,no_faktur) VALUES(CURRENT_DATE,'11:30:00',@p0,@p1,3000,2,6000,'Ranap',@p2,'','')", noRawatBayi, barang, lokasi);
        var barangBayi = Assert.Single(await kasir.DaftarObatBisaDireturAsync(noRawatBayi));
        var nomorBayi = await kasir.NomorReturObatBerikutnyaAsync(noRawatBayi);
        await kasir.SimpanReturObatAsync(noRawatBayi, noRm, nomorBayi, DateTime.Today, [new(barangBayi, 1)], true, user);
        Assert.Equal(1m, Assert.Single(await kasir.DaftarObatBisaDireturAsync(noRawatBayi)).Sisa);
        Assert.Single(await kasir.DaftarReturObatKunjunganAsync(noRawatBayi));
        Assert.Equal(-3000m, Assert.Single((await kasir.GetBillAsync(noRawat))!.Rincian, x => x.Jenis == "Retur Obat" && x.Nama.StartsWith("Bayi")).Total);
        await kasir.BatalkanReturObatAsync(noRawatBayi, nomorBayi, true, user);
        Assert.Equal(2m, Assert.Single(await kasir.DaftarObatBisaDireturAsync(noRawatBayi)).Sisa);
        var nomorBayi2 = await kasir.NomorReturObatBerikutnyaAsync(noRawatBayi);
        await kasir.SimpanReturObatAsync(noRawatBayi, noRm, nomorBayi2, DateTime.Today, [new(barangBayi, 1)], true, user);
        await db.ExecAsync("UPDATE reg_periksa SET status_bayar='Sudah Bayar' WHERE no_rawat=@p0", noRawat);
        ctx.ChangeTracker.Clear();
        var nomorBayi3 = await kasir.NomorReturObatBerikutnyaAsync(noRawatBayi);
        await Assert.ThrowsAsync<InvalidOperationException>(() => kasir.SimpanReturObatAsync(noRawatBayi, noRm, nomorBayi3, DateTime.Today, [new(barangBayi, 1)], true, user));
        await Assert.ThrowsAsync<InvalidOperationException>(() => kasir.BatalkanReturObatAsync(noRawatBayi, nomorBayi2, true, user));
        await db.ExecAsync("UPDATE reg_periksa SET status_bayar='Belum Bayar' WHERE no_rawat=@p0", noRawat);
        ctx.ChangeTracker.Clear();

        await kasir.SimpanTagihanObatLangsungAsync(noRawat, 0, user);
        Assert.Equal(0m, await kasir.MuatTagihanObatLangsungAsync(noRawat));
        await db.ExecAsync("UPDATE reg_periksa SET status_bayar='Sudah Bayar' WHERE no_rawat=@p0", noRawat);
        ctx.ChangeTracker.Clear();
        await Assert.ThrowsAsync<InvalidOperationException>(() => kasir.SimpanTagihanObatLangsungAsync(noRawat, 100, user));
        await Assert.ThrowsAsync<InvalidOperationException>(() => kasir.BatalkanReturObatAsync(noRawat, nomor, true, user));
    }
}
