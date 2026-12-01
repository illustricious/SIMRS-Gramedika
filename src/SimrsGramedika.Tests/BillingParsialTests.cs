using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class BillingParsialTests
{
    [Fact]
    public async Task PembayaranDitolakSaatAktivasiMati()
    {
        var user = new AuthenticatedUser { UserId = "uji", Permissions = new HashSet<string> { "billing_ralan", "billing_parsial" } };
        var service = new BillingParsialTransaksi(new DatabaseSettings(), user);
        var komponen = new TindakanParsial("Registrasi", "REG", "", "", "reg|UJI", null, null, "Registrasi", 100, "Belum");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.BayarAsync("UJI", komponen, "Tunai"));
        Assert.Contains("belum diaktifkan", error.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.PeriksaPembukaanRegistrasiAsync("UJI"));
    }

    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PARSIAL_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_parsial_fixture.";
        }
    }

    [FixtureFact]
    public async Task BayarDanBatalkanTindakanSertaRegistrasiSecaraAtomik()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_parsial_fixture", User = "root",
            AktifkanBillingParsial = true, Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PARSIAL_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("DELETE FROM grm_billing_parsial");
        foreach (var (kode,nama) in new[] { ("KAS","Kas"),("REG","Registrasi"),("SUS","Suspen Tindakan"),("TIN","Tindakan"),("SUL","Suspen Laboratorium"),("LAB","Laboratorium") })
            await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES (@p0,@p1) ON DUPLICATE KEY UPDATE nm_rek=VALUES(nm_rek)",kode,nama);
        await db.ExecAsync("INSERT INTO akun_bayar(nama_bayar,kd_rek,ppn) VALUES ('Tunai Uji','KAS',0) ON DUPLICATE KEY UPDATE kd_rek='KAS',ppn=0");

        var akunCols = await db.QueryAsync("""
            SELECT COLUMN_NAME FROM information_schema.columns
            WHERE table_schema=DATABASE() AND table_name='set_akun_ralan' AND IS_NULLABLE='NO'
            ORDER BY ORDINAL_POSITION
            """);
        var columns = akunCols.Select(r => r.S("COLUMN_NAME")).ToArray();
        var values = columns.Select(c => c switch
        {
            "Suspen_Piutang_Tindakan_Ralan" => "SUS",
            "Tindakan_Ralan" => "TIN",
            "Suspen_Piutang_Laborat_Ralan" => "SUL",
            "Laborat_Ralan" => "LAB",
            "Registrasi_Ralan" => "REG",
            _ => "REG",
        }).Cast<object?>().ToArray();
        var listColumns = string.Join(',', columns.Select(c => $"`{c}`"));
        var placeholders = string.Join(',', columns.Select((_, i) => $"@p{i}"));
        await db.ExecAsync($"INSERT INTO set_akun_ralan({listColumns}) VALUES ({placeholders})", values);
        // Fixture suite berbagi database; perbarui baris akun yang mungkin sudah ada dari tes sebelumnya.
        await db.ExecAsync("UPDATE set_akun_ralan SET Registrasi_Ralan='REG',Suspen_Piutang_Tindakan_Ralan='SUS',Tindakan_Ralan='TIN'");
        await db.ExecAsync("UPDATE set_akun_ralan SET Suspen_Piutang_Laborat_Ralan='SUL',Laborat_Ralan='LAB'");

        async Task Kunjungan(string rawat) => await db.ExecAsync("""
            INSERT INTO reg_periksa(no_reg,no_rawat,tgl_registrasi,jam_reg,kd_dokter,no_rkm_medis,biaya_reg,stts,status_lanjut,kd_pj,status_bayar)
            VALUES ('001',@p0,'2026-01-01','07:00:00','DR','RMUJI',100,'Sudah','Ralan','PJ','Belum Bayar')
            """,rawat);
        await Kunjungan("PARSIAL001");
        await Kunjungan("PARSIAL002");
        await db.ExecAsync("INSERT INTO jns_perawatan(kd_jenis_prw,nm_perawatan) VALUES ('PS01','Tindakan Uji')");
        await db.ExecAsync("""
            INSERT INTO rawat_jl_dr(no_rawat,kd_jenis_prw,kd_dokter,tgl_perawatan,jam_rawat,material,bhp,tarif_tindakandr,biaya_rawat,stts_bayar)
            VALUES ('PARSIAL002','PS01','DR','2026-01-01','09:00:00',0,0,100,100,'Belum')
            """);

        var user = new AuthenticatedUser { UserId = "uji", Permissions = new HashSet<string> { "billing_ralan", "billing_parsial", "hapus_nota_salah" } };
        var service = new BillingParsialTransaksi(settings,user);
        var reg = new TindakanParsial("Registrasi","REG","","","reg|PARSIAL001",DateTime.Parse("2026-01-01"),
            TimeSpan.Parse("07:00:00"),"Registrasi poli",100,"Belum");

        var tanpaHak = new BillingParsialTransaksi(settings, new AuthenticatedUser { UserId = "uji", Permissions = new HashSet<string> { "billing_ralan" } });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => tanpaHak.BayarAsync("PARSIAL001", reg, "Tunai Uji"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => tanpaHak.PeriksaPembukaanRegistrasiAsync("PARSIAL001"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.BayarAsync("PARSIAL001", reg, "Tunai Uji"));
        var penjamin = await Assert.ThrowsAsync<InvalidOperationException>(() => service.PeriksaPembukaanRegistrasiAsync("PARSIAL001"));
        Assert.Contains("Penjamin", penjamin.Message);
        await db.ExecAsync("INSERT INTO set_input_parsial(kd_pj) VALUES ('PJ')");
        Assert.Null(await service.PeriksaPembukaanRegistrasiAsync("PARSIAL001"));

        await db.ExecAsync("""
            INSERT INTO piutang_pasien(no_rawat,tgl_piutang,no_rkm_medis,status,sisapiutang,tgltempo) VALUES
            ('UTANG-01','2025-01-01','RMUJI','Lunas',0,'2025-02-01'),
            ('UTANG-02','2025-02-01','RMUJI','Belum Lunas',100,'2025-03-01'),
            ('UTANG-03','2025-03-01','RMUJI','Belum Lunas',100,'2025-04-01'),
            ('UTANG-020','2024-01-01','RM-LAIN','Belum Lunas',100,'2024-02-01')
            """);
        Assert.Equal("UTANG-02", await service.PeriksaPembukaanRegistrasiAsync("PARSIAL001"));
        var penagih = new AuthenticatedUser { UserId = "uji", Permissions = new HashSet<string> { PiutangPasienService.Izin } };
        var piutang = new PiutangPasienService(settings, penagih);
        var baris = Assert.Single(await piutang.DaftarAsync("UTANG-02", belumLunas: true, noRawat: "UTANG-02"));
        Assert.Equal("UTANG-02", baris.NoRawat);
        await db.ExecAsync("INSERT INTO kamar_inap(no_rawat,kd_kamar,tgl_masuk,stts_pulang) VALUES ('PARSIAL001','UJI','2026-01-01','Sehat')");
        var ranap = await Assert.ThrowsAsync<InvalidOperationException>(() => service.PeriksaPembukaanRegistrasiAsync("PARSIAL001"));
        Assert.Contains("pernah masuk rawat inap", ranap.Message);
        await db.ExecAsync("DELETE FROM kamar_inap WHERE no_rawat='PARSIAL001'");

        // Kegagalan tulis billing harus membatalkan nota, penanda, jurnal, dan sidecar sekaligus.
        await db.ExecAsync("CREATE TRIGGER grm_uji_billing BEFORE INSERT ON billing FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='uji rollback'");
        await Assert.ThrowsAnyAsync<Exception>(() => service.BayarAsync("PARSIAL001",reg,"Tunai Uji"));
        await db.ExecAsync("DROP TRIGGER grm_uji_billing");
        Assert.Equal((0L,0L,0L,0L),(
            await db.CountAsync("SELECT COUNT(*) FROM nota_jalan WHERE no_rawat='PARSIAL001'"),
            await db.CountAsync("SELECT COUNT(*) FROM permintaan_registrasi WHERE no_rawat='PARSIAL001'"),
            await db.CountAsync("SELECT COUNT(*) FROM jurnal WHERE no_bukti='PARSIAL001'"),
            await db.CountAsync("SELECT COUNT(*) FROM grm_billing_parsial WHERE no_rawat='PARSIAL001'")));

        var notaReg = await service.BayarAsync("PARSIAL001",reg,"Tunai Uji");
        Assert.EndsWith("/PS0001",notaReg);
        Assert.Equal(("Sudah Bayar",1L,100m),(await db.StrAsync("SELECT status_bayar FROM reg_periksa WHERE no_rawat='PARSIAL001'"),
            await db.CountAsync("SELECT COUNT(*) FROM permintaan_registrasi WHERE no_rawat='PARSIAL001'"),
            Convert.ToDecimal(await db.ScalarAsync("SELECT jumlah_bayar FROM tagihan_sadewa WHERE no_nota='PARSIAL001'"))));
        var tanpaBatal = new BillingParsialTransaksi(settings, new AuthenticatedUser { UserId = "uji", Permissions = new HashSet<string> { "billing_ralan", "billing_parsial" } });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => tanpaBatal.BatalkanAsync("PARSIAL001", reg));
        await service.BatalkanAsync("PARSIAL001",reg);
        Assert.Equal(("Belum Bayar",0L,0L,0L),(await db.StrAsync("SELECT status_bayar FROM reg_periksa WHERE no_rawat='PARSIAL001'"),
            await db.CountAsync("SELECT COUNT(*) FROM nota_jalan WHERE no_rawat='PARSIAL001'"),
            await db.CountAsync("SELECT COUNT(*) FROM billing WHERE no_rawat='PARSIAL001'"),
            await db.CountAsync("SELECT COUNT(*) FROM permintaan_registrasi WHERE no_rawat='PARSIAL001'")));

        // Existing service suspense is reduced by exactly this payment and restored by cancellation.
        await db.BeginAsync();
        await JurnalPoster.PostAsync(db.Conn,db.Tx!,"PARSIAL002","TINDAKAN UJI",
            [new("SUS","Suspen Tindakan",100,0),new("TIN","Tindakan",0,100)]);
        await db.CommitAsync();
        var tindakan = new TindakanParsial("Dokter","PS01","DR","","dr|PS01|DR|2026-01-01|09:00:00",
            DateTime.Parse("2026-01-01"),TimeSpan.Parse("09:00:00"),"Tindakan Uji",100,"Belum");
        var notaTindakan = await service.BayarAsync("PARSIAL002",tindakan,"Tunai Uji");
        Assert.EndsWith("/PS0001",notaTindakan);
        Assert.Equal("Suspen",await db.StrAsync("SELECT stts_bayar FROM rawat_jl_dr WHERE no_rawat='PARSIAL002' AND kd_jenis_prw='PS01' AND kd_dokter='DR'"));
        var regKedua = reg with { SourceKey = "reg|PARSIAL002" };
        Assert.Equal(notaTindakan, await service.BayarAsync("PARSIAL002",regKedua,"Tunai Uji"));
        Assert.Equal(200m,Convert.ToDecimal(await db.ScalarAsync("SELECT jumlah_bayar FROM tagihan_sadewa WHERE no_nota='PARSIAL002'")));
        await service.BatalkanAsync("PARSIAL002",tindakan);
        Assert.Equal("Belum",await db.StrAsync("SELECT stts_bayar FROM rawat_jl_dr WHERE no_rawat='PARSIAL002' AND kd_jenis_prw='PS01' AND kd_dokter='DR'"));
        Assert.Equal(("Sudah Bayar",1L,100m),(
            await db.StrAsync("SELECT status_bayar FROM reg_periksa WHERE no_rawat='PARSIAL002'"),
            await db.CountAsync("SELECT COUNT(*) FROM nota_jalan WHERE no_rawat='PARSIAL002'"),
            Convert.ToDecimal(await db.ScalarAsync("SELECT jumlah_bayar FROM tagihan_sadewa WHERE no_nota='PARSIAL002'"))));
        Assert.Equal(100m,Convert.ToDecimal(await db.ScalarAsync("""
            SELECT COALESCE(SUM(d.debet-d.kredit),0) FROM jurnal j JOIN detailjurnal d ON d.no_jurnal=j.no_jurnal
            WHERE j.no_bukti='PARSIAL002' AND d.kd_rek='SUS'
            """)));
        Assert.Equal(100m,Convert.ToDecimal(await db.ScalarAsync("""
            SELECT COALESCE(SUM(d.debet-d.kredit),0) FROM jurnal j JOIN detailjurnal d ON d.no_jurnal=j.no_jurnal
            WHERE j.no_bukti='PARSIAL002' AND d.kd_rek='KAS'
            """)));
        await service.BatalkanAsync("PARSIAL002",regKedua);
        Assert.Equal(("Belum Bayar",0L,0L),(
            await db.StrAsync("SELECT status_bayar FROM reg_periksa WHERE no_rawat='PARSIAL002'"),
            await db.CountAsync("SELECT COUNT(*) FROM nota_jalan WHERE no_rawat='PARSIAL002'"),
            await db.CountAsync("SELECT COUNT(*) FROM billing WHERE no_rawat='PARSIAL002'")));

        // Dua kunjungan berbeda dapat memperoleh nomor /PS secara bersamaan tanpa bentrok.
        await Kunjungan("PARSIAL003");
        await Kunjungan("PARSIAL004");
        var nomor = await Task.WhenAll(
            service.BayarAsync("PARSIAL003", reg with { SourceKey = "reg|PARSIAL003" }, "Tunai Uji"),
            service.BayarAsync("PARSIAL004", reg with { SourceKey = "reg|PARSIAL004" }, "Tunai Uji"));
        Assert.NotEqual(nomor[0], nomor[1]);
        Assert.Equal(2L, await db.CountAsync("SELECT COUNT(*) FROM nota_jalan WHERE no_rawat IN ('PARSIAL003','PARSIAL004')"));

        await db.ExecAsync("""
            INSERT INTO jns_perawatan_lab(kd_jenis_prw,nm_perawatan,bagian_rs,bhp,tarif_perujuk,
                tarif_tindakan_dokter,tarif_tindakan_petugas,kso,menejemen,total_byr,kd_pj,status,kelas,kategori)
            VALUES ('PAUJI','PA Sintetis',40,10,5,20,10,5,10,100,'PJ','1','Rawat Jalan','PA')
            """);
        await db.ExecAsync("""
            INSERT INTO permintaan_labpa(noorder,no_rawat,tgl_permintaan,jam_permintaan,tgl_sampel,jam_sampel,
                tgl_hasil,jam_hasil,dokter_perujuk,status,informasi_tambahan,diagnosa_klinis)
            VALUES ('PAORDER001','PARSIAL003','2026-01-01','10:00:00','2026-01-01','10:00:00',
                '2026-01-01','10:00:00','DR','ralan','','')
            """);
        await db.ExecAsync("INSERT INTO permintaan_pemeriksaan_labpa(noorder,kd_jenis_prw,stts_bayar) VALUES ('PAORDER001','PAUJI','Belum')");
        var pa = new BillingParsialService(settings, user);
        var rincian = await pa.RincianLabPaAsync("PARSIAL003", "labpa|PAORDER001|PAUJI");
        Assert.Equal(100m, rincian.Total);
        Assert.Equal(40m, rincian.BagianRs);
        Assert.Equal(10m, rincian.Bhp);
        Assert.Contains(await pa.DaftarTindakanAsync("PARSIAL003"), r => r.SourceKey == "labpa|PAORDER001|PAUJI" && r.Biaya == 100m);
        await db.BeginAsync();
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, "PARSIAL003", "LAB PA UJI",
            [new("SUL", "Suspen PA", 100, 0), new("LAB", "Pendapatan PA", 0, 100)]);
        await db.CommitAsync();
        var paDipilih = (await pa.DaftarTindakanAsync("PARSIAL003"))
            .Single(r => r.SourceKey == "labpa|PAORDER001|PAUJI");
        // Simulasikan nota parsial lama yang memiliki billing dan penerimaan, tanpa korelasi pembayaran Gramedika.
        await db.ExecAsync("DELETE FROM grm_billing_parsial WHERE no_rawat='PARSIAL003'");
        await db.ExecAsync("UPDATE detail_nota_jalan SET besarppn=1 WHERE no_rawat='PARSIAL003'");
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.BayarAsync("PARSIAL003", paDipilih, "Tunai Uji"));
        await db.ExecAsync("UPDATE detail_nota_jalan SET besarppn=0 WHERE no_rawat='PARSIAL003'");
        Assert.Equal(nomor[0], await service.BayarAsync("PARSIAL003", paDipilih, "Tunai Uji"));
        Assert.Equal("Sudah", await db.StrAsync("SELECT stts_bayar FROM permintaan_pemeriksaan_labpa WHERE noorder='PAORDER001' AND kd_jenis_prw='PAUJI'"));
        Assert.Equal(200m, Convert.ToDecimal(await db.ScalarAsync("SELECT jumlah_bayar FROM tagihan_sadewa WHERE no_nota='PARSIAL003'")));
        await service.BatalkanAsync("PARSIAL003", paDipilih);
        Assert.Equal("Belum", await db.StrAsync("SELECT stts_bayar FROM permintaan_pemeriksaan_labpa WHERE noorder='PAORDER001' AND kd_jenis_prw='PAUJI'"));
        Assert.Equal(100m, Convert.ToDecimal(await db.ScalarAsync("SELECT jumlah_bayar FROM tagihan_sadewa WHERE no_nota='PARSIAL003'")));
        Assert.Equal(nomor[0], await db.StrAsync("SELECT no_nota FROM nota_jalan WHERE no_rawat='PARSIAL003'"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM permintaan_registrasi WHERE no_rawat='PARSIAL003'"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.BatalkanAsync("PARSIAL003", reg with { SourceKey = "reg|PARSIAL003" }));
    }
}
