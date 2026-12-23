using SimrsGramedika.Config;
using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class LayananTerkaitTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_LAYANAN_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_layanan_fixture.";
        }
    }

    [FixtureFact]
    public async Task PerpustakaanDanBooking()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_layanan_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_LAYANAN_FIXTURE_PORT")!),
        };
        await using var db = await Db.OpenAsync(settings);
        var repo = new MasterRepository(settings);
        foreach (var spec in ReferensiTerkait.Tiles.Values.SelectMany(x => x).Distinct())
        {
            await repo.ListAsync(spec, "", DateTime.Today.AddDays(-1), DateTime.Today);
        }

        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES('P1','Petugas','1')");
        await db.ExecAsync("INSERT INTO perpustakaan_anggota(no_anggota,nama_anggota,masa_berlaku) VALUES('A1','Anggota','2099-01-01')");
        await db.ExecAsync("INSERT INTO perpustakaan_buku(kode_buku,judul_buku) VALUES('B1','Buku')");
        await db.ExecAsync("INSERT INTO perpustakaan_inventaris(no_inventaris,kode_buku,status_buku) VALUES('I1','B1','Ada'),('I2','B1','Ada')");
        await db.ExecAsync("INSERT INTO perpustakaan_set_peminjaman VALUES(1,7,500)");
        var pinjam = DateTime.Today.AddDays(-10);
        Dictionary<string, object?> Baris(string inv) => new() { ["no_anggota"] = "A1", ["no_inventaris"] = inv, ["tgl_pinjam"] = pinjam, ["nip"] = "P1" };
        await repo.SaveAsync(LayananTerkait.Sirkulasi, Baris("I1"), null);
        // Batas satu buku.
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SaveAsync(LayananTerkait.Sirkulasi, Baris("I2"), null));
        var kunci = new Dictionary<string, object?> { ["no_anggota"] = "A1", ["no_inventaris"] = "I1", ["tgl_pinjam"] = pinjam };
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(LayananTerkait.Sirkulasi, kunci));
        await repo.SaveAsync(LayananTerkait.DendaHarian, new() { ["tgl_denda"] = DateTime.Today, ["no_anggota"] = "A1", ["no_inventaris"] = "I1" }, null);
        Assert.Equal(1500, Convert.ToDouble(await db.ScalarAsync("SELECT besar_denda FROM perpustakaan_bayar_denda_harian WHERE no_inventaris='I1'")));
        await repo.RunActionAsync(LayananTerkait.Sirkulasi.Actions[0], kunci, "P1");
        Assert.Equal("Ada", await db.StrAsync("SELECT status_buku FROM perpustakaan_inventaris WHERE no_inventaris='I1'"));
        await repo.DeleteAsync(LayananTerkait.Sirkulasi, kunci);

        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES('000001','Pasien')");
        await db.ExecAsync("INSERT INTO booking_periksa(no_booking,tanggal,nama,kd_poli,status,tanggal_booking) VALUES('BK1','2026-12-30','Pemesan','U1','Belum Dibalas',NOW())");
        Dictionary<string, object?> Terima() => new() { ["no_booking"] = "BK1", ["no_rkm_medis"] = "000001", ["kd_dokter"] = "D1", ["kd_pj"] = "A01" };
        await db.ExecAsync("INSERT INTO poliklinik(kd_poli,nm_poli,status) VALUES('U1','Poli','1')");
        await db.ExecAsync("INSERT INTO dokter(kd_dokter,nm_dokter,status) VALUES('D1','Dokter','1')");
        await db.ExecAsync("INSERT INTO penjab(kd_pj,png_jawab,status) VALUES('A01','Umum','1')");
        await repo.SaveAsync(LayananTerkait.BookingTerima, Terima(), null);
        Assert.Equal("001", await db.StrAsync("SELECT no_reg FROM booking_registrasi WHERE no_rkm_medis='000001'"));
        Assert.Equal("Diterima", await db.StrAsync("SELECT status FROM booking_periksa WHERE no_booking='BK1'"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SaveAsync(LayananTerkait.BookingTerima, Terima(), null));

        // Permintaan stok obat pasien rawat inap: jam terpilih tersimpan sebagai 'true'.
        await db.ExecAsync("INSERT INTO reg_periksa(no_rawat,no_rkm_medis,kd_dokter,kd_poli,kd_pj,status_lanjut,stts,status_bayar) VALUES('RI-1','000001','D1','U1','A01','Ranap','Belum','Belum Bayar')");
        await db.ExecAsync("INSERT INTO databarang(kode_brng,nama_brng,status) VALUES('OB','Obat','1')");
        await db.ExecAsync("INSERT INTO pegawai(nik,nama) VALUES('P1','Petugas')");
        await db.ExecAsync("INSERT INTO kodesatuan(kode_sat,satuan) VALUES('TAB','Tablet'),('BOX','Box')");
        var user = new SimrsGramedika.Core.Auth.AuthenticatedUser { UserId = "D1", IsAdminUtama = true };
        var stok = new SimrsGramedika.Data.Farmasi.PermintaanStokInput(settings, user);
        var nomor = await stok.SimpanAsync("RI-1", "D1", [new("OB", 3, "3x1", [8, 20])]);
        Assert.StartsWith("SP", nomor);
        Assert.Equal("true", await db.StrAsync("SELECT jam08 FROM detail_permintaan_stok_obat_pasien WHERE no_permintaan=@p0", nomor));
        Assert.Equal("false", await db.StrAsync("SELECT jam09 FROM detail_permintaan_stok_obat_pasien WHERE no_permintaan=@p0", nomor));
        await Assert.ThrowsAsync<ArgumentException>(() => stok.SimpanAsync("RI-1", "D1", [new("OB", 0, "3x1", [])]));

        var isi = await stok.BacaAsync(nomor);
        Assert.Equal(new[] { 8, 20 }, Assert.Single(isi.Baris).Isi.Jam);
        await stok.SimpanAsync("RI-1", "D1", [new("OB", 5, "2x1", [9])], nomor);
        Assert.Equal(5, await db.CountAsync("SELECT jml FROM detail_permintaan_stok_obat_pasien WHERE no_permintaan=@p0", nomor));
        await db.ExecAsync("UPDATE permintaan_stok_obat_pasien SET status='Sudah' WHERE no_permintaan=@p0", nomor);
        await Assert.ThrowsAsync<InvalidOperationException>(() => stok.SimpanAsync("RI-1", "D1", [new("OB", 1, "1x1", [])], nomor));

        // PCRA: nomor otomatis, lalu pilihan risikonya.
        await db.ExecAsync("INSERT INTO pcra_icra_jenis_aktivitas_proyek VALUES('A1','Renovasi')");
        await db.ExecAsync("INSERT INTO pcra_icra_kelas_risiko_pencegahan VALUES('I','Kelas I')");
        await db.ExecAsync("INSERT INTO pcra_icra_identifkasi_risiko_infeksi VALUES('R1','Debu')");
        var tanggal = new DateTime(2026, 12, 5, 8, 0, 0);
        var noPcra = await repo.SaveAsync(PraKonstruksiSpecs.Pengkajian, new()
        {
            ["no_pcra"] = "", ["tanggal_pengkajian"] = tanggal, ["no_proyek"] = "PR1", ["nama_proyek"] = "Proyek", ["mulai_proyek"] = tanggal.Date,
            ["perkiraan_selesai"] = tanggal.Date, ["kode_aktivitas"] = "A1", ["kode_kelas_risiko"] = "I", ["dibutuhkan_icra"] = "Ya",
            ["nik_timk3"] = "P1", ["nik_pjproyek"] = "P1", ["nik_manajer"] = "P1", ["nik_direktur"] = "P1",
        }, null);
        Assert.Equal("PCRA20261205001", noPcra);
        await repo.SaveAsync(PraKonstruksiSpecs.Semua[2], new() { ["no_pcra"] = noPcra, ["kode_risiko"] = "R1" }, null);

        // Pengajuan lalu surat pemesanan obat: satuan beli, jumlah2 dalam satuan kecil.
        await db.ExecAsync("UPDATE databarang SET kode_sat='TAB',kode_satbesar='BOX',isi=10,h_beli=500 WHERE kode_brng='OB'");
        var ajuan = new SimrsGramedika.Data.Inventaris.LogistikPengajuanService(settings, SimrsGramedika.Data.Inventaris.LogistikGudang.Medis);
        var pesan = new SimrsGramedika.Data.Inventaris.LogistikSuratPemesananService(settings, SimrsGramedika.Data.Inventaris.LogistikGudang.Medis);
        var obat = Assert.Single(await ajuan.BarangAsync("OB"));
        Assert.Equal(("BOX", 5000d), (obat.Satuan, obat.Harga));
        var noAjuan = await ajuan.SimpanAsync(DateTime.Today, "P1", "Stok bulanan", [new("OB", 2, 5000)]);
        Assert.StartsWith("PBM", noAjuan);
        Assert.Equal(20, await db.CountAsync("SELECT jumlah2 FROM detail_pengajuan_barang_medis WHERE no_pengajuan=@p0", noAjuan));
        await ajuan.UbahStatusAsync(noAjuan, "Disetujui");
        Assert.Single(await pesan.BacaPengajuanAsync(noAjuan));
        await db.ExecAsync("INSERT INTO datasuplier(kode_suplier,nama_suplier) VALUES('S1','Suplier')");
        var noSurat = await pesan.SimpanAsync(new("S1", "P1", DateTime.Today, 11, 0), [new("OB", 2, 5000, 10, false)]);
        Assert.StartsWith("SPM", noSurat);
        Assert.Equal(20, await db.CountAsync("SELECT jumlah2 FROM detail_surat_pemesanan_medis WHERE no_pemesanan=@p0", noSurat));
        Assert.Equal(9000d, Convert.ToDouble(await db.ScalarAsync("SELECT total2 FROM surat_pemesanan_medis WHERE no_pemesanan=@p0", noSurat)));
        Assert.Single(await pesan.DaftarAsync(DateTime.Today, DateTime.Today, ""));
        await pesan.HapusAsync(noSurat);
        await ajuan.HapusAsync(noAjuan);

        // MCU perusahaan: registrasi tanpa biaya, status hasil, batal, lalu hapus.
        await db.ExecAsync("INSERT INTO booking_mcu_perusahaan(tanggal_booking,jam_booking,no_rkm_medis,tanggal_mcu,no_mcu,status,kode_perusahaan) VALUES(CURDATE(),CURTIME(),'000001',CURDATE(),'MCU1','Terdaftar','-')");
        var mcu = new SimrsGramedika.Data.BookingMcuService(settings, user);
        await Assert.ThrowsAsync<InvalidOperationException>(() => mcu.SetStatusAsync("MCU1", "Selesai"));
        var rawatMcu = await mcu.RegistrasiAsync("MCU1", "D1", "U1", "A01");
        Assert.Equal("Menunggu Hasil", await db.StrAsync("SELECT status FROM booking_mcu_perusahaan WHERE no_mcu='MCU1'"));
        Assert.Equal(0, await db.CountAsync("SELECT biaya_reg FROM reg_periksa WHERE no_rawat=@p0", rawatMcu));
        await Assert.ThrowsAsync<InvalidOperationException>(() => mcu.HapusAsync("MCU1"));
        await mcu.SetStatusAsync("MCU1", "Selesai");
        await mcu.BatalRegistrasiAsync("MCU1");
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM reg_periksa WHERE no_rawat=@p0", rawatMcu));
        await mcu.HapusAsync("MCU1");

        // Pengajuan pasien baru dari perusahaan menjadi pasien dan booking MCU.
        await db.ExecAsync("""
            INSERT INTO booking_mcu_perusahaan_pasien_baru(no_pengajuan,nm_pasien,no_ktp,jk,tmp_lahir,tgl_lahir,nm_ibu,alamat,kelurahan,kecamatan,kabupaten,propinsi,
                gol_darah,pekerjaan,stts_nikah,agama,tgl_mcu,no_tlp,umur,pnd,keluarga,namakeluarga,pekerjaanpj,alamatpj,kelurahanpj,kecamatanpj,kabupatenpj,propinsipj,
                perusahaan_pasien,suku_bangsa,bahasa_pasien,cacat_fisik,email,nip,status)
            VALUES('PG1','Karyawan Baru','3300000000000001','L','Kota','1990-01-01','Ibu','Jalan','Desa','Kec','Kab','Prov',
                '-','Karyawan','MENIKAH','ISLAM','2026-12-28','0800000000','36 Th','-','DIRI SENDIRI','Karyawan Baru','Karyawan','Jalan','Desa','Kec','Kab','Prov',
                '-','Jawa','Indonesia','-','-','-','Belum Dikonfirmasi')
            """);
        Assert.Single(await mcu.PengajuanAsync());
        await db.ExecAsync("INSERT INTO set_urut_no_rkm_medis VALUES('Straight','No','No','Depan')");
        await db.ExecAsync("INSERT INTO perusahaan_pasien(kode_perusahaan,nama_perusahaan) VALUES('-','-')");
        // Booking MCU yang gagal ikut membatalkan pasien, sehingga konfirmasi ulang tidak membuat pasien ganda.
        var sebelum = await db.CountAsync("SELECT COUNT(*) FROM pasien");
        await db.ExecAsync("CREATE TRIGGER gagal_mcu BEFORE INSERT ON booking_mcu_perusahaan FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='uji gagal'");
        await Assert.ThrowsAnyAsync<Exception>(() => mcu.KonfirmasiAsync("PG1", "A01"));
        Assert.Equal(sebelum, await db.CountAsync("SELECT COUNT(*) FROM pasien"));
        Assert.Single(await mcu.PengajuanAsync());
        await db.ExecAsync("DROP TRIGGER gagal_mcu");
        var baru = await mcu.KonfirmasiAsync("PG1", "A01");
        Assert.Equal("MCU202612280001", baru.NoMcu);
        Assert.Empty(await mcu.PengajuanAsync());
    }
}
