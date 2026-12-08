using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Kepegawaian;
using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

/// <summary>Nomor antrean (URUTNOREG, BASENOREG) dan kuota jadwal pada registrasi.</summary>
public class NomorAntreanTests
{
    [Fact]
    public void BawaanSamaDenganPerilakuSebelumnyaDanTersalin()
    {
        var bawaan = new DatabaseSettings();
        Assert.Equal(("dokter", "registrasi", false), (bawaan.UrutNoReg, bawaan.BaseNoReg, bawaan.JadwalDokterDiRegistrasi));
        var diubah = new DatabaseSettings { UrutNoReg = "dokter + poli", BaseNoReg = "booking", JadwalDokterDiRegistrasi = true }
            .With(name: "Salinan");
        Assert.Equal(("dokter + poli", "booking", true), (diubah.UrutNoReg, diubah.BaseNoReg, diubah.JadwalDokterDiRegistrasi));
    }

    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_ANTREAN_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema kosong simrs_antrean_fixture pada MariaDB lokal.";
        }
    }

    [FixtureFact]
    public async Task TiketLoketBerurutanPerHariWalauDicetakBersamaan()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_ANTREAN_FIXTURE_PORT")!),
            Database = "simrs_antrean_fixture", User = "root",
            Password = Environment.GetEnvironmentVariable("SIMRS_ANTREAN_FIXTURE_PASSWORD") ?? "",
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("INSERT INTO antriloketcetak VALUES (CURRENT_DATE-INTERVAL 1 DAY,'10:00:00','999')");
        var repo = new TiketLoketRepository(settings);
        Assert.Equal("001", (await repo.PratinjauAsync()).Nomor);
        var tiket = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => repo.AmbilAsync()));
        Assert.Equal(new[] { "001", "002", "003", "004" }, tiket.Select(x => x.Nomor).Order().ToArray());
        Assert.Equal(4, await db.CountAsync("SELECT COUNT(*) FROM antriloketcetak WHERE tanggal=CURRENT_DATE"));
        Assert.Equal("005", (await repo.PratinjauAsync()).Nomor);
        var pdf = SimrsGramedika.UI.Modules.Antrian.TiketLoketWindow.GeneratePdf(tiket[0],
            new KopInstansi("RS Uji", "Alamat Sintetis", "", "", null));
        try { Assert.True(new FileInfo(pdf).Length > 1000); }
        finally { File.Delete(pdf); }
    }

    [FixtureFact]
    public async Task Loket2MemisahkanPanggilanAntarloket()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_ANTREAN_FIXTURE_PORT")!),
            Database = "simrs_antrean_fixture", User = "root",
            Password = Environment.GetEnvironmentVariable("SIMRS_ANTREAN_FIXTURE_PASSWORD") ?? "",
        };
        var repo = new AntrianLoket2Repository(settings);
        Assert.Equal((null, 1), await repo.BacaAsync(1));
        await Task.WhenAll(repo.PanggilAsync(1, 3), repo.PanggilAsync(2, 4));
        Assert.Equal((new AntrianLoketCall(1, 3), 5), await repo.BacaAsync(1));
        Assert.Equal((new AntrianLoketCall(2, 4), 5), await repo.BacaAsync(2));
        await Task.WhenAll(repo.PanggilAsync(1, 5), repo.PanggilAsync(1, 5));
        await using var db = await Db.OpenAsync(settings);
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM antriloket WHERE loket=1 AND antrian=5"));
        await repo.StopAsync(1);
        Assert.Equal((null, 5), await repo.BacaAsync(1));
        Assert.Equal((new AntrianLoketCall(2, 4), 5), await repo.BacaAsync(2));
    }

    [FixtureFact]
    public async Task ApotekMenggantiSatuPanggilanAktif()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_ANTREAN_FIXTURE_PORT")!),
            Database = "simrs_antrean_fixture", User = "root",
            Password = Environment.GetEnvironmentVariable("SIMRS_ANTREAN_FIXTURE_PASSWORD") ?? "",
        };
        var repo = new AntrianApotekRepository(settings);
        await using var db = await Db.OpenAsync(settings);
        Assert.Null(await repo.BacaAsync());
        await db.ExecAsync("INSERT INTO antriapotek VALUES (1,3),(1,3),(2,5)");
        await Task.WhenAll(repo.PanggilAsync(1, 3), repo.PanggilAsync(1, 3));
        Assert.Equal(new AntrianLoketCall(1, 3), await repo.BacaAsync());
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM antriapotek"));
        await Task.WhenAll(repo.PanggilAsync(2, 4), repo.PanggilAsync(3, 5));
        Assert.Contains(await repo.BacaAsync(), new[] { new AntrianLoketCall(2, 4), new AntrianLoketCall(3, 5) });
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM antriapotek"));
        await repo.PanggilAsync(9, 8);
        Assert.Equal(new AntrianLoketCall(9, 8), await repo.BacaAsync());
        await repo.StopAsync();
        Assert.Null(await repo.BacaAsync());
    }

    [FixtureFact]
    public async Task PresensiTopbarMembatasiCutiKePegawaiYangLogin()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_ANTREAN_FIXTURE_PORT")!),
            Database = "simrs_antrean_fixture", User = "root",
            Password = Environment.GetEnvironmentVariable("SIMRS_ANTREAN_FIXTURE_PASSWORD") ?? "",
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO departemen(dep_id,nama) VALUES ('UJI','Unit Uji')");
        await db.ExecAsync("""
            INSERT INTO pegawai(nik,nama,departemen,stts_aktif) VALUES
            ('PEG1','Pegawai Satu','UJI','AKTIF'),('PEG2','Pegawai Dua','UJI','AKTIF')
            """);
        await db.ExecAsync("""
            INSERT INTO rekap_presensi(id,shift,jam_datang,jam_pulang,status,keterlambatan,durasi,keterangan,photo)
            SELECT id,'Pagi',CURRENT_DATE+INTERVAL 7 HOUR,CURRENT_DATE+INTERVAL 15 HOUR,'Tepat Waktu','0','08:00','',''
            FROM pegawai WHERE nik='PEG1'
            """);
        var reports = new ReportRepository(settings);
        var pulang = PresensiTopbarSpecs.SudahPulang;
        Assert.Equal("PEG1", Assert.Single(await reports.RunAsync(pulang, "Satu", default, default, 0)).S("nik"));
        var belum = PresensiTopbarSpecs.BelumDatang;
        Assert.Equal("PEG2", Assert.Single(await reports.RunAsync(belum, "Dua", default, default, 0)).S("nik"));

        var repo = new MasterRepository(settings);
        var sendiri = PresensiTopbarSpecs.PengajuanSendiri("PEG1");
        var lain = PresensiTopbarSpecs.PengajuanSendiri("PEG2");
        var hari = DateTime.Today;
        var isian = new Dictionary<string, object?>
        {
            ["tanggal"] = hari, ["tanggal_awal"] = hari, ["tanggal_akhir"] = hari.AddDays(1),
            ["urgensi"] = "Tahunan", ["alamat"] = "Alamat Uji", ["jumlah"] = 1L,
            ["kepentingan"] = "Uji", ["nik_pj"] = "PEG2",
        };
        var nomor = await repo.SaveAsync(sendiri, isian, null);
        var kunci = new Dictionary<string, object?> { ["no_pengajuan"] = nomor };
        Assert.Empty(await repo.ListAsync(lain, null, hari, hari));
        Assert.Equal("Proses Pengajuan", Assert.Single(await repo.ListAsync(sendiri, null, hari, hari)).S("status"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(lain, kunci));
        await db.ExecAsync("UPDATE pengajuan_cuti SET status='Disetujui' WHERE no_pengajuan=@p0", nomor);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(sendiri, kunci));
    }

    [FixtureFact]
    public async Task NomorMengikutiPengaturan()
    {
        DatabaseSettings Atur(string urut = "dokter", string dasar = "registrasi", bool kuota = false) => new()
        {
            Host = "127.0.0.1", Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_ANTREAN_FIXTURE_PORT")!),
            Database = "simrs_antrean_fixture", User = "root",
            Password = Environment.GetEnvironmentVariable("SIMRS_ANTREAN_FIXTURE_PASSWORD") ?? "",
            UrutNoReg = urut, BaseNoReg = dasar, JadwalDokterDiRegistrasi = kuota,
        };

        await using var db = await Db.OpenAsync(Atur());
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM reg_periksa"));
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien,tgl_lahir,tgl_daftar) VALUES('000001','PASIEN UJI','1990-01-01','2020-01-01')");
        await db.ExecAsync("INSERT INTO dokter(kd_dokter,nm_dokter) VALUES('D1','SATU'),('D2','DUA')");
        await db.ExecAsync("INSERT INTO penjab(kd_pj,png_jawab) VALUES('UMU','UMUM')");
        await db.ExecAsync("INSERT INTO poliklinik(kd_poli,nm_poli,registrasi,registrasilama) VALUES('P1','Poli Satu',10,5),('P2','Poli Dua',10,5),('IGDK','IGD',20,15)");

        var waktu = new DateTime(2026, 11, 26, 9, 0, 0);
        var akses = new RegistrasiAkses(false, false);
        async Task<(string NoReg, string NoRawat)> Daftar(DatabaseSettings s, string dokter, string poli)
        {
            var noRawat = await new RegistrasiService(s).DaftarAsync(
                new("000001", dokter, poli, "UMU", "PJ", "ALAMAT", "DIRI SENDIRI", waktu), akses);
            return (await db.StrAsync("SELECT no_reg FROM reg_periksa WHERE no_rawat=@p0", noRawat), noRawat);
        }

        // Per dokter (bawaan): poli tidak memengaruhi urutan.
        Assert.Equal("001", (await Daftar(Atur(), "D1", "P1")).NoReg);
        var kedua = await Daftar(Atur(), "D1", "P2");
        Assert.Equal("002", kedua.NoReg);
        // Per poli dan per dokter+poli.
        Assert.Equal("002", (await Daftar(Atur("poli"), "D2", "P1")).NoReg);
        Assert.Equal("001", (await Daftar(Atur("dokter + poli"), "D2", "P2")).NoReg);

        // Setelah ada yang dihapus, nomor rawat tetap dari yang terbesar sehingga tidak bentrok.
        await db.ExecAsync("DELETE FROM reg_periksa WHERE no_rawat=@p0", kedua.NoRawat);
        var igd = await Daftar(Atur("poli"), "D1", "IGDK");
        Assert.Equal(("001", "2026/11/26/000005"), igd);
        Assert.Equal(("Lama", "Baru"), (
            await db.StrAsync("SELECT stts_daftar FROM reg_periksa WHERE no_rawat=@p0", igd.NoRawat),
            await db.StrAsync("SELECT status_poli FROM reg_periksa WHERE no_rawat=@p0", igd.NoRawat)));

        // Dasar booking: nomor yang sudah dipesan untuk tanggal itu dilewati; dasar registrasi mengabaikannya.
        await db.ExecAsync("INSERT INTO booking_registrasi(no_rkm_medis,tanggal_periksa,kd_dokter,kd_poli,no_reg) VALUES('000001','2026-11-26','D2','P1','010')");
        Assert.Equal("011", (await Daftar(Atur(dasar: "booking"), "D2", "P1")).NoReg);
        await db.ExecAsync("UPDATE booking_registrasi SET no_reg='050'");
        Assert.Equal("012", (await Daftar(Atur(), "D2", "P1")).NoReg);

        // Kuota jadwal (26-11-2026 hari Kamis): berlaku bila diaktifkan, tidak untuk Admin Utama maupun IGD.
        await db.ExecAsync("INSERT INTO jadwal(kd_dokter,hari_kerja,jam_mulai,jam_selesai,kd_poli,kuota) VALUES('D1','KAMIS','08:00','12:00','P1',1),('D1','KAMIS','13:00','14:00','IGDK',1)");
        var tanpaJadwal = await Assert.ThrowsAsync<InvalidOperationException>(() => Daftar(Atur(kuota: true), "D2", "P1"));
        Assert.Contains("tidak memiliki jadwal", tanpaJadwal.Message);
        var salahPoli = await Assert.ThrowsAsync<InvalidOperationException>(() => Daftar(Atur(kuota: true), "D1", "P2"));
        Assert.Contains("tidak memiliki jadwal", salahPoli.Message);
        await db.ExecAsync("INSERT INTO jadwal(kd_dokter,hari_kerja,jam_mulai,jam_selesai,kd_poli,kuota) VALUES('D2','JUMAT','08:00','12:00','P1',10)");
        var salahHari = await Assert.ThrowsAsync<InvalidOperationException>(() => Daftar(Atur(kuota: true), "D2", "P1"));
        Assert.Contains("tidak memiliki jadwal", salahHari.Message);
        await db.ExecAsync("INSERT INTO jadwal(kd_dokter,hari_kerja,jam_mulai,jam_selesai,kd_poli,kuota) VALUES('D2','KAMIS','08:00','12:00','P1',10)");
        await Daftar(Atur(kuota: true), "D2", "P1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Daftar(Atur(kuota: true), "D1", "P1"));
        await Daftar(Atur(), "D1", "P1");
        await Daftar(Atur(kuota: true), "D1", "IGDK");
        await new RegistrasiService(Atur(kuota: true)).DaftarAsync(
            new("000001", "D1", "P1", "UMU", "PJ", "ALAMAT", "DIRI SENDIRI", waktu), new(true, true));

        // Panggil masuk poli dari Kasir: penanda per dokter/poli dan penerimaan berkas seperti Khanza.
        var rawatPanggil = await db.StrAsync("SELECT no_rawat FROM reg_periksa WHERE kd_dokter='D1' AND kd_poli='P1' ORDER BY no_rawat LIMIT 1");
        await db.ExecAsync("UPDATE reg_periksa SET tgl_registrasi=CURRENT_DATE,stts='Belum',status_lanjut='Ralan' WHERE no_rawat=@p0", rawatPanggil);
        await db.ExecAsync("INSERT INTO antripoli(kd_dokter,kd_poli,status,no_rawat) VALUES('D1','P1','0','LAMA'),('D2','P2','1','LAIN')");
        await db.ExecAsync("INSERT INTO mutasi_berkas(no_rawat,status,dikirim,diterima,kembali,tidakada,ranap) VALUES(@p0,'Sudah Dikirim','2020-01-01 00:00:00',NULL,NULL,NULL,'2020-01-01 00:00:00')", rawatPanggil);
        var kasir = new AuthenticatedUser { UserId = "uji", Permissions = new HashSet<string> { PanggilanPoliService.Izin } };
        var panggil = new PanggilanPoliService(Atur(), kasir);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new PanggilanPoliService(Atur(), new()).PanggilAsync(rawatPanggil));
        var hasil = await panggil.PanggilAsync(rawatPanggil);
        Assert.Equal(("D1", "P1", rawatPanggil), (hasil.Dokter, hasil.Poli, hasil.NoRawat));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM antripoli WHERE kd_dokter='D1' AND kd_poli='P1' AND no_rawat=@p0 AND status='1'", rawatPanggil));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM antripoli WHERE kd_dokter='D2' AND kd_poli='P2' AND no_rawat='LAIN'"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM mutasi_berkas WHERE no_rawat=@p0 AND status='Sudah Diterima' AND diterima IS NOT NULL AND dikirim='2020-01-01 00:00:00'", rawatPanggil));
        await using var context = SimrsGramedikaDbContextFactory.Create(Atur());
        var board = new AntrianRepository(context);
        var snapshot = await board.LoadAsync(AntrianBoardKind.PoliDokter, "P1", "D1");
        Assert.True(Assert.Single(snapshot.Calls).Ring);
        Assert.Contains(rawatPanggil, snapshot.Calls[0].Text);
        Assert.Contains(snapshot.Rows, row => row[1] == rawatPanggil);
        Assert.False(Assert.Single((await board.LoadAsync(AntrianBoardKind.PoliDokter, "P1", "D1")).Calls).Ring);
        await panggil.PanggilAsync(rawatPanggil);
        Assert.True(Assert.Single((await board.LoadAsync(AntrianBoardKind.PoliDokter, "P1", "D1")).Calls).Ring);
        await db.ExecAsync("UPDATE reg_periksa SET stts='Batal' WHERE no_rawat=@p0", rawatPanggil);
        await Assert.ThrowsAsync<InvalidOperationException>(() => panggil.PanggilAsync(rawatPanggil));
        await db.ExecAsync("UPDATE reg_periksa SET stts='Belum',status_lanjut='Ranap' WHERE no_rawat=@p0", rawatPanggil);
        await Assert.ThrowsAsync<InvalidOperationException>(() => panggil.PanggilAsync(rawatPanggil));
        await db.ExecAsync("UPDATE reg_periksa SET status_lanjut='Ralan',tgl_registrasi=DATE_SUB(CURRENT_DATE,INTERVAL 1 DAY) WHERE no_rawat=@p0", rawatPanggil);
        await Assert.ThrowsAsync<InvalidOperationException>(() => panggil.PanggilAsync(rawatPanggil));
        await db.ExecAsync("UPDATE reg_periksa SET tgl_registrasi=CURRENT_DATE WHERE no_rawat=@p0", rawatPanggil);
        await db.ExecAsync("RENAME TABLE antripoli TO antripoli_uji_simpan");
        try
        {
            var gagal = await Assert.ThrowsAsync<InvalidOperationException>(() => panggil.PanggilAsync(rawatPanggil));
            Assert.Contains("berkas sudah tercatat", gagal.Message);
            Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM mutasi_berkas WHERE no_rawat=@p0 AND status='Sudah Diterima'", rawatPanggil));
        }
        finally { await db.ExecAsync("RENAME TABLE antripoli_uji_simpan TO antripoli"); }

        // Dua operator pada poli yang sama tidak boleh memanggil pasien yang sama.
        var rawatUnit = (await db.QueryAsync("SELECT no_rawat FROM reg_periksa WHERE kd_dokter='D1' AND kd_poli='P1' ORDER BY no_rawat LIMIT 2")).Select(r => r.S("no_rawat")).ToArray();
        Assert.Equal(2, rawatUnit.Length);
        await db.ExecAsync("UPDATE reg_periksa SET tgl_registrasi=CURRENT_DATE, stts='Belum',jam_reg='08:00:00' WHERE no_rawat IN (@p0,@p1)", rawatUnit[0], rawatUnit[1]);
        var unit = new AntreanUnitRepository(Atur());
        var dipanggil = await Task.WhenAll(unit.PanggilAsync("P1", "D1"), unit.PanggilAsync("P1", "D1"));
        Assert.Equal(rawatUnit.Order(), dipanggil.Select(p => p.NoRawat).Order());
        Assert.Equal(2, await db.CountAsync("SELECT COUNT(*) FROM reg_periksa WHERE no_rawat IN (@p0,@p1) AND stts='Sudah'", rawatUnit[0], rawatUnit[1]));
        await unit.KembalikanAsync(dipanggil[0], "P1", "D1");
        Assert.Contains((await unit.DaftarAsync("P1", "D1")), p => p.NoRawat == dipanggil[0].NoRawat);
        await Assert.ThrowsAsync<InvalidOperationException>(() => unit.KembalikanAsync(dipanggil[0], "P1", "D1"));

    }
}
