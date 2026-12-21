using SimrsGramedika.Config;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class HibahObatTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_HIBAH_OBAT_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_hibah_obat_fixture.";
        }
    }

    [FixtureFact]
    public async Task HibahMenambahStokJurnalBatchLaluDibatalkanDanDitolakBilaStokTerpakai()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_hibah_obat_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_HIBAH_OBAT_FIXTURE_PORT")!),
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var bangsal = "BG" + suffix[..3];
        var barang = "OB" + suffix;
        var pemberi = suffix[..5];
        var nip = "PT" + suffix;
        var persediaan = "HI" + suffix;
        var pendapatan = "KH" + suffix;
        var kecil = "S" + suffix[..3];
        var besar = "B" + suffix[..3];
        var jenis = "J" + suffix[..3];
        await db.ExecAsync("INSERT INTO bangsal(kd_bangsal,nm_bangsal,status) VALUES(@p0,'Gudang Hibah','1')", bangsal);
        await db.ExecAsync("INSERT INTO pemberihibah(kode_pemberi,nama_pemberi,alamat,no_telp) VALUES(@p0,'Pemberi Uji','Alamat','0')", pemberi);
        await db.ExecAsync("INSERT INTO petugas(nip,nama,email,status) VALUES(@p0,'Petugas Uji','uji@example.invalid','1')", nip);
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES(@p0,'Tablet'),(@p1,'Box')", kecil, besar);
        await db.ExecAsync("INSERT INTO jenis(kdjns,nama,keterangan) VALUES(@p0,'Obat Uji','Fixture')", jenis);
        await db.ExecAsync("""
            INSERT INTO databarang(kode_brng,nama_brng,kode_satbesar,kode_sat,dasar,h_beli,ralan,kelas1,kelas2,kelas3,utama,vip,vvip,beliluar,jualbebas,karyawan,kdjns,isi,kapasitas,status)
            VALUES(@p0,'Obat Hibah Uji',@p1,@p2,100,100,0,0,0,0,0,0,0,0,0,0,@p3,10,0,'1')
            """, barang, besar, kecil, jenis);
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES(@p0,'Persediaan Hibah'),(@p1,'Pendapatan Hibah')", persediaan, pendapatan);
        await db.ExecAsync("INSERT INTO set_akun(Hibah_Obat,Kontra_Hibah_Obat) VALUES(@p0,@p1)", persediaan, pendapatan);
        await db.ExecAsync("INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur) VALUES(@p0,@p1,5,'','')", barang, bangsal);
        await db.ExecAsync("INSERT INTO set_harga_obat(setharga,hargadasar,ppn) VALUES('Umum','Harga Beli','No')");
        await db.ExecAsync("INSERT INTO setpenjualanumum VALUES(20,25,25,25,20,30,35,20,30,10)");

        var repo = new HibahObatRepository(settings);
        var no = await repo.NomorBerikutnyaAsync(DateTime.Today);
        Assert.StartsWith($"HO{DateTime.Today:yyyyMMdd}", no);
        var header = new HibahObatHeader(no, pemberi, nip, DateTime.Today, bangsal);
        var baris = Assert.Single(await repo.CariBarangAsync(barang));
        Assert.True(baris.PakaiSatuanBesar);
        baris.Jumlah = 2;          // 2 box x isi 10 = 20 tablet
        baris.NilaiHibah = 5000;
        baris.NilaiDiakui = 4000;

        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(header with { KodePemberi = "" }, [baris], nip));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(header, [], nip));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM hibah_obat_bhp WHERE no_hibah=@p0", no));

        await repo.SimpanAsync(header, [baris], nip);
        Assert.Equal((10000d, 8000d), (
            Convert.ToDouble(await db.ScalarAsync("SELECT totalhibah FROM hibah_obat_bhp WHERE no_hibah=@p0", no)),
            Convert.ToDouble(await db.ScalarAsync("SELECT totalnilai FROM hibah_obat_bhp WHERE no_hibah=@p0", no))));
        Assert.Equal((20d, 8000d), (
            Convert.ToDouble(await db.ScalarAsync("SELECT jumlah2 FROM detailhibah_obat_bhp WHERE no_hibah=@p0", no)),
            Convert.ToDouble(await db.ScalarAsync("SELECT subtotaldiakui FROM detailhibah_obat_bhp WHERE no_hibah=@p0", no))));
        Assert.Equal(25d, Convert.ToDouble(await db.ScalarAsync(
            "SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch='' AND no_faktur=''", barang, bangsal)));
        Assert.Equal(("Hibah", "Simpan", 5d, 25d), (
            await db.StrAsync("SELECT posisi FROM riwayat_barang_medis WHERE kode_brng=@p0 AND keterangan LIKE @p1", barang, no + "%"),
            await db.StrAsync("SELECT status FROM riwayat_barang_medis WHERE kode_brng=@p0 AND keterangan LIKE @p1", barang, no + "%"),
            Convert.ToDouble(await db.ScalarAsync("SELECT stok_awal FROM riwayat_barang_medis WHERE kode_brng=@p0 AND keterangan LIKE @p1", barang, no + "%")),
            Convert.ToDouble(await db.ScalarAsync("SELECT stok_akhir FROM riwayat_barang_medis WHERE kode_brng=@p0 AND keterangan LIKE @p1", barang, no + "%"))));
        Assert.Equal((8000d, 8000d), (
            Convert.ToDouble(await db.ScalarAsync("SELECT debet FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal=(SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", persediaan, no)),
            Convert.ToDouble(await db.ScalarAsync("SELECT kredit FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal=(SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", pendapatan, no))));

        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(header, [baris], nip)); // nomor sama

        // Batal: stok kembali, jurnal dibalik, header hilang.
        await repo.HapusAsync(no, nip);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM hibah_obat_bhp WHERE no_hibah=@p0", no));
        Assert.Equal(5d, Convert.ToDouble(await db.ScalarAsync(
            "SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch='' AND no_faktur=''", barang, bangsal)));
        Assert.Equal(("Hapus", 20d), (
            await db.StrAsync("SELECT status FROM riwayat_barang_medis WHERE kode_brng=@p0 AND status='Hapus'", barang),
            Convert.ToDouble(await db.ScalarAsync("SELECT keluar FROM riwayat_barang_medis WHERE kode_brng=@p0 AND status='Hapus'", barang))));
        Assert.Equal((16000d, 16000d), (
            Convert.ToDouble(await db.ScalarAsync("SELECT SUM(debet) FROM detailjurnal WHERE no_jurnal IN (SELECT no_jurnal FROM jurnal WHERE no_bukti=@p0)", no)),
            Convert.ToDouble(await db.ScalarAsync("SELECT SUM(kredit) FROM detailjurnal WHERE no_jurnal IN (SELECT no_jurnal FROM jurnal WHERE no_bukti=@p0)", no))));
        Assert.Equal(0d, Convert.ToDouble(await db.ScalarAsync(
            "SELECT SUM(debet-kredit) FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal IN (SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", persediaan, no)));

        // Batch aktif: data_batch menyimpan harga dari nilai diakui per satuan kecil (8000/20 = 400, ralan +20% = 480 -> 500).
        var batchSettings = settings.With(batch: true);
        var batchRepo = new HibahObatRepository(batchSettings);
        var noBatch = no + "9";
        var batchBaris = Assert.Single(await batchRepo.CariBarangAsync(barang));
        batchBaris.Jumlah = 2;
        batchBaris.NilaiHibah = 5000;
        batchBaris.NilaiDiakui = 4000;
        await Assert.ThrowsAsync<ArgumentException>(() => batchRepo.SimpanAsync(header with { NoHibah = noBatch }, [batchBaris], nip)); // batch wajib
        batchBaris.NoBatch = "BT" + suffix;
        batchBaris.Kadaluarsa = "31/12/2028";
        await batchRepo.SimpanAsync(header with { NoHibah = noBatch }, [batchBaris], nip);
        Assert.Equal((20d, 20d, 400d, 500d), (
            Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3", barang, bangsal, batchBaris.NoBatch, noBatch)),
            Convert.ToDouble(await db.ScalarAsync("SELECT sisa FROM data_batch WHERE kode_brng=@p0 AND no_batch=@p1 AND no_faktur=@p2", barang, batchBaris.NoBatch, noBatch)),
            Convert.ToDouble(await db.ScalarAsync("SELECT dasar FROM data_batch WHERE kode_brng=@p0 AND no_batch=@p1 AND no_faktur=@p2", barang, batchBaris.NoBatch, noBatch)),
            Convert.ToDouble(await db.ScalarAsync("SELECT ralan FROM data_batch WHERE kode_brng=@p0 AND no_batch=@p1 AND no_faktur=@p2", barang, batchBaris.NoBatch, noBatch))));

        // Sebagian stok sudah terpakai: batal ditolak dan tidak ada yang berubah.
        await db.ExecAsync("UPDATE gudangbarang SET stok=3 WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3", barang, bangsal, batchBaris.NoBatch, noBatch);
        await Assert.ThrowsAsync<InvalidOperationException>(() => batchRepo.HapusAsync(noBatch, nip));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM hibah_obat_bhp WHERE no_hibah=@p0", noBatch));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM data_batch WHERE kode_brng=@p0 AND no_faktur=@p1", barang, noBatch));
        await db.ExecAsync("UPDATE gudangbarang SET stok=20 WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3", barang, bangsal, batchBaris.NoBatch, noBatch);
        await batchRepo.HapusAsync(noBatch, nip);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM data_batch WHERE kode_brng=@p0 AND no_faktur=@p1", barang, noBatch));
    }

    [FixtureFact]
    public async Task HapusReturPasienMengurangiStokDepoDanDitolakBilaTerpakaiAtauSudahBayar()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_hibah_obat_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_HIBAH_OBAT_FIXTURE_PORT")!),
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var barang = "RP" + suffix;
        var bangsal = "RB" + suffix[..3];
        var noRawat = $"{DateTime.Today:yyyy/MM/dd}/9{suffix[..5]}";
        var rm = "RM" + suffix[..4];
        var tanggal = DateTime.Today;
        await db.ExecAsync("INSERT INTO bangsal(kd_bangsal,nm_bangsal,status) VALUES(@p0,'Depo Retur','1')", bangsal);
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES(@p0,'Pasien Uji')", rm);
        await db.ExecAsync("INSERT INTO reg_periksa(no_rawat,no_rkm_medis,status_bayar) VALUES(@p0,@p1,'Belum Bayar')", noRawat, rm);
        await db.ExecAsync("INSERT INTO databarang(kode_brng,nama_brng,status) VALUES(@p0,'Obat Retur Uji','1')", barang);
        await db.ExecAsync("INSERT INTO stok_obat_pasien(tanggal,jam,no_rawat,kode_brng,jumlah,kd_bangsal,no_batch,no_faktur) VALUES(@p0,'08:00:00',@p1,@p2,5,@p3,'','')", tanggal, noRawat, barang, bangsal);
        await db.ExecAsync("INSERT INTO returpasien(tanggal,no_rawat,kode_brng,jml,no_batch,no_faktur) VALUES(@p0,@p1,@p2,4,'','')", tanggal, noRawat, barang);
        await db.ExecAsync("INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur) VALUES(@p0,@p1,3,'','')", barang, bangsal);
        var keys = new Dictionary<string, object?> { ["tanggal"] = tanggal, ["no_rawat"] = noRawat, ["kode_brng"] = barang, ["no_batch"] = "", ["no_faktur"] = "" };

        // Stok depo 3 < retur 4: ditolak dan tidak ada yang berubah.
        await Assert.ThrowsAsync<InvalidOperationException>(() => SimrsGramedika.Data.Farmasi.ReturPasienRepository.HapusAsync(settings, keys, "PT1"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM returpasien WHERE no_rawat=@p0", noRawat));

        // Billing sudah dibayar: ditolak.
        await db.ExecAsync("UPDATE gudangbarang SET stok=10 WHERE kode_brng=@p0 AND kd_bangsal=@p1", barang, bangsal);
        await db.ExecAsync("UPDATE reg_periksa SET status_bayar='Sudah Bayar' WHERE no_rawat=@p0", noRawat);
        await Assert.ThrowsAsync<InvalidOperationException>(() => SimrsGramedika.Data.Farmasi.ReturPasienRepository.HapusAsync(settings, keys, "PT1"));
        await db.ExecAsync("UPDATE reg_periksa SET status_bayar='Belum Bayar' WHERE no_rawat=@p0", noRawat);

        await SimrsGramedika.Data.Farmasi.ReturPasienRepository.HapusAsync(settings, keys, "PT1");
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM returpasien WHERE no_rawat=@p0", noRawat));
        Assert.Equal(6d, Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1", barang, bangsal)));
        Assert.Equal(("Retur Pasien", "Hapus", 4d, 10d, 6d), (
            await db.StrAsync("SELECT posisi FROM riwayat_barang_medis WHERE kode_brng=@p0", barang),
            await db.StrAsync("SELECT status FROM riwayat_barang_medis WHERE kode_brng=@p0", barang),
            Convert.ToDouble(await db.ScalarAsync("SELECT keluar FROM riwayat_barang_medis WHERE kode_brng=@p0", barang)),
            Convert.ToDouble(await db.ScalarAsync("SELECT stok_awal FROM riwayat_barang_medis WHERE kode_brng=@p0", barang)),
            Convert.ToDouble(await db.ScalarAsync("SELECT stok_akhir FROM riwayat_barang_medis WHERE kode_brng=@p0", barang))));
    }
}
