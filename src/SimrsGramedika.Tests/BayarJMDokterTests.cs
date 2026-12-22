using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class BayarJMDokterTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_BAYAR_JM_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_bayar_jm_fixture.";
        }
    }

    [Fact]
    public async Task TanpaIzinDitolakSebelumKoneksi()
    {
        var repo = new BayarJMDokterRepository(new DatabaseSettings { Host = "127.0.0.1", Port = 1 });
        var u = new AuthenticatedUser();
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BelumDibayarAsync(u, "D1", "Semua", JmKomponen.Semua, null, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(u, DateTime.Today, "D1", "Kas", "x", [new JmKunci("RJDR", "R1", "T1", "2026-12-01", "08:00:00", 0)]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.RiwayatAsync(u, DateTime.Today, DateTime.Today, null));
    }

    [Fact]
    public void HitungKomponen_MembagiJenisKeDelapanKomponen()
    {
        var h = BayarJMDokterRepository.HitungKomponen([("Rawat Jalan Dr", 10), ("Rawat Jalan DrPr", 5), ("Rawat Inap Dr", 7), ("Laborat Ranap PJ Detail", 3),
            ("Radiologi Ralan Perujuk", 4), ("Operasi Ralan dr Anastesi", 100), ("Operasi Ranap Op1", 50), ("Laborat Ralan PJ", 2), ("Radiologi Ranap PJ", 6)]);
        Assert.Equal(15, h["rj"]); Assert.Equal(7, h["ri"]); Assert.Equal(2, h["labrj"]); Assert.Equal(3, h["labri"]);
        Assert.Equal(4, h["radrj"]); Assert.Equal(6, h["radri"]); Assert.Equal(100, h["oprj"]); Assert.Equal(50, h["opri"]);
        Assert.Throws<InvalidOperationException>(() => BayarJMDokterRepository.HitungKomponen([("Laborat Lainnya PJ", 1)]));
    }

    [FixtureFact]
    public async Task BayarJM_MembacaUlangNominalMencegahGandaDanMenjurnalPerKomponen()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_bayar_jm_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_BAYAR_JM_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT INTO dokter(kd_dokter,nm_dokter,status) VALUES('D1','dr. Satu','1'),('D2','dr. Dua','1')");
        await db.ExecAsync("INSERT INTO penjab(kd_pj,png_jawab,status) VALUES('A01','Umum','1'),('B01','Asuransi','1')");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES('RM1','Pasien Satu'),('RM2','Pasien Dua')");
        await db.ExecAsync("INSERT INTO reg_periksa(no_rawat,no_rkm_medis,kd_pj,status_bayar) VALUES('R1','RM1','A01','Sudah Bayar'),('R2','RM2','B01','Belum Bayar')");
        await db.ExecAsync("INSERT INTO jns_perawatan(kd_jenis_prw,nm_perawatan) VALUES('T1','Tindakan Ralan')");
        await db.ExecAsync("INSERT INTO jns_perawatan_inap(kd_jenis_prw,nm_perawatan) VALUES('I1','Tindakan Ranap')");
        await db.ExecAsync("INSERT INTO jns_perawatan_lab(kd_jenis_prw,nm_perawatan) VALUES('L1','Darah Lengkap')");
        await db.ExecAsync("INSERT INTO jns_perawatan_radiologi(kd_jenis_prw,nm_perawatan) VALUES('X1','Thorax')");
        await db.ExecAsync("INSERT INTO template_laboratorium(id_template,kd_jenis_prw,Pemeriksaan) VALUES(7,'L1','Hemoglobin')");
        await db.ExecAsync("INSERT INTO paket_operasi(kode_paket,nm_perawatan) VALUES('P1','Paket Kecil')");
        await db.ExecAsync("INSERT INTO rawat_jl_dr(no_rawat,kd_jenis_prw,kd_dokter,tgl_perawatan,jam_rawat,tarif_tindakandr) VALUES('R1','T1','D1','2026-12-01','08:00:00',1000)");
        await db.ExecAsync("INSERT INTO rawat_jl_drpr(no_rawat,kd_jenis_prw,kd_dokter,nip,tgl_perawatan,jam_rawat,tarif_tindakandr) VALUES('R1','T1','D1','P1','2026-12-01','08:30:00',500)");
        await db.ExecAsync("INSERT INTO rawat_inap_dr(no_rawat,kd_jenis_prw,kd_dokter,tgl_perawatan,jam_rawat,tarif_tindakandr) VALUES('R2','I1','D1','2026-12-02','09:00:00',2000)");
        await db.ExecAsync("INSERT INTO periksa_lab(no_rawat,kd_jenis_prw,tgl_periksa,jam,kd_dokter,dokter_perujuk,tarif_tindakan_dokter,tarif_perujuk,status) VALUES('R2','L1','2026-12-02','10:00:00','D1','D2',300,200,'Ranap')");
        await db.ExecAsync("INSERT INTO detail_periksa_lab(no_rawat,kd_jenis_prw,tgl_periksa,jam,id_template,bagian_dokter,bagian_perujuk) VALUES('R2','L1','2026-12-02','10:00:00',7,100,0)");
        await db.ExecAsync("INSERT INTO periksa_radiologi(no_rawat,kd_jenis_prw,tgl_periksa,jam,kd_dokter,dokter_perujuk,tarif_tindakan_dokter,tarif_perujuk,status) VALUES('R1','X1','2026-12-01','11:00:00','D1','','400',0,'Ralan')");
        await db.ExecAsync("INSERT INTO operasi(no_rawat,tgl_operasi,kode_paket,status,operator1,biayaoperator1,dokter_anestesi,biayadokter_anestesi) VALUES('R1','2026-12-01 09:30:00','P1','Ralan','D1',5000,'D2',4000)");
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES('RJ','Utang JM Ralan'),('RI','Utang JM Ranap'),('LRJ','Utang Lab Ralan'),('LRI','Utang Lab Ranap'),('XRJ','Utang Rad Ralan'),('XRI','Utang Rad Ranap'),('ORJ','Utang Op Ralan'),('ORI','Utang Op Ranap'),('KAS','Kas'),('MDR','Mandiri')");
        await db.ExecAsync("INSERT INTO akun_bayar_hutang(nama_bayar,kd_rek) VALUES('Kas Uji','KAS'),('Mandiri H2H','MDR')");
        await db.ExecAsync("INSERT INTO set_akun_mandiri(kd_rek,kd_rek_biaya,kode_rs,kode_mcm,no_rekening) VALUES('MDR','KAS','RS','MCM','1')");
        await db.ExecAsync("INSERT INTO set_akun_ralan(Utang_Jasa_Medik_Dokter_Tindakan_Ralan,Utang_Jasa_Medik_Dokter_Laborat_Ralan,Utang_Jasa_Medik_Dokter_Radiologi_Ralan,Utang_Jasa_Medik_Dokter_Operasi_Ralan) VALUES('RJ','LRJ','XRJ','ORJ')");
        await db.ExecAsync("INSERT INTO set_akun_ranap(Utang_Jasa_Medik_Dokter_Tindakan_Ranap,Utang_Jasa_Medik_Dokter_Laborat_Ranap,Utang_Jasa_Medik_Dokter_Radiologi_Ranap,Utang_Jasa_Medik_Dokter_Operasi_Ranap) VALUES('','','','')");
        var repo = new BayarJMDokterRepository(settings);
        var tgl = new DateTime(2026, 12, 10);
        var user = new AuthenticatedUser { UserId = "P1", Permissions = new HashSet<string> { "bayar_jm_dokter" } };
        async Task<long> NetAsync(string rek) => Convert.ToInt64(await db.ScalarAsync("SELECT COALESCE(SUM(debet)-SUM(kredit),0) FROM detailjurnal WHERE kd_rek=@p0", rek) ?? 0L);
        JmKunci Kunci(Row r) => new(r.S("kind"), r.S("no_rawat"), r.S("kode"), r.S("tgl"), r.S("jam"), (int)r.D("idt"));

        await Assert.ThrowsAsync<ArgumentException>(() => repo.BelumDibayarAsync(user, "", "Semua", JmKomponen.Semua, null, null));

        // Daftar belum dibayar dan filter.
        var d1 = await repo.BelumDibayarAsync(user, "D1", "Semua", JmKomponen.Semua, null, null);
        Assert.Equal(7, d1.Count);
        Assert.Equal(9300, d1.Sum(r => r.D("nominal")));
        Assert.Contains(d1, r => r.S("jenis") == "Laborat Ranap PJ Detail" && r.S("nama") == "Hemoglobin" && r.D("idt") == 7);
        Assert.Contains(d1, r => r.S("jenis") == "Operasi Ralan Op1" && r.S("nama") == "Paket Kecil(Operator 1)" && r.S("tgl") == "2026-12-01" && r.S("jam") == "09:30:00");
        Assert.Equal(2, (await repo.BelumDibayarAsync(user, "D1", "Semua", new(false, false, false, true, false), null, null)).Count);
        Assert.Equal(3, (await repo.BelumDibayarAsync(user, "D1", "Belum Terclosing Kasir", JmKomponen.Semua, null, null)).Count);
        Assert.Equal(4, (await repo.BelumDibayarAsync(user, "D1", "Sudah Bayar Non Piutang", JmKomponen.Semua, null, null)).Count);
        Assert.Equal(3, (await repo.BelumDibayarAsync(user, "D1", "Semua", JmKomponen.Semua, "B01", null)).Count);
        Assert.Single(await repo.BelumDibayarAsync(user, "D1", "Semua", JmKomponen.Semua, null, "Hemoglobin"));
        Assert.Equal(2, (await repo.BelumDibayarAsync(user, "D2", "Semua", JmKomponen.Semua, null, null)).Count);
        await db.ExecAsync("INSERT INTO piutang_pasien(no_rawat,tgl_piutang,status) VALUES('R1','2026-12-01','Belum Lunas')");
        Assert.Equal(4, (await repo.BelumDibayarAsync(user, "D1", "Piutang Belum Lunas", JmKomponen.Semua, null, null)).Count);
        Assert.Empty(await repo.BelumDibayarAsync(user, "D1", "Piutang Sudah Lunas", JmKomponen.Semua, null, null));
        Assert.Empty(await repo.BelumDibayarAsync(user, "D1", "Sudah Bayar Non Piutang", JmKomponen.Semua, null, null));

        // Validasi penyimpanan.
        var d2 = await repo.BelumDibayarAsync(user, "D2", "Semua", JmKomponen.Semua, null, null);
        var kunciD2 = d2.Select(Kunci).ToList();
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(user, tgl, "D2", "Kas Uji", " ", kunciD2));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(user, tgl, "D2", "Kas Uji", new string('x', 71), kunciD2));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(user, tgl, "D2", "Kas Uji", "x", []));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SimpanAsync(user, tgl, "TIDAK", "Kas Uji", "x", kunciD2));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(user, tgl, "D2", "Mandiri H2H", "x", kunciD2));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(user, tgl, "D2", "Tidak Ada", "x", kunciD2));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(user, tgl, "D2", "Kas Uji", "x", [kunciD2[0] with { Kode = "SALAH" }]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(user, tgl, "D1", "Kas Uji", "x", kunciD2));
        // Rekening Ranap belum diatur: jasa lab ranap perujuk tidak boleh dijurnal.
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(user, tgl, "D2", "Kas Uji", "x", kunciD2));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM bayar_jm_dokter"));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM jurnal"));

        await db.ExecAsync("UPDATE set_akun_ranap SET Utang_Jasa_Medik_Dokter_Tindakan_Ranap='RI',Utang_Jasa_Medik_Dokter_Laborat_Ranap='LRI',Utang_Jasa_Medik_Dokter_Radiologi_Ranap='XRI',Utang_Jasa_Medik_Dokter_Operasi_Ranap='ORI'");
        Assert.Equal("JMD20261210001", await repo.NomorBerikutnyaAsync(tgl));
        var no2 = await repo.SimpanAsync(user, tgl, "D2", "Kas Uji", "JM dr Dua", kunciD2);
        Assert.Equal("JMD20261210001", no2);
        var h2 = (await db.FirstAsync("SELECT * FROM bayar_jm_dokter WHERE no_bayar=@p0", no2))!;
        Assert.Equal(4200, h2.D("besar_bayar"));
        Assert.Equal(200, h2.D("labrawatinap"));
        Assert.Equal(4000, h2.D("operasiralan"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM bayar_periksa_lab_perujuk WHERE no_bayar=@p0 AND tarif_perujuk=200", no2));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM bayar_operasi_dokter_anestesi WHERE no_bayar=@p0 AND tgl_operasi='2026-12-01 09:30:00' AND biayadokter_anestesi=4000", no2));
        Assert.Equal(4000, await NetAsync("ORJ"));
        Assert.Equal(200, await NetAsync("LRI"));
        Assert.Equal(-4200, await NetAsync("KAS"));
        Assert.Empty(await repo.BelumDibayarAsync(user, "D2", "Semua", JmKomponen.Semua, null, null));
        // Jasa yang sama tidak bisa dibayar dua kali.
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(user, tgl, "D2", "Kas Uji", "dobel", kunciD2));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM bayar_jm_dokter"));

        // D1 membayar semuanya, nomor berikutnya di tanggal yang sama.
        var kunciD1 = d1.Select(Kunci).ToList();
        var no1 = await repo.SimpanAsync(user, tgl, "D1", "Kas Uji", "JM dr Satu", kunciD1);
        Assert.Equal("JMD20261210002", no1);
        var h1 = (await db.FirstAsync("SELECT * FROM bayar_jm_dokter WHERE no_bayar=@p0", no1))!;
        Assert.Equal(9300, h1.D("besar_bayar"));
        Assert.Equal(1500, h1.D("rawatjalan")); Assert.Equal(2000, h1.D("rawatinap"));
        Assert.Equal(400, h1.D("labrawatinap")); Assert.Equal(0, h1.D("labrawatjalan"));
        Assert.Equal(400, h1.D("radrawatjalan")); Assert.Equal(5000, h1.D("operasiralan"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM bayar_detail_periksa_lab WHERE no_bayar=@p0 AND id_template=7 AND bagian_dokter=100", no1));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM bayar_rawat_jl_drpr WHERE no_bayar=@p0 AND jam_rawat='08:30:00'", no1));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM bayar_operasi_operator1 WHERE no_bayar=@p0", no1));
        Assert.Equal(1500, await NetAsync("RJ")); Assert.Equal(2000, await NetAsync("RI")); Assert.Equal(600, await NetAsync("LRI"));
        Assert.Equal(400, await NetAsync("XRJ")); Assert.Equal(9000, await NetAsync("ORJ"));
        Assert.Equal(-13500, await NetAsync("KAS"));
        Assert.Empty(await repo.BelumDibayarAsync(user, "D1", "Semua", JmKomponen.Semua, null, null));
        Assert.Equal(2, (await repo.RiwayatAsync(user, tgl, tgl, null)).Count);
        Assert.Single(await repo.RiwayatAsync(user, tgl, tgl, "dr. Dua"));

        // Batal: jurnal dibalik dan jasa kembali bisa dibayar.
        await repo.BatalAsync(user, no1);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.BatalAsync(user, no1));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM bayar_rawat_jl_drpr WHERE no_bayar=@p0", no1));
        Assert.Equal(0, await NetAsync("RI"));
        Assert.NotEmpty(await repo.BelumDibayarAsync(user, "D1", "Semua", JmKomponen.Semua, null, null));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM (SELECT no_jurnal FROM detailjurnal GROUP BY no_jurnal HAVING SUM(debet)<>SUM(kredit)) x"));
    }
}
