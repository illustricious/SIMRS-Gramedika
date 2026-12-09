using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class KomunikasiTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_KOMUNIKASI_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema simrs_komunikasi_fixture.";
        }
    }

    [FixtureFact]
    public async Task MintaJawabDanBatasanPengirim()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", User = "root", Database = "simrs_komunikasi_fixture",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_KOMUNIKASI_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode=''");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES ('RM','Pasien Uji')");
        await db.ExecAsync("INSERT INTO reg_periksa(no_rawat,no_rkm_medis) VALUES ('RAWAT-1','RM')");
        await db.ExecAsync("INSERT INTO dokter(kd_dokter,nm_dokter) VALUES ('D1','Dokter Satu'),('D2','Dokter Dua')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES ('P1','Petugas Satu')");

        KomunikasiService Sebagai(string akun, params string[] izin) =>
            new(settings, new AuthenticatedUser { UserId = akun, Permissions = new HashSet<string>(izin) });
        var admin = new KomunikasiService(settings, new AuthenticatedUser { UserId = "admin", IsAdminUtama = true });
        var waktu = new DateTime(2026, 12, 9, 10, 0, 0);
        var hari = waktu.Date;

        // Konsultasi medik
        var medik = KomunikasiKatalog.Medik;
        var pengirim = Sebagai("D1", medik.Izin, medik.IzinJawab);
        var tujuan = Sebagai("D2", medik.Izin, medik.IzinJawab);
        var minta = new PermintaanKomunikasi("RAWAT-1", waktu, "D1", "D2", ["Konsultasi", "Diagnosis", "Mohon evaluasi"]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => pengirim.TambahAsync(medik, minta with { Dikonsuli = "D1" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => tujuan.TambahAsync(medik, minta));
        var nomor = await pengirim.TambahAsync(medik, minta);
        Assert.Equal("KM202612090001", nomor);
        Assert.Equal("KM202612090002", await pengirim.TambahAsync(medik, minta));

        await Assert.ThrowsAsync<InvalidOperationException>(() => tujuan.UbahAsync(medik, nomor, minta with { Pengirim = "D2", Dikonsuli = "D1" }));
        await pengirim.UbahAsync(medik, nomor, minta with { Nilai = ["Evaluasi", "Diagnosis baru", "Uraian baru"] });
        await Assert.ThrowsAsync<InvalidOperationException>(() => pengirim.JawabAsync(medik, nomor, waktu, ["A", "B"]));
        await tujuan.JawabAsync(medik, nomor, waktu, ["Diagnosis jawab", "Saran"]);
        await tujuan.JawabAsync(medik, nomor, waktu, ["Diagnosis jawab", "Saran revisi"]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => pengirim.UbahAsync(medik, nomor, minta));
        await Assert.ThrowsAsync<InvalidOperationException>(() => pengirim.HapusAsync(medik, nomor));

        var daftar = await tujuan.DaftarAsync(medik, hari, hari);
        Assert.Equal(2, daftar.Count);
        var terjawab = daftar.Single(r => r.S("no_permintaan") == nomor);
        Assert.Equal("Saran revisi", terjawab.S("j_uraian_jawaban"));
        Assert.Equal("Evaluasi", terjawab.S("jenis_permintaan"));
        Assert.Equal("Dokter Dua", terjawab.S("nama_dikonsuli"));
        Assert.Empty(await Sebagai("D3", medik.Izin).DaftarAsync(medik, hari, hari));
        await admin.HapusAsync(medik, nomor);
        Assert.Single(await admin.DaftarAsync(medik, hari, hari, noRawat: "RAWAT-1"));

        // Konsultasi perawat
        var perawat = KomunikasiKatalog.Perawat;
        var suster = Sebagai("P1", perawat.Izin);
        var sbar = await suster.TambahAsync(perawat, new("RAWAT-1", waktu, "P1", "D2", ["S", "B", "A", "R"]));
        await Sebagai("D2", perawat.IzinJawab).JawabAsync(perawat, sbar, waktu, ["Ya", "Instruksi", "Rencana"]);
        Assert.Equal("Instruksi", (await suster.DaftarAsync(perawat, hari, hari, "Pasien")).Single().S("j_instruksi"));

        // Pelayanan informasi obat
        var pio = KomunikasiKatalog.InformasiObat;
        var farmasi = Sebagai("P1", pio.Izin, pio.IzinJawab);
        var tanya = new PermintaanKomunikasi("RAWAT-1", waktu, "", "",
            ["Lisan", "Penanya", "Pasien", "0800", "Dosis", "", "Berapa dosisnya"]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => farmasi.TambahAsync(pio, tanya with { Nilai = ["Surat", "x", "Pasien", "1", "Dosis", "", "y"] }));
        var tiket = await farmasi.TambahAsync(pio, tanya);
        Assert.StartsWith("PIO20261209", tiket);
        await farmasi.UbahAsync(pio, tiket, tanya);
        await farmasi.JawabAsync(pio, tiket, waktu, ["Tertulis", "Segera", "Jawaban", "Referensi"], nip: "ORANG-LAIN");
        var baris = (await farmasi.DaftarAsync(pio, hari, hari)).Single();
        Assert.Equal("P1", baris.S("j_nip"));
        Assert.Equal("Jawaban", baris.S("j_jawaban"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => farmasi.HapusAsync(pio, tiket));
    }

    [FixtureFact]
    public async Task RekonsiliasiObat_SimpanKonfirmasiDanHapus()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", User = "root", Database = "simrs_komunikasi_fixture",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_KOMUNIKASI_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode=''");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES ('RM2','Pasien Rekon')");
        await db.ExecAsync("INSERT INTO reg_periksa(no_rawat,no_rkm_medis) VALUES ('RAWAT-R','RM2')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES ('R1','Perawat Rekon'),('R2','Apoteker Rekon')");
        var perawat = new RekonsiliasiObatService(settings, new AuthenticatedUser
            { UserId = "R1", Permissions = new HashSet<string> { RekonsiliasiObatService.Izin } });
        var apoteker = new RekonsiliasiObatService(settings, new AuthenticatedUser
            { UserId = "R2", Permissions = new HashSet<string> { RekonsiliasiObatService.Izin, RekonsiliasiObatService.IzinKonfirmasi } });
        var waktu = new DateTime(2026, 12, 9, 9, 0, 0);
        ObatRekonsiliasi Obat(string nama = "Amlodipin") => new(nama, "5 mg", "1x1", "Sesudah makan", "Kemarin", "Lanjut", "");
        RekonsiliasiBaru Isi(params ObatRekonsiliasi[] obat) =>
            new("RAWAT-R", waktu, "Admisi", "Penisilin", "Ruam", "Ringan", "ORANG-LAIN", obat);

        await Assert.ThrowsAsync<InvalidOperationException>(() => perawat.SimpanAsync(Isi()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => perawat.SimpanAsync(Isi(Obat() with { Dosis = "" })));
        var nomor = await perawat.SimpanAsync(Isi(Obat(), Obat("Metformin")));
        Assert.Equal("RO202612090001", nomor);
        var daftar = await perawat.DaftarAsync(waktu, waktu);
        Assert.Equal("R1", daftar.Single().S("nip"));
        Assert.Equal(2, (await perawat.ObatAsync(nomor)).Count);

        await Assert.ThrowsAsync<InvalidOperationException>(() => perawat.KonfirmasiAsync(nomor, waktu, waktu, waktu, "R1"));
        await apoteker.KonfirmasiAsync(nomor, waktu, waktu.AddHours(1), waktu.AddHours(2), "ORANG-LAIN");
        await apoteker.KonfirmasiAsync(nomor, waktu, waktu.AddHours(1), waktu.AddHours(3), "ORANG-LAIN");
        var terkonfirmasi = (await perawat.DaftarAsync(waktu, waktu)).Single();
        Assert.Equal("Apoteker Rekon", terkonfirmasi.S("nama_apoteker"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => perawat.HapusAsync(nomor));
        await apoteker.HapusAsync(nomor);
        Assert.Empty(await apoteker.DaftarAsync(waktu, waktu));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM rekonsiliasi_obat_detail_obat WHERE no_rekonsiliasi=@p0", nomor));
    }

    [FixtureFact]
    public async Task TransferAntarRuang_SalahSatuPetugasHarusAkunLogin()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", User = "root", Database = "simrs_komunikasi_fixture",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_KOMUNIKASI_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode=''");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES ('RM3','Pasien Transfer')");
        await db.ExecAsync("INSERT INTO reg_periksa(no_rawat,no_rkm_medis,tgl_registrasi,jam_reg) VALUES ('RAWAT-T','RM3','2026-12-01','08:00:00')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES ('T1','Penyerah'),('T2','Penerima'),('T3','Orang Lain')");
        var form = SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Cari("btnTransferPasienAntarRuang")!;
        SimrsGramedika.Data.RekamMedis.FormKlinisService Sebagai(string akun) => new(settings,
            new AuthenticatedUser { UserId = akun, Permissions = new HashSet<string> { form.Izin } }, form, "RAWAT-T");
        var isi = form.Isian.ToDictionary(i => i.Kolom, i => i.Pilihan?.First() ?? (i.Tanggal || i.TanggalJam ? "" : "1"));
        isi["nip_menerima"] = "T2";
        isi["tanggal_pindah"] = "";
        var waktu = new DateTime(2026, 12, 9, 8, 0, 0);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Sebagai("T3").SimpanAsync(waktu, "T1", isi));
        await Sebagai("T1").SimpanAsync(waktu, "T1", isi);
        var (_, catatan) = await Sebagai("T2").MuatAsync();
        var tersimpan = Assert.Single(catatan);
        await Sebagai("T2").UbahAsync(tersimpan, waktu, "T1", new Dictionary<string, string>(isi) { ["asal_ruang"] = "Ruang Baru" });
        await Assert.ThrowsAsync<InvalidOperationException>(() => Sebagai("T3").HapusAsync(tersimpan));
    }

    [FixtureFact]
    public async Task SuratKontrol_BookingKuotaUbahDanHapus()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", User = "root", Database = "simrs_komunikasi_fixture",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_KOMUNIKASI_FIXTURE_PORT")!), JadwalDokterDiRegistrasi = true,
            KhanzaProperties = new(StringComparer.Ordinal) { ["JADIKANBOOKINGSURATKONTROL"] = "yes" } };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode=''");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien,kd_pj) VALUES ('K1','Pasien Satu','UMU'),('K2','Pasien Dua','UMU')");
        await db.ExecAsync("INSERT INTO dokter(kd_dokter,nm_dokter) VALUES ('DK','Dokter Kontrol')");
        await db.ExecAsync("INSERT INTO poliklinik(kd_poli,nm_poli) VALUES ('POL','Poli Uji')");
        var kontrol = new DateTime(2026, 12, 14, 9, 0, 0); // Senin
        await db.ExecAsync("INSERT INTO jadwal(kd_dokter,hari_kerja,kd_poli,kuota) VALUES ('DK','SENIN','POL',1)");
        var admin = new SuratKontrolService(settings, new AuthenticatedUser { UserId = "admin", IsAdminUtama = true });
        var biasa = new SuratKontrolService(settings, new AuthenticatedUser { UserId = "U1", Permissions = new HashSet<string> { SuratKontrolService.Izin } });
        var tanpaHak = new SuratKontrolService(settings, new AuthenticatedUser { UserId = "U2" });
        SuratKontrolIsi Isi(string rm) => new(rm, "DK", "POL", new DateTime(2026, 12, 9, 8, 0, 0), kontrol, "Hipertensi", "Amlodipin", "", "", "", "", "Menunggu");

        await Assert.ThrowsAsync<InvalidOperationException>(() => tanpaHak.SimpanAsync(Isi("K1")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => biasa.SimpanAsync(Isi("K1") with { Terapi = " " }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => biasa.SimpanAsync(Isi("K1") with { KodeDokter = "XX" }));
        var nomor = await biasa.SimpanAsync(Isi("K1"));
        Assert.Equal(new("000001", "001"), nomor);
        // Kuota jadwal satu: akun biasa ditolak, admin tetap boleh dan mendapat nomor berikutnya.
        await Assert.ThrowsAsync<InvalidOperationException>(() => biasa.SimpanAsync(Isi("K2")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => admin.SimpanAsync(Isi("K1")));
        Assert.Equal(new("000002", "002"), await admin.SimpanAsync(Isi("K2")));

        var daftar = await biasa.DaftarAsync(DaftarSuratKontrol.Menunggu, kontrol, kontrol);
        Assert.Equal(2, daftar.Count);
        Assert.Equal("Poli Uji", daftar.First().S("nm_poli"));
        Assert.Single(await biasa.DaftarAsync(DaftarSuratKontrol.Menunggu, kontrol, kontrol, noRm: "K2"));

        await biasa.UbahAsync(2026, "000001", Isi("K1") with { Status = "Sudah Periksa", Diagnosa = "Diagnosa baru" });
        Assert.Single(await biasa.DaftarAsync(DaftarSuratKontrol.SudahDiproses, new DateTime(2026, 12, 9), new DateTime(2026, 12, 9)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => biasa.UbahAsync(2025, "000001", Isi("K1")));

        // Booking yang sudah menjadi registrasi dipertahankan saat surat dihapus.
        await db.ExecAsync("UPDATE booking_registrasi SET status='Terdaftar' WHERE no_rkm_medis='K1'");
        await biasa.HapusAsync(2026, "000001");
        await biasa.HapusAsync(2026, "000002");
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM booking_registrasi"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM skdp_bpjs"));
    }
}
