using System.Globalization;
using System.Text.RegularExpressions;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.RekamMedis;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.Tests;

public sealed class FormKlinisTests
{
    [Fact]
    public void GeriatriMemakaiPilihanAwalRiwayatImunSepertiJava()
    {
        var form = Assert.IsType<FormKlinis>(FormKlinisKatalog.Cari("btnPenilaianTambahanGeriatri"));
        var riwayat = form.Isian.Where(i => i.Kolom.StartsWith("riwayat_immuno_", StringComparison.Ordinal)).ToArray();
        Assert.Equal(11, riwayat.Length);
        Assert.All(riwayat, i => Assert.Equal("Tidak", i.Awal));
        Assert.True(form.SatuPerKunjungan);
        Assert.False(form.Batas48Jam || form.IkutKunciTanggal || form.CekWaktuRegistrasi);
    }

    [Fact]
    public void KeperawatanGeriatriMenghitungBmiGiziDanFrailty()
    {
        var form = FormKeperawatanGeriatri.PenilaianAwal;
        var isi = form.Isian.ToDictionary(i => i.Kolom, i => i.Pilihan?.FirstOrDefault() ?? "");
        isi["bb"] = "60";
        isi["tb"] = "160";
        isi["sg1"] = "Ya, 6-10 Kg";
        isi["sg2"] = "Ya";
        isi["fraily_phenotype_berat_badan"] = "Ya";
        isi["fraily_phenotype_aktifitas_fisik"] = "Sangat Terbatas";
        isi["fraily_phenotype_kelelahan"] = "3 - 7 Hari";
        isi["fraily_phenotype_kekuatan"] = "Melemah > 20 %";
        isi["fraily_phenotype_waktu_berjalan"] = "Melambat";

        form.Hitung!(isi);

        Assert.Equal("23.4", isi["bmi"]);
        Assert.Equal("2", isi["nilai1"]);
        Assert.Equal("1", isi["nilai2"]);
        Assert.Equal("3", isi["total_hasil"]);
        Assert.Equal("1", isi["fraily_phenotype_berat_badan_nilai"]);
        Assert.Equal("1", isi["fraily_phenotype_aktifitas_fisik_nilai"]);
        Assert.Equal("1", isi["fraily_phenotype_kelelahan_nilai"]);
        Assert.Equal("1", isi["fraily_phenotype_kekuatan_nilai"]);
        Assert.Equal("1", isi["fraily_phenotype_waktu_berjalan_nilai"]);
        Assert.Equal("5", isi["fraily_phenotype_nilai_total"]);
        Assert.Equal("Sangat Lemah", isi["fraily_phenotype_status"]);
    }

    [Theory]
    [InlineData(1, 3, 1, 2, 1, "0", "42-49")]
    [InlineData(1, 2, 1, 1, 1, "2", "42-49")]
    [InlineData(0, 3, 0, 2, 1, "3", "59-60")]
    [InlineData(1, 0, 1, 2, 1, "4", "64-67")]
    [InlineData(1, 0, 0, 2, 1, "5", "77-79")]
    [InlineData(1, 0, 1, 0, 1, "6", "88-89")]
    [InlineData(0, 0, 0, 2, 1, "7", "93")]
    [InlineData(0, 0, 0, 2, 0, "8", "95-99")]
    [InlineData(0, 0, 0, 0, 0, "10", "95-99")]
    public void AdmisiTolacMenghitungSkorDanPeluangSepertiKhanza(int usia, int riwayat, int indikasi,
        int pendataran, int pembukaan, string total, string peluang)
    {
        var form = Assert.IsType<FormKlinis>(FormKlinisKatalog.Cari("btnAdmisiSkoringTOLAC"));
        var pilihan = new[] { usia, riwayat, indikasi, pendataran, pembukaan };
        var isi = form.Isian.Where(i => i.Kolom.StartsWith("pilihan_", StringComparison.Ordinal))
            .Select((i, index) => (i.Kolom, Nilai: i.Pilihan![pilihan[index]]))
            .ToDictionary(i => i.Kolom, i => i.Nilai);
        isi["total_skor"] = "99";
        isi["peluang_vbac"] = "0";
        form.Hitung!(isi);

        Assert.Equal(total, isi["total_skor"]);
        Assert.Equal(peluang, isi["peluang_vbac"]);
    }

    [Theory]
    [InlineData(0, 0, "6", "Interpretasi : Tanpa Dehidrasi")]
    [InlineData(1, 0, "7", "Interpretasi : Dehidrasi Ringan-Sedang")]
    [InlineData(1, 1, "12", "Interpretasi : Dehidrasi Ringan-Sedang")]
    [InlineData(2, 1, "13", "Interpretasi : Dehidrasi Berat")]
    [InlineData(2, 2, "18", "Interpretasi : Dehidrasi Berat")]
    public void PengkajianDehidrasiMenghitungSkalaDanInterpretasiSepertiKhanza(int indeksPertama, int indeksLain,
        string total, string hasil)
    {
        var form = Assert.IsType<FormKlinis>(FormKlinisKatalog.Cari("btnPenilaianDerajatDehidrasi"));
        Assert.True(form.DaftarLengkap);
        Assert.Equal(14, form.Isian.Length);
        var isi = form.Isian.ToDictionary(i => i.Kolom, i => i.Pilihan is null ? "" :
            i.Pilihan[i.Kolom == "penilaian1" ? indeksPertama : indeksLain]);

        form.Hitung!(isi);
        var usul = form.Usul!(isi);

        Assert.Equal(total, isi["penilaian_totalnilai"]);
        Assert.Equal(hasil, usul["hasil_penilaian"]);
        Assert.False(form.Isian.Single(i => i.Kolom == "hasil_penilaian").Otomatis);
        for (var i = 1; i <= 6; i++)
            Assert.Equal(((i == 1 ? indeksPertama : indeksLain) + 1).ToString(), isi[$"penilaian_nilai{i}"]);
    }

    [Theory]
    [InlineData("Gagal TOLAC - SC Ulang", "", "Hidup", "3000", "8", "9", "Indikasi")]
    [InlineData("VBAC Berhasil", "", "Hidup", "", "8", "9", "wajib diisi")]
    [InlineData("VBAC Berhasil", "", "Hidup", "3000", "", "9", "wajib diisi")]
    [InlineData("VBAC Berhasil", "", "Hidup", "3000", "8", "", "wajib diisi")]
    [InlineData("VBAC Berhasil", "", "Hidup", "3000", "8", "11", "0 dan 10")]
    [InlineData("VBAC Berhasil", "", "Hidup", "3kg", "8", "9", "angka")]
    [InlineData("VBAC Berhasil", "", "Hidup", "3000", "0", "10", null)]
    [InlineData("Gagal TOLAC - SC Ulang", "Catatan uji", "Lahir Mati", "", "", "", null)]
    public void ResumeTolacMemvalidasiHasilPersalinan(string cara, string indikasi, string luaran,
        string berat, string apgarSatu, string apgarLima, string? pesan)
    {
        var form = Assert.IsType<FormKlinis>(FormKlinisKatalog.Cari("btnHasilPersalinanTOLAC"));
        var isi = form.Isian.ToDictionary(i => i.Kolom, _ => "");
        isi["cara_persalinan"] = cara;
        isi["indikasi_gagal"] = indikasi;
        isi["luaran_perinatal"] = luaran;
        isi["bb_lahir_gram"] = berat;
        isi["apgar_1"] = apgarSatu;
        isi["apgar_5"] = apgarLima;

        var hasil = form.Periksa!(isi);
        if (pesan is null) Assert.Null(hasil);
        else Assert.Contains(pesan, hasil);
    }

    [Fact]
    public void PengkajianPaskaOperasiMengikutiAturanKhanza()
    {
        var form = Assert.IsType<FormKlinis>(FormKlinisKatalog.Cari("btnCatatanPengkajianPaskaOperasi"));
        Assert.Equal(("catatan_pengkajian_paska_operasi", "catatan_pengkajian_paska_operasi", PemilikForm.Dokter),
            (form.Tabel, form.Izin, form.Pemilik));
        Assert.True(form.Batas48Jam && form.IkutKunciTanggal && form.CekWaktuRegistrasi);
        Assert.Equal("rawat_paska_operasi", Assert.Single(form.Isian.Where(i => i.Wajib)).Kolom);
        Assert.Equal(9, form.Isian.Length);
    }
    [Fact]
    public void CatatanMppMengikutiStrukturDanHakKhanza()
    {
        var form = Assert.IsType<FormKlinis>(FormKlinisKatalog.Cari("btnSkriningMPPFormB"));
        Assert.Equal(("mpp_evaluasi_catatan", "mpp_skrining", PemilikForm.Pegawai, "nip", "tgl_implementasi"),
            (form.Tabel, form.Izin, form.Pemilik, form.KolomPemilik, form.KolomTanggal));
        Assert.False(form.SatuPerKunjungan || form.Batas48Jam || form.CekWaktuRegistrasi || form.IkutKunciTanggal);
        Assert.Equal(new[] { "masalah", "tinjut", "evaluasi" }, form.Isian.Where(i => i.Wajib).Select(i => i.Kolom));
    }
    [Fact]
    public void KonselingFarmasiMengikutiIsianDanAturanKhanza()
    {
        var form = Assert.IsType<FormKlinis>(FormKlinisKatalog.Cari("btnKonselingFarmasi"));
        Assert.Equal(("konseling_farmasi", "konseling_farmasi", PemilikForm.Petugas),
            (form.Tabel, form.Izin, form.Pemilik));
        Assert.True(form.SatuPerKunjungan && form.Batas48Jam && form.CekWaktuRegistrasi && form.IkutKunciTanggal);
        Assert.Equal(new[] { "diagnosa", "obat_pemakaian", "keluhan", "tindak_lanjut" },
            form.Isian.Where(i => i.Wajib).Select(i => i.Kolom));
        var pernah = form.Isian.Single(i => i.Kolom == "pernah_datang");
        Assert.Equal(new[] { "Ya", "Tidak" }, pernah.Pilihan);
        Assert.Equal("Tidak", pernah.Awal);
    }

    [Fact]
    public void PenilaianPasienTerminalMengikutiIsianDanAturanKhanza()
    {
        var form = Assert.IsType<FormKlinis>(FormKlinisKatalog.Cari("btnPenilaianPasienTerminal"));
        Assert.Equal(("penilaian_pasien_terminal", "penilaian_pasien_terminal", PemilikForm.Petugas),
            (form.Tabel, form.Izin, form.Pemilik));
        Assert.True(form.SatuPerKunjungan);
        Assert.False(form.Batas48Jam || form.CekWaktuRegistrasi || form.IkutKunciTanggal);
        Assert.Equal(new[] { "diagnosa", "rps", "rpd", "td", "nadi", "suhu", "spo2", "skala_nyeri", "kebutuhan_spiritual_pasien" },
            form.Isian.Where(i => i.Wajib).Select(i => i.Kolom));
        Assert.Equal(new[] { "Sedang", "Jelek", "Sangat Jelek" }, form.Isian.Single(i => i.Kolom == "keadaan_umum").Pilihan);
        Assert.Equal("10", form.Isian.Single(i => i.Kolom == "skala_nyeri").Pilihan![^1]);
    }

    [Fact]
    public void UjiFungsiKfrMengikutiIsianDanAturanKhanza()
    {
        var form = Assert.IsType<FormKlinis>(FormKlinisKatalog.Cari("btnUjiFungsiKFR"));
        Assert.Equal(("uji_fungsi_kfr", "uji_fungsi_kfr", PemilikForm.Dokter),
            (form.Tabel, form.Izin, form.Pemilik));
        Assert.True(form.SatuPerKunjungan);
        Assert.False(form.Batas48Jam || form.CekWaktuRegistrasi || form.IkutKunciTanggal);
        Assert.Equal(new[] { "diagnosis_fungsional", "diagnosis_medis", "hasil_didapat", "kesimpulan", "rekomedasi" },
            form.Isian.Where(i => i.Wajib).Select(i => i.Kolom));
        Assert.Equal(new[] { 50, 50, 100, 100, 100 }, form.Isian.Select(i => i.Maks));
    }

    [Fact]
    public void TerapiOkupasiMengikutiAturanKhanza()
    {
        var form = Assert.IsType<FormKlinis>(FormKlinisKatalog.Cari("btnPenatalaksanaanTerapiOkupasi"));
        Assert.Equal(("penatalaksanaan_terapi_okupasi", "penatalaksanaan_terapi_okupasi", PemilikForm.Petugas),
            (form.Tabel, form.Izin, form.Pemilik));
        Assert.True(form.SatuPerKunjungan && form.Batas48Jam && form.CekWaktuRegistrasi && form.IkutKunciTanggal);
        Assert.Equal(new[] { "keluhan_utama", "anamnesa_general", "tanda_vital", "pemeriksaan_okupasi_terapi", "diagnosa_terapi_okupasi", "rencana_intervensi" },
            form.Isian.Where(i => i.Wajib).Select(i => i.Kolom));
        Assert.Equal(new[] { "Pediatri", "Dewasa", "Geriatri", "Psikososial", "-" }, form.Isian.Single(i => i.Kolom == "spesialisasi").Pilihan);
    }

    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_FORMKLINIS_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_formklinis_fixture.";
        }
    }

    [FixtureFact]
    public async Task RincianIgdMempertahankanIdIntegrasiDanMenerapkanPerubahan()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", User = "root", Database = "simrs_formklinis_fixture",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_FORMKLINIS_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION FOREIGN_KEY_CHECKS=0,sql_mode=''");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien,jk,tgl_lahir) VALUES ('IGDUJI','Pasien Uji','P','1990-01-02')");
        await db.ExecAsync("INSERT INTO reg_periksa(no_rawat,no_rkm_medis,tgl_registrasi,jam_reg,umurdaftar,sttsumur) VALUES ('IGDUJI1','IGDUJI',CURRENT_DATE,'00:00:00',36,'Th')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES ('PIGDUJI','Perawat Uji')");
        await db.ExecAsync("INSERT INTO master_masalah_keperawatan_igd(kode_masalah,nama_masalah) VALUES ('I01','Masalah satu'),('I02','Masalah dua'),('I03','Masalah tiga')");
        await db.ExecAsync("INSERT INTO master_rencana_keperawatan_igd(kode_masalah,kode_rencana,rencana_keperawatan) VALUES ('I01','J01','Rencana satu'),('I02','J02','Rencana dua'),('I03','J03','Rencana tiga')");

        var form = FormKeperawatanIgd.PenilaianAwal;
        var service = new FormKlinisService(settings, new AuthenticatedUser { UserId = "PIGDUJI", Permissions = new HashSet<string> { form.Izin } }, form, "IGDUJI1");
        var sekarang = (DateTime)(await db.ScalarAsync("SELECT NOW()"))!;
        sekarang = sekarang.AddTicks(-(sekarang.Ticks % TimeSpan.TicksPerSecond));
        var isi = form.Isian.Where(i => !i.Otomatis).ToDictionary(i => i.Kolom,
            i => i.Pilihan?.FirstOrDefault() ?? (i.Wajib ? "uji" : ""));
        const string masalah = "penilaian_awal_keperawatan_igd_masalah", rencana = "penilaian_awal_keperawatan_ralan_rencana_igd";
        var awal = new Dictionary<string, IReadOnlyCollection<string>> { [masalah] = ["I01", "I02"], [rencana] = ["J01", "J02"] };
        await service.SimpanAsync(sekarang, "PIGDUJI", isi, kodeRincian: awal);
        await db.ExecAsync($"UPDATE {masalah} SET id_condition_masalah='condition-sintetis' WHERE no_rawat='IGDUJI1' AND kode_masalah='I01'");
        await db.ExecAsync($"UPDATE {rencana} SET id_careplan_rencana='careplan-sintetis' WHERE no_rawat='IGDUJI1' AND kode_rencana='J01'");
        await db.ExecAsync("UPDATE penilaian_awal_keperawatan_igd SET id_composition='composition-sintetis' WHERE no_rawat='IGDUJI1'");

        var catatan = Assert.Single((await service.MuatAsync()).Catatan);
        var baru = new Dictionary<string, IReadOnlyCollection<string>> { [masalah] = ["I01", "I03"], [rencana] = ["J01", "J03"] };
        await service.UbahAsync(catatan, sekarang, "PIGDUJI", isi, kodeRincian: baru);
        Assert.Equal("condition-sintetis", await db.StrAsync($"SELECT id_condition_masalah FROM {masalah} WHERE no_rawat='IGDUJI1' AND kode_masalah='I01'"));
        Assert.Equal("careplan-sintetis", await db.StrAsync($"SELECT id_careplan_rencana FROM {rencana} WHERE no_rawat='IGDUJI1' AND kode_rencana='J01'"));
        Assert.Equal("composition-sintetis", await db.StrAsync("SELECT id_composition FROM penilaian_awal_keperawatan_igd WHERE no_rawat='IGDUJI1'"));
        Assert.Equal(0L, await db.CountAsync($"SELECT COUNT(*) FROM {masalah} WHERE no_rawat='IGDUJI1' AND kode_masalah='I02'"));
        Assert.Equal(0L, await db.CountAsync($"SELECT COUNT(*) FROM {rencana} WHERE no_rawat='IGDUJI1' AND kode_rencana='J02'"));
        Assert.Equal("-", await db.StrAsync($"SELECT id_condition_masalah FROM {masalah} WHERE no_rawat='IGDUJI1' AND kode_masalah='I03'"));
        Assert.Equal("-", await db.StrAsync($"SELECT id_careplan_rencana FROM {rencana} WHERE no_rawat='IGDUJI1' AND kode_rencana='J03'"));
    }

    [FixtureFact]
    public async Task KeperawatanGeriatriSimpanUbahHapusDanCetakDenganRincian()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", User = "root", Database = "simrs_formklinis_fixture",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_FORMKLINIS_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION FOREIGN_KEY_CHECKS=0,sql_mode=''");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien,jk,tgl_lahir) VALUES ('RG','Pasien Geriatri Uji','P','1940-01-02')");
        await db.ExecAsync("INSERT INTO reg_periksa(no_rawat,no_rkm_medis,tgl_registrasi,jam_reg,umurdaftar,sttsumur) VALUES ('RG1','RG',CURRENT_DATE,'00:00:00',86,'Th')");
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES ('PG1','Perawat Geriatri Uji')");
        await db.ExecAsync("INSERT INTO master_masalah_keperawatan_geriatri(kode_masalah,nama_masalah) VALUES ('M01','Gangguan mobilitas sintetis')");
        await db.ExecAsync("INSERT INTO master_rencana_keperawatan_geriatri(kode_masalah,kode_rencana,rencana_keperawatan) VALUES ('M01','R01','Latihan mobilisasi bertahap')");

        var form = FormKeperawatanGeriatri.PenilaianAwal;
        var service = new FormKlinisService(settings, new AuthenticatedUser { UserId = "PG1", Permissions = new HashSet<string> { form.Izin } }, form, "RG1");
        var sekarang = (DateTime)(await db.ScalarAsync("SELECT NOW()"))!;
        sekarang = sekarang.AddTicks(-(sekarang.Ticks % TimeSpan.TicksPerSecond));
        var isi = form.Isian.Where(i => !i.Otomatis).ToDictionary(i => i.Kolom,
            i => i.Pilihan?.FirstOrDefault() ?? (i.Wajib ? "Keluhan sintetis" : ""));
        isi["keluhan_utama"] = "Kesulitan berjalan";
        isi["rpd"] = "Hipertensi";
        isi["rpo"] = "Obat rutin sintetis";
        isi["bb"] = "60";
        isi["tb"] = "160";
        isi["fraily_phenotype_berat_badan"] = "Ya";
        var rincian = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["penilaian_awal_keperawatan_ralan_masalah_geriatri"] = ["M01"],
            ["penilaian_awal_keperawatan_ralan_rencana_geriatri"] = ["R01"],
        };

        await service.SimpanAsync(sekarang, "PG1", isi, kodeRincian: rincian);
        var catatan = Assert.Single((await service.MuatAsync()).Catatan);
        Assert.Equal("M01", Assert.Single(catatan.KodeRincian["penilaian_awal_keperawatan_ralan_masalah_geriatri"]));
        Assert.Equal("R01", Assert.Single(catatan.KodeRincian["penilaian_awal_keperawatan_ralan_rencana_geriatri"]));
        Assert.Equal("23.4", catatan.Isi["bmi"]);
        var pdf = FormKlinisReport.GeneratePdf(form, await service.CetakAsync(catatan), new KopInstansi("RS UJI", "Jalan Uji", "000", "", null));
        Assert.True(new FileInfo(pdf).Length > 1000);
        File.Delete(pdf);

        isi["ket_psiko"] = "Catatan perubahan sintetis";
        await service.UbahAsync(catatan, sekarang.AddMinutes(1), "PG1", isi, kodeRincian: rincian);
        var diubah = Assert.Single((await service.MuatAsync()).Catatan);
        Assert.Equal("Catatan perubahan sintetis", diubah.Isi["ket_psiko"]);
        Assert.Single(diubah.KodeRincian["penilaian_awal_keperawatan_ralan_masalah_geriatri"]);
        Assert.Single(diubah.KodeRincian["penilaian_awal_keperawatan_ralan_rencana_geriatri"]);
        await service.HapusAsync(diubah);
        Assert.Empty((await service.MuatAsync()).Catatan);
        Assert.Equal(0L, Convert.ToInt64(await db.ScalarAsync("SELECT COUNT(*) FROM penilaian_awal_keperawatan_ralan_masalah_geriatri WHERE no_rawat='RG1'")));
        Assert.Equal(0L, Convert.ToInt64(await db.ScalarAsync("SELECT COUNT(*) FROM penilaian_awal_keperawatan_ralan_rencana_geriatri WHERE no_rawat='RG1'")));
    }

    [Fact]
    public void SkorSkriningGiziMengikutiPilihan()
    {
        var isi = new Dictionary<string, string>
        {
            ["parameter_imt"] = "IMT < 18,5/z score < -2",
            ["parameter_bb"] = "BB Hilang 5 - 10 %",
            ["parameter_penyakit"] = "Tidak ada asupan nutrisi > 5 hari",
        };
        FormKlinisKatalog.SkriningGizi.Hitung!(isi);
        Assert.Equal(("2", "1", "2", "5"), (isi["skor_imt"], isi["skor_bb"], isi["skor_penyakit"], isi["skor_total"]));
        Assert.StartsWith("Beresiko tinggi", isi["parameter_total"]);

        isi["parameter_imt"] = "IMT > 20/z score > 2";
        isi["parameter_penyakit"] = "Ada asupan nutrisi > 5 hari";
        FormKlinisKatalog.SkriningGizi.Hitung!(isi);
        Assert.Equal("1", isi["skor_total"]);
        Assert.StartsWith("Beresiko menengah", isi["parameter_total"]);
    }

    [Theory]
    [InlineData(0, "Risiko Rendah")]
    [InlineData(1, "Risiko Sedang")]   // riwayat jatuh 25
    [InlineData(3, "Risiko Tinggi")]   // 25 + 15 + 30
    public void SkorMorseMenjumlahkanSkala(int jumlahSkalaBerisiko, string tingkat)
    {
        var form = FormKlinisKatalog.RisikoJatuhDewasa;
        var pilihan = form.Isian.Where(i => i.Pilihan is not null).ToArray();
        var isi = pilihan.Select((i, n) => (i.Kolom, Nilai: n < jumlahSkalaBerisiko ? i.Pilihan![^1] : i.Pilihan![0]))
            .ToDictionary(x => x.Kolom, x => x.Nilai);
        form.Hitung!(isi);
        var harapan = new[] { 25, 15, 30, 20, 20, 15 }.Take(jumlahSkalaBerisiko).Sum();
        Assert.Equal(harapan.ToString(), isi["penilaian_jatuhmorse_totalnilai"]);
        Assert.Contains(tingkat, form.Keterangan!(isi));
    }

    [Fact]
    public void KeseimbanganCairanDihitungDanDibatasiLebarKolom()
    {
        var form = FormKlinisKatalog.Cari("btnCatatanKeseimbanganCairan")!;
        var isi = new Dictionary<string, string>
        {
            ["infus"] = "500", ["tranfusi"] = "0", ["minum"] = "200", ["urine"] = "400", ["drain"] = "25",
            ["ngt"] = "0", ["iwl"] = "12.5",
        };
        form.Hitung!(isi);
        Assert.Equal("262.5", isi["keseimbangan"]);
        Assert.Contains("4 karakter", form.Periksa!(isi));
        isi["iwl"] = "";
        isi["minum"] = "x";
        form.Hitung!(isi);
        Assert.Equal("", isi["keseimbangan"]);
        Assert.Contains("Minum", form.Periksa!(isi));
        isi["minum"] = "0";
        isi["iwl"] = "125";
        form.Hitung!(isi);
        Assert.Equal("-50", isi["keseimbangan"]);
        Assert.Null(form.Periksa!(isi));
    }

    /// <summary>Skor tiap lembar peringatan dini pada catatan baru nol, lalu naik bersama tanda bahayanya.</summary>
    [Theory]
    [InlineData("btnPemantauanPEWSDewasa", "parameter_kesadaran", "Unrespon", "7", "Resusitasi")]
    [InlineData("btnPemantauanPEWSDewasa", "parameter_saturasi_oksigen", "<= 92", "3", "Assement segera oleh perawat senior")]
    [InlineData("btnPemantauanPEWSAnak", "parameter_perespirasi", "Stridor / O2 7-8 Lpm", "3", "Monitoring 1 sampai 2 jam")]
    [InlineData("btnPemantauanEWSNeonatus", "parameter1", "<= 29", "2", "Petugas : Perawat Jaga, Monitoring : Per 2 jam")]
    [InlineData("btnPemantauanMEOWS", "parameter_ketuban", "Busuk", "2", "Assessment segera oleh Bidan respon")]
    public void SkorPeringatanDiniMengikutiPilihan(string tile, string kolom, string pilihan, string total, string tindakLanjut)
    {
        var form = FormKlinisKatalog.Cari(tile)!;
        var isi = form.Isian.Where(i => i.Pilihan is not null).ToDictionary(i => i.Kolom, i => i.Awal ?? i.Pilihan![0]);
        form.Hitung!(isi);
        Assert.Equal("0", isi["skor_total"]);
        Assert.Contains("7 jam", isi["parameter_total"]);

        isi[kolom] = pilihan;
        form.Hitung!(isi);
        Assert.Equal(total, isi["skor_total"]);
        Assert.StartsWith(tindakLanjut, isi["parameter_total"]);
    }

    /// <summary>Seperti Khanza, skor warna kulit neonatus disimpan tetapi tidak dijumlahkan; layar mengingatkannya.</summary>
    [Fact]
    public void WarnaKulitNeonatusTidakIkutTotalTetapiDiingatkan()
    {
        var form = FormKlinisKatalog.Cari("btnPemantauanEWSNeonatus")!;
        var isi = form.Isian.Where(i => i.Pilihan is not null).ToDictionary(i => i.Kolom, i => i.Awal ?? i.Pilihan![0]);
        form.Hitung!(isi);
        Assert.DoesNotContain("Perhatian", form.Keterangan!(isi));
        isi["parameter8"] = "Pucat";
        form.Hitung!(isi);
        Assert.Equal(("2", "0"), (isi["skor8"], isi["skor_total"]));
        Assert.Contains("Warna Kulit bernilai 2 dan tidak ikut total", form.Keterangan!(isi));
    }

    /// <summary>Menu klinis Rawat Jalan yang menunjuk formulir harus memakai hak formulirnya, kalau tidak tombolnya mati.</summary>
    [Fact]
    public void MenuKlinisDanPencarianMembukaFormulir()
    {
        var terhubung = SimrsGramedika.UI.Modules.RawatJalan.MenuKlinisRalanCatalog.Items
            .Select(i => (Item: i, Form: FormKlinisKatalog.Cari(i.ReportKey))).Where(x => x.Form is not null).ToList();
        foreach (var (item, form) in terhubung) Assert.Equal((item.Id, form!.Izin), (item.Id, item.Permission));
        foreach (var tile in new[] { "btnCatatanObservasiCHBP", "btnCatatanCekGDS", "btnCatatanKeseimbanganCairan", "btnMonitoringTOLAC",
                     "btnMonitoringReaksiTranfusi", "btnSkriningCURB65", "btnPenilaianRisikoJatuhAnak", "btnPemantauanPEWSDewasa",
                     "btnPemantauanPEWSAnak", "btnPemantauanEWSNeonatus", "btnPemantauanMEOWS" })
            Assert.Contains(terhubung, x => x.Form!.Tile == tile);

        var admin = new AuthenticatedUser { IsAdminUtama = true };
        Assert.Equal(FormKlinisKatalog.Semua.Count, PilihFormulir.Cari(admin, "").Count);
        Assert.Equal("btnCatatanObservasiRanapKebidanan", Assert.Single(PilihFormulir.Cari(admin, "kebidanan observasi rawat")).Tile);
        var terbatas = new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string> { "catatan_cek_gds" } };
        Assert.Equal("btnCatatanCekGDS", Assert.Single(PilihFormulir.Cari(terbatas, "")).Tile);
        Assert.True(PilihFormulir.Ada(terbatas));
        Assert.False(PilihFormulir.Ada(new AuthenticatedUser { UserId = "u" }));
    }

    [Fact]
    public void FormulirBayiMemakaiIzinKhanza()
    {
        var form = FormKlinisKatalog.Cari("btnPenilaianAwalRalanBayi")!;
        var akun = new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string> { "penilaian_awal_keperawatan_anak" } };
        Assert.Equal("penilaian_awal_keperawatan_anak", form.Izin);
        Assert.True(LegacyTilePermissions.CanSeeTile(akun, form.Tile));
        Assert.Contains(PilihFormulir.Cari(akun, ""), f => f.Tile == form.Tile);
    }

    [Fact]
    public void BmiMcuYangTidakMuatDitolak()
    {
        var form = FormKlinisKatalog.Cari("btnPenilaianMCU")!;
        var isi = new Dictionary<string, string> { ["bb"] = "160", ["tb"] = "1", ["lingkar_pinggang"] = "80", [FormKlinis.KunciJk] = "L" };
        form.Hitung!(isi);
        Assert.Equal("", isi["bmi"]);
        Assert.NotNull(form.Periksa!(isi));
    }

    /// <summary>Tile formulir harus punya daftar Menu M yang membawa No. Rawat dan permission tile yang sama.</summary>
    [Fact]
    public void KeperawatanRanapUmumMenghitungMorseSydneyDanGizi()
    {
        var form = FormKlinisKatalog.Cari("btnPenilaianAwalKeperawatanRanap")!;
        Assert.Equal("nip1", form.KolomPemilik);
        var isi = new Dictionary<string, string>
        {
            ["penilaian_jatuhmorse_skala1"] = "Ya", ["penilaian_jatuhmorse_skala3"] = "Berpegangan Pada Perabot", ["penilaian_jatuhmorse_skala5"] = "Lemah",
            ["penilaian_jatuhsydney_skala1"] = "Ya", ["penilaian_jatuhsydney_skala4"] = "Ya", ["penilaian_jatuhsydney_skala11"] = "Ya",
            ["skrining_gizi1"] = "Ya 11-15 kg", ["skrining_gizi2"] = "Ya",
        };
        form.Hitung!(isi);
        Assert.Equal("65", isi["penilaian_jatuhmorse_totalnilai"]);
        Assert.Equal("8", isi["penilaian_jatuhsydney_totalnilai"]);
        Assert.Equal("3", isi["nilai_gizi1"]);
        Assert.Equal("4", isi["nilai_total_gizi"]);
        Assert.Contains("Risiko Tinggi", form.Keterangan!(isi));
        Assert.Contains("Risiko Sedang (> 4)", form.Keterangan!(isi));
    }

    [Fact]
    public void KeperawatanRanapBayiAnakMenghitungHumptyGiziDanNyeri()
    {
        var form = FormKlinisKatalog.Cari("btnPenilaianAwalKeperawatanRanapBayiAnak")!;
        var isi = new Dictionary<string, string>
        {
            ["penilaian_humptydumpty_skala1"] = "0 - 3 Tahun", ["penilaian_humptydumpty_skala2"] = "Perempuan",
            ["penilaian_humptydumpty_skala3"] = "Diagnosa Lain", ["penilaian_humptydumpty_skala4"] = "Mengetahui Kemampuan Diri",
            ["skrining_gizi1"] = "Ya", ["skrining_gizi3"] = "Ya",
            ["nyeri_wajah"] = "Sering menggetarkan dagu dan mengatupkan rahang", ["nyeri_kaki"] = "Tidak tenang/tegang",
        };
        form.Hitung!(isi);
        Assert.Equal("4", isi["penilaian_humptydumpty_nilai1"]);
        Assert.Equal("1", isi["penilaian_humptydumpty_nilai2"]);
        Assert.Equal("1", isi["penilaian_humptydumpty_nilai3"]);
        Assert.Equal("1", isi["penilaian_humptydumpty_nilai4"]);
        Assert.Equal("2", isi["total_nilai"]);
        Assert.Equal("3", isi["nyeri_nilai_total"]);
    }

    [Fact]
    public void KeperawatanRanapNeonatusMenghitungHumptyGiziDanNips()
    {
        var form = FormKlinisKatalog.Cari("btnPenilaianAwalKeperawatanRanapNeonatus")!;
        var isi = new Dictionary<string, string>
        {
            ["penilaian_humptydumpty_skala1"] = "0 - 3 Tahun", ["penilaian_humptydumpty_skala2"] = "Laki-laki",
            ["nilai_gizi1"] = "1", ["nilai_gizi2"] = "1", ["nilai_gizi3"] = "0",
            ["skala_nips1"] = "Meringis / Otot Wajah Tegang / Alis Berkerut (Ekspresi Wajah Negatif)",
            ["skala_nips2"] = "Menangis Keras / Melengking Terus Menerus / Menangis Tanpa Suara Bila Bayi Intubasi",
        };
        form.Hitung!(isi);
        Assert.Equal("6", isi["penilaian_humptydumpty_totalnilai"]);
        Assert.Equal("Risiko Rendah 7 - 11", isi["penilaian_humptydumpty_hasil"]);
        Assert.Equal("2", isi["totalgizi"]);
        Assert.Equal("3", isi["skala_nips_total"]);
        Assert.Equal("3-4 : Nyeri Sedang", isi["skala_nips_keterangan"]);
        Assert.Contains("Ahli Gizi", form.Keterangan!(isi));
    }

    [Fact]
    public void KeperawatanKebidananMenghitungBmiDanTotalGizi()
    {
        var form = FormKlinisKatalog.Cari("btnPenilaianAwalKeperawatanKebidanan")!;
        var isi = new Dictionary<string, string> { ["bb"] = "60", ["tb"] = "150", ["nilai1"] = "3", ["nilai2"] = "1" };
        form.Hitung!(isi);
        Assert.Equal("26.7", isi["bmi"]);
        Assert.Equal("4", isi["total_hasil"]);
    }

    [Fact]
    public void KeperawatanKebidananRanapMenghitungJatuhDanGizi()
    {
        var form = FormKlinisKatalog.Cari("btnPenilaianAwalKeperawatanKebidananRanap")!;
        var isi = new Dictionary<string, string>
        {
            ["penilaian_jatuh_skala1"] = "Ya", ["penilaian_jatuh_skala3"] = "Tongkat/Alat Penopang", ["penilaian_jatuh_skala5"] = "Terganggu",
            ["skrining_gizi1"] = "Ya 6-10 kg", ["skrining_gizi2"] = "Ya",
        };
        form.Hitung!(isi);
        Assert.Equal("60", isi["penilaian_jatuh_totalnilai"]);
        Assert.Equal("3", isi["nilai_total_gizi"]);
        Assert.Contains("Risiko Tinggi", form.Keterangan!(isi));
    }

    [Fact]
    public void KeperawatanRalanPsikiatriMenghitungBmiDanTotalGizi()
    {
        var form = FormKlinisKatalog.Cari("btnPenilaianAwalKeperawatanRalanPsikiatri")!;
        var isi = new Dictionary<string, string> { ["bb"] = "70", ["tb"] = "170", ["nilai1"] = "2", ["nilai2"] = "1" };
        form.Hitung!(isi);
        Assert.Equal("24.2", isi["bmi"]);
        Assert.Equal("3", isi["total_hasil"]);
    }

    [Fact]
    public void MedisRanapNeonatusMenghitungDownScore()
    {
        var form = FormKlinisKatalog.Cari("btnPenilaianAwalMedisRanapNeonatus")!;
        var isi = new Dictionary<string, string> { ["frekuensi_napas"] = "> 80", ["retraksi"] = "Retraksi Ringan", ["grunting"] = "Dapat Didengar Dengan Stetoskop" };
        form.Hitung!(isi);
        Assert.Equal("2", isi["nilai_frekuensi_napas"]);
        Assert.Equal("4", isi["total_down_score"]);
    }

    [Fact]
    public void BayiBaruLahirMenjumlahkanApgarHanyaBilaLengkap()
    {
        var form = FormKlinisKatalog.Cari("btnPenilaianBayiBaruLahir")!;
        var isi = new Dictionary<string, string>
        {
            ["f1"] = "2", ["u1"] = "1", ["t1"] = "1", ["r1"] = "2", ["w1"] = "1",
            ["f5"] = "2", ["u5"] = "2", ["t5"] = "2", ["r5"] = "2",
        };
        form.Hitung!(isi);
        Assert.Equal("7", isi["n1"]);
        Assert.Equal("", isi["n5"]);
        Assert.Equal("", isi["n10"]);
    }

    [Fact]
    public void SetiapFormulirTerhubungKeDaftarDanHakTile()
    {
        Assert.Equal(FormKlinisKatalog.Semua.Count, FormKlinisKatalog.Semua.Select(f => f.Tile).Distinct().Count());
        Assert.Equal(FormKlinisKatalog.Semua.Count - 1, FormKlinisKatalog.Semua.Select(f => f.Tabel).Distinct().Count());
        Assert.Equal(FormKlinisKatalog.Cari("btnSkriningInstrumenACRS")!.Tabel,
            FormKlinisKatalog.Cari("btnSkriningInstrumenMentalEmosional")!.Tabel);
        var merokok = Assert.IsType<FormKlinis>(FormKlinisKatalog.Cari("btnSkriningMerokokUsiaSekolah"));
        Assert.Equal("skrining_perilaku_merokok_sekolah_remaja", merokok.Tabel);
        Assert.NotNull(merokok.Isian.Single(i => i.Kolom == "kd_sekolah").LookupSql);
        foreach (var form in FormKlinisKatalog.Semua)
        {
            Assert.True(SimrsGramedika.Data.Master.MenuMSpecs.Reports.TryGetValue(form.Tile, out var daftar), form.Tile);
            Assert.Contains("no_rawat", daftar!.Sql);
            var akun = new AuthenticatedUser { UserId = "u", Permissions = new HashSet<string> { form.Izin } };
            Assert.True(LegacyTilePermissions.CanSeeTile(akun, form.Tile), form.Tile);
        }
    }

    /// <summary>Definisi formulir harus sama dengan DDL Khanza: kolom lengkap, pilihan sama dengan enum, panjang muat.</summary>
    [Fact]
    public void DefinisiCocokDenganSkemaKhanza()
    {
        var skema = Skema();

        foreach (var form in FormKlinisKatalog.Semua)
        {
            var ddl = Regex.Match(skema, $@"CREATE TABLE `{form.Tabel}` \((.*?)\) ENGINE", RegexOptions.Singleline).Groups[1].Value;
            var kolom = Kolom(skema, form.Tabel);
            string[] kunci = ["no_rawat", form.KolomTanggal, form.KolomPemilik, .. form.KolomJam is { } jam ? new[] { jam } : []];
            if (form.NilaiSaatTambah is { } awal)
            {
                kunci = [.. kunci, awal.Kolom];
                var (tipe, rinci) = kolom[awal.Kolom];
                Assert.Equal("enum", tipe);
                Assert.Contains(awal.Nilai, Enum(rinci));
            }
            foreach (var integrasi in form.KolomIntegrasi)
                Assert.Matches($@"`{Regex.Escape(integrasi)}`\s+varchar\(\d+\)\s+DEFAULT\s+''", ddl);
            var semuaKolomForm = kunci.Concat(form.Isian.Select(i => i.Kolom)).Concat(form.KolomIntegrasi).ToArray();
            var diForm = semuaKolomForm.ToHashSet();
            Assert.Equal(semuaKolomForm.Length, diForm.Count);
            // Penampung ID bridging SATUSEHAT (bawaan kosong) diisi layanan bridging, bukan formulir.
            var kurang = kolom.Keys.Except(diForm)
                .Where(k => !Regex.IsMatch(ddl, $@"`{k}`\s+varchar\(\d+\)\s+DEFAULT\s+''") || !Regex.IsMatch(k, "^id_[a-z]+_"))
                .Where(k => k is not ("id_composition" or "id_nutritionorder")).Order().ToArray();
            var berlebih = diForm.Except(kolom.Keys).Order().ToArray();
            Assert.True(kurang.Length == 0 && berlebih.Length == 0,
                $"{form.Tabel}: kolom belum ditangani [{string.Join(", ", kurang)}]; kolom tidak ada [{string.Join(", ", berlebih)}]");
            Assert.Equal(form.KolomJam is null && !form.TanggalSaja ? "datetime" : "date", kolom[form.KolomTanggal].Tipe);
            var utama = Regex.Match(ddl, @"PRIMARY KEY \(([^)]*)\)").Groups[1].Value.Replace("`", "").Split(',');
            Assert.Equal(form.SatuPerKunjungan, utama.Length == 1);

            foreach (var isian in form.Isian)
            {
                var (tipe, rinci) = kolom[isian.Kolom];
                Assert.Equal(tipe == "date", isian.Tanggal);
                if (tipe == "enum")
                {
                    // Khanza terbaru menambah ejaan tanpa spasi di depan; ejaan lama tetap ada di skema tetapi tidak ditawarkan.
                    var semuaEnum = Enum(rinci).ToList();
                    var enumDb = semuaEnum.Where(v => !(v.StartsWith(' ') && semuaEnum.Contains(v.Trim()))).ToList();
                    // Layar Java kriteria keluar isolasi tidak menawarkan "Tidak Berlaku" walau kolomnya menerima.
                    if (isian.Pilihan is { } pilihan)
                    {
                        if (form.Tabel == "checklist_kriteria_keluar_isolasi") Assert.Subset(enumDb.ToHashSet(), pilihan.ToHashSet());
                        else Assert.Equal(enumDb.ToHashSet(), pilihan.ToHashSet());
                        if (isian.Awal is not null) Assert.Contains(isian.Awal, pilihan);
                    }
                    else Assert.True(isian.Otomatis, $"{form.Tabel}.{isian.Kolom} harus memiliki pilihan enum");
                }
                else if (tipe == "varchar" && isian.Pilihan is { } pilihan)
                {
                    // Beberapa JComboBox Java (mis. Status Nutrisi) disimpan sebagai teks, bukan enum.
                    Assert.All(pilihan, nilai => Assert.True(nilai.Length <= int.Parse(rinci), $"{form.Tabel}.{isian.Kolom}: {nilai}"));
                    if (isian.Awal is not null) Assert.Contains(isian.Awal, pilihan);
                }
                else if (tipe == "tinyint" && isian.Pilihan is { } angka)
                {
                    Assert.All(angka, nilai => Assert.True(sbyte.TryParse(nilai, out _), $"{form.Tabel}.{isian.Kolom}: {nilai}"));
                    if (isian.Awal is not null) Assert.Contains(isian.Awal, angka);
                }
                else if (isian.Otomatis && isian.Pilihan is { } otomatis) Assert.NotEmpty(otomatis);
                else Assert.Null(isian.Pilihan);
                if (tipe == "varchar" && !isian.Otomatis && isian.Pilihan is null) Assert.InRange(isian.Maks, 1, int.Parse(rinci));
            }
        }
    }

    /// <summary>
    /// Isian acak: hasil hitungan dan saran harus muat di kolomnya, yaitu salah satu pilihan enum atau teks selebar kolom.
    /// </summary>
    [Fact]
    public void HasilHitunganDanSaranMuatDiKolomKhanza()
    {
        var skema = Skema();
        var acak = new Random(1);
        string[] angka = ["", "1", "7.9", "8", "10.9", "11", "11.9", "12", "45", "80", "90", "120", "140", "160", "180", "250", "x"];
        foreach (var form in FormKlinisKatalog.Semua.Where(f => f.Hitung is not null || f.Usul is not null))
        {
            var kolom = Kolom(skema, form.Tabel);
            for (var kali = 0; kali < 400; kali++)
            {
                var isi = form.Isian.Where(i => !i.Otomatis).ToDictionary(i => i.Kolom,
                    i => i.Pilihan is { } p ? p[acak.Next(p.Length)] : angka[acak.Next(angka.Length)]);
                isi[FormKlinis.KunciJk] = kali % 2 == 0 ? "L" : "P";
                isi[FormKlinis.KunciUmur] = acak.Next(0, 99).ToString();
                isi[FormKlinis.KunciSatuanUmur] = kali % 5 == 0 ? "Bl" : "Th";
                isi.TryAdd("usia", "");
                foreach (var otomatis in form.Isian.Where(i => i.Otomatis)) isi.TryAdd(otomatis.Kolom, "");
                form.Hitung?.Invoke(isi);
                // Isian yang ditolak aturan formulir tidak pernah sampai ke tabel.
                if (form.Periksa?.Invoke(isi) is not null) continue;
                var saran = form.Usul?.Invoke(isi) ?? [];
                var hasil = form.Isian.Where(i => i.Otomatis && isi.ContainsKey(i.Kolom)).Select(i => (i.Kolom, Nilai: isi[i.Kolom]))
                    .Concat(saran.Select(s => (Kolom: s.Key, Nilai: s.Value)));
                foreach (var (nama, nilai) in hasil)
                {
                    if (nilai.Length == 0) continue;
                    var (tipe, rinci) = kolom[nama];
                    if (tipe == "enum") Assert.True(Enum(rinci).Contains(nilai), $"{form.Tabel}.{nama} = {nilai}");
                    else if (tipe == "varchar") Assert.True(nilai.Length <= int.Parse(rinci), $"{form.Tabel}.{nama} = {nilai}");
                    else if (tipe == "tinyint") Assert.True(sbyte.TryParse(nilai, out _), $"{form.Tabel}.{nama} = {nilai}");
                }
            }
        }
    }

    private static string Skema()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "docs", "audit", "schema_sik.sql"))) folder = folder.Parent;
        Assert.NotNull(folder);
        return File.ReadAllText(Path.Combine(folder.FullName, "docs", "audit", "schema_sik.sql"));
    }

    private static Dictionary<string, (string Tipe, string Rinci)> Kolom(string skema, string tabel)
    {
        var ddl = Regex.Match(skema, $@"CREATE TABLE `{tabel}` \((.*?)\) ENGINE", RegexOptions.Singleline).Groups[1].Value;
        return Regex.Matches(ddl, @"^\s*`(\w+)` (\w+)(?:\((.*)\))?[ ,]", RegexOptions.Multiline)
            .ToDictionary(m => m.Groups[1].Value, m => (m.Groups[2].Value, m.Groups[3].Value));
    }

    private static string[] Enum(string rinci) => [.. Regex.Matches(rinci, "'([^']*)'").Select(m => m.Groups[1].Value)];

    private static Dictionary<string, string> Hitungan(FormKlinis form, Dictionary<string, string> isi)
    {
        var salinan = new Dictionary<string, string>(isi) { [FormKlinis.KunciJk] = "P", [FormKlinis.KunciUmur] = "36", [FormKlinis.KunciSatuanUmur] = "Th" };
        salinan.TryAdd("usia", "");
        foreach (var otomatis in form.Isian.Where(i => i.Otomatis)) salinan.TryAdd(otomatis.Kolom, "");
        form.Hitung?.Invoke(salinan);
        return salinan;
    }

    [FixtureFact]
    public async Task SimpanUbahHapusMengikutiAturanPemilikDanWaktu()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", User = "root", Database = "simrs_formklinis_fixture",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_FORMKLINIS_FIXTURE_PORT")!) };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION FOREIGN_KEY_CHECKS=0,sql_mode=''");
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien,jk,tgl_lahir) VALUES ('RM','Pasien Uji','P','1990-01-02')");
        await db.ExecAsync("""
            INSERT INTO reg_periksa(no_rawat,no_rkm_medis,tgl_registrasi,jam_reg,umurdaftar,sttsumur)
            VALUES ('R1','RM',CURRENT_DATE - INTERVAL 5 DAY,'08:00:00',36,'Th')
            """);
        await db.ExecAsync("INSERT INTO petugas(nip,nama) VALUES ('P1','Petugas Satu'),('P2','Petugas Dua')");
        await db.ExecAsync("INSERT INTO dokter(kd_dokter,nm_dokter) VALUES ('D1','Dokter Satu'),('D2','Dokter Bedah Uji')");
        await db.ExecAsync("INSERT INTO penyakit(kd_penyakit,nm_penyakit,status,validcode,accpdx,asterisk,im) VALUES ('DX1','Diagnosis Uji','Tidak Menular','1','Y','0','0')");
        await db.ExecAsync("INSERT INTO pegawai(nik,nama) VALUES ('P1','Pegawai Satu'),('P2','Pegawai Dua')");
        await db.ExecAsync("INSERT INTO master_sekolah(kd_sekolah,nm_sekolah) VALUES ('S1','Sekolah Uji')");

        var sekarang = (DateTime)(await db.ScalarAsync("SELECT NOW()"))!;
        sekarang = sekarang.AddTicks(-(sekarang.Ticks % TimeSpan.TicksPerSecond));
        var izin = FormKlinisKatalog.Semua.Select(f => f.Izin).ToHashSet();
        var petugas = new AuthenticatedUser { UserId = "P1", Permissions = izin };
        var lain = new AuthenticatedUser { UserId = "P2", Permissions = izin };
        var dokter = new AuthenticatedUser { UserId = "D1", Permissions = izin };
        var admin = new AuthenticatedUser { IsAdminUtama = true };
        var tanpaHak = new AuthenticatedUser { UserId = "P1" };
        var kop = new KopInstansi("RS UJI", "Jalan Uji", "000", "", null) { Kota = "Kota Uji" };

        foreach (var form in FormKlinisKatalog.Semua.Where(f => f.KolomPemilikKedua is null))
        {
            var akun = form.Pemilik == PemilikForm.Dokter ? dokter : petugas;
            var bukan = form.Pemilik == PemilikForm.Dokter ? petugas : dokter;
            FormKlinisService Layanan(AuthenticatedUser u) => new(settings, u, form, "R1");
            var service = Layanan(akun);
            static (string Kode, string Nama) PilihanUji(IsianKlinis i) => i.Kolom switch
            {
                "nip" => ("P1", "Petugas Satu"),
                "kd_penyakit" => ("DX1", "Diagnosis Uji"),
                _ when i.LookupSql?.Contains("FROM dokter", StringComparison.OrdinalIgnoreCase) == true => ("D1", "Dokter Satu"),
                _ when i.LookupSql?.Contains("FROM petugas", StringComparison.OrdinalIgnoreCase) == true => ("P1", "Petugas Satu"),
                _ => ("S1", "Sekolah Uji"),
            };
            foreach (var lookup in form.Isian.Where(i => i.LookupSql is not null))
            {
                var pilihan = await service.LookupAsync(lookup.LookupSql!);
                Assert.Contains(PilihanUji(lookup), pilihan);
            }
            // Nilai antropometri wajar agar hitungan IMT masuk rentang valid dan muat di kolom.
            var isi = form.Isian.Where(i => !i.Otomatis).ToDictionary(i => i.Kolom,
                i => i.TanggalJam ? sekarang.AddMinutes(1).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) :
                    i.Tanggal ? "2026-01-15" : i.LookupSql is not null ? PilihanUji(i).Kode :
                    i.Pilihan?[^1] ?? (i.Kolom == "antropometri_tb" ? "150" : i.Kolom == "antropometri_bb" ? "50" :
                        i.Kolom == "tinggi_badan" ? "100" : i.Maks > 0 || i.Wajib ? "1" : ""));
            if (form.Tabel == "penilaian_mcu") { isi["tb"] = "170"; isi["bb"] = "70"; }
            if (form.Periksa is not null)
                Assert.Null(form.Periksa(Hitungan(form, isi)));

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Layanan(tanpaHak).MuatAsync());
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Layanan(tanpaHak).SimpanAsync(sekarang, "P1", isi));
            // Akun yang bukan petugas/dokter sesuai formulir ditolak.
            await Assert.ThrowsAsync<InvalidOperationException>(() => Layanan(bukan).SimpanAsync(sekarang, akun.UserId, isi));
            foreach (var wajib in form.Isian.Where(i => i.Wajib && !i.Otomatis))
                await Assert.ThrowsAsync<ArgumentException>(() => service.SimpanAsync(sekarang, "", new Dictionary<string, string>(isi) { [wajib.Kolom] = "  " }));
            if (form.Isian.FirstOrDefault(i => i is { Maks: > 0, Otomatis: false }) is { } panjang)
                await Assert.ThrowsAsync<ArgumentException>(() => service.SimpanAsync(sekarang, "",
                    new Dictionary<string, string>(isi) { [panjang.Kolom] = new string('x', panjang.Maks + 1) }));
            if (form.Isian.FirstOrDefault(i => i.Pilihan is not null) is { } pilih)
                await Assert.ThrowsAsync<ArgumentException>(() => service.SimpanAsync(sekarang, "",
                    new Dictionary<string, string>(isi) { [pilih.Kolom] = "Di luar daftar" }));
            if (form.Isian.FirstOrDefault(i => i.Tanggal) is { } tanggal)
                await Assert.ThrowsAsync<ArgumentException>(() => service.SimpanAsync(sekarang, "",
                    new Dictionary<string, string>(isi) { [tanggal.Kolom] = "2026-02-30" }));
            var sebelumRegistrasi = sekarang.AddDays(-6);
            if (form.CekWaktuRegistrasi)
                await Assert.ThrowsAsync<InvalidOperationException>(() => service.SimpanAsync(sebelumRegistrasi, "", isi));
            Assert.Empty((await service.MuatAsync()).Catatan);

            // Pemilik yang dikirim akun biasa diabaikan: selalu akun yang login.
            await service.SimpanAsync(sekarang, "P2", isi);
            var (kunjungan, daftar) = await service.MuatAsync();
            var catatan = Assert.Single(daftar);
            if (form.Tile == "btnCatatanADIMEGizi")
            {
                await service.SimpanAsync(sekarang.AddSeconds(-1), "", isi);
                var dua = (await service.MuatAsync()).Catatan;
                Assert.Equal(2, dua.Count);
                await service.HapusAsync(dua.Single(c => c.Waktu != sekarang));
            }
            if (form.Tile == "btnLaporanTindakan")
            {
                var laporanTindakan = MenuMSpecs.Reports[form.Tile];
                var baris = Assert.Single(await new ReportRepository(settings).RunForVisitAsync(laporanTindakan, "R1", "Petugas Satu"));
                Assert.Equal("Dokter Satu", baris["nm_dokter"]);
                Assert.Equal("Petugas Satu", baris["nama_petugas"]);
                Assert.Equal(isi["uraian"], baris["uraian"]);
                await service.SimpanAsync(sekarang.AddSeconds(-1), "", isi);
                var dua = (await service.MuatAsync()).Catatan;
                Assert.Equal(2, dua.Count);
                await service.HapusAsync(dua.Single(c => c.Waktu != sekarang));
            }
            DateTime Tercatat(DateTime t) => form.TanggalSaja ? t.Date : t;
            Assert.Equal(("Pasien Uji", akun.UserId, Tercatat(sekarang)), (kunjungan.Pasien, catatan.Pemilik, catatan.Waktu));
            foreach (var (kolom, nilai) in isi)
            {
                var tersimpan = catatan.Isi[kolom];
                if (decimal.TryParse(nilai, NumberStyles.Number, CultureInfo.InvariantCulture, out var harap) &&
                    decimal.TryParse(tersimpan, NumberStyles.Number, CultureInfo.InvariantCulture, out var ada))
                    Assert.Equal(harap, ada);
                else Assert.Equal(nilai, tersimpan);
            }
            if (form.Hitung is not null)
                foreach (var auto in form.Isian.Where(i => i.Otomatis)) Assert.NotEqual("", catatan.Isi[auto.Kolom]);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.SimpanAsync(sekarang, "", isi));

            // Bukan pemilik ditolak, termasuk bila ia berhak atas menunya.
            // Formulir tanpa isian teks diubah lewat pilihan pertamanya.
            var kolomUbah = form.Isian.FirstOrDefault(i => i is { Otomatis: false, Pilihan: null, LookupSql: null }) ?? form.Isian.First(i => !i.Otomatis);
            var nilaiBaru = kolomUbah.TanggalJam
                ? sekarang.AddMinutes(2).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                : kolomUbah.Pilihan?[0] ?? "2";
            var baru = new Dictionary<string, string>(isi) { [kolomUbah.Kolom] = nilaiBaru };
            await Assert.ThrowsAsync<InvalidOperationException>(() => Layanan(lain).UbahAsync(catatan, sekarang, "", baru));
            await Assert.ThrowsAsync<InvalidOperationException>(() => Layanan(lain).HapusAsync(catatan));
            if (form.Tile == "btnLayananKedokteranFisikRehabilitasi")
            {
                var kamera = new KameraKfrService(settings, dokter);
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new KameraKfrService(settings, tanpaHak).KirimAsync("R1"));
                await Assert.ThrowsAsync<InvalidOperationException>(() => kamera.KirimAsync("R0"));
                await db.ExecAsync("INSERT INTO antrilayanankedokteranfisikrehabilitasi (no_rawat) VALUES ('R0')");
                await db.ExecAsync("INSERT INTO bukti_layanan_kedokteran_fisik_rehabilitasi (no_rawat,photo) VALUES ('R1','uji.jpg')");
                Assert.True(await kamera.AdaBuktiAsync("R1"));
                await kamera.KirimAsync("R1");
                await kamera.KirimAsync("R1");
                Assert.Equal("R1", await db.ScalarAsync("SELECT no_rawat FROM antrilayanankedokteranfisikrehabilitasi"));
                Assert.Equal(1L, await db.ScalarAsync("SELECT COUNT(*) FROM antrilayanankedokteranfisikrehabilitasi"));
                Assert.Equal("R1", await kamera.KunjunganAntreanAsync());
                Assert.True(await kamera.AdaBuktiAsync("R1"));
                Assert.Null(await kamera.BacaFotoAsync("R1"));
                byte[] fotoUji = [1, 2, 3];
                await kamera.SimpanFotoAsync("R1", fotoUji, ganti: false);
                Assert.Equal(fotoUji, await kamera.BacaFotoAsync("R1"));
                await Assert.ThrowsAsync<InvalidOperationException>(() => kamera.SimpanFotoAsync("R1", [4], ganti: false));
                await kamera.SimpanFotoAsync("R1", [4], ganti: true);
                Assert.Equal(new byte[] { 4 }, await kamera.BacaFotoAsync("R1"));
                Assert.Equal("Belum Selesai", await db.ScalarAsync(
                    "SELECT status_program FROM layanan_kedokteran_fisik_rehabilitasi WHERE no_rawat='R1'"));
                await db.ExecAsync("UPDATE layanan_kedokteran_fisik_rehabilitasi SET status_program='Sudah Selesai' WHERE no_rawat='R1'");
            }
            await service.UbahAsync(catatan, sekarang.AddMinutes(-1), "", baru);
            var diubah = Assert.Single((await service.MuatAsync()).Catatan);
            if (form.Tile == "btnLayananKedokteranFisikRehabilitasi")
            {
                var barisKfr = Assert.Single(await new ReportRepository(settings)
                    .RunForVisitAsync(MenuMSpecs.Reports[form.Tile], "R1", "Dokter Satu"));
                Assert.Equal("Sudah Selesai", barisKfr.S("status_program"));
            }
            Assert.Equal((nilaiBaru, form.SatuPerKunjungan ? diubah.Waktu : Tercatat(sekarang.AddMinutes(-1))), (diubah.Isi[kolomUbah.Kolom], diubah.Waktu));
            // Data lama dari layar yang belum dimuat ulang tidak menimpa perubahan terbaru.
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.UbahAsync(catatan, sekarang, "", isi));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.HapusAsync(catatan));

            var cetak = await service.CetakAsync(diubah);
            Assert.Equal(akun.UserId, cetak.IdPemilik);
            var pdf = FormKlinisReport.GeneratePdf(form, cetak, kop);
            Assert.True(new FileInfo(pdf).Length > 1000);
            File.Delete(pdf);
            var laporan = MenuMSpecs.Reports[form.Tile];
            if (laporan.PdfDetailPerBaris)
            {
                var repo = new ReportRepository(settings);
                var hari = diubah.Waktu.Date;
                var pencarian = form.Pemilik switch
                {
                    PemilikForm.Dokter => "Dokter Satu",
                    PemilikForm.Pegawai => "Pegawai Satu",
                    _ => "Petugas Satu",
                };
                var baris = await repo.RunAsync(laporan, pencarian, hari, hari, hari.Year);
                Assert.True(baris.Count == 1, $"Failed report for {form.Tile}: laporan mengembalikan {baris.Count} baris, seharusnya satu.");
                var data = baris[0];
                Assert.Equal("R1", data.S("no_rawat"));
                if (form.Isian.Any(i => i.Kolom == "kd_dokter")) Assert.Equal("D1", data.S("kd_dokter"));
                if (form.Pemilik == PemilikForm.Dokter) Assert.Equal("Dokter Satu", data.S("nm_dokter"));
                else if (form.Pemilik == PemilikForm.Pegawai) Assert.Equal("Pegawai Satu", data.S("nama_pemeriksa"));
                else Assert.Equal("Petugas Satu", data.S("nama_petugas"));
                Assert.Equal(new DateTime(1990, 1, 2), data.Dt("tgl_lahir"));
                foreach (var field in form.Isian) Assert.Equal(diubah.Isi[field.Kolom], data.S(field.Kolom));
                Assert.Empty(await repo.RunAsync(laporan, pencarian, hari.AddDays(1), hari.AddDays(1), hari.Year));
                Assert.Empty(await repo.RunForVisitAsync(laporan, "R2", pencarian));
                Assert.Single(await repo.RunForVisitAsync(laporan, "R1", pencarian));
                var kolom = laporan.Columns.Select(c => new Col(c.Column, c.Header)).ToArray();
                var cetakDaftar = ReportPdf.GeneratePdf(laporan.Title, "Periode uji", kolom, baris, [], kop, detailPerBaris: true);
                Assert.True(new FileInfo(cetakDaftar).Length > 1000);
                File.Delete(cetakDaftar);
            }
            await service.HapusAsync(diubah);
            Assert.Empty((await service.MuatAsync()).Catatan);

            // Catatan lebih dari 2 x 24 jam: pemilik ditolak (kecuali formulir tanpa batas), Admin Utama boleh.
            var lama = sekarang.AddDays(-3);
            var isiLama = new Dictionary<string, string>(isi);
            foreach (var kolomWaktu in form.KolomBatas48Jam)
                isiLama[kolomWaktu] = lama.AddMinutes(1).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            await service.SimpanAsync(lama, "", isiLama);
            var usang = Assert.Single((await service.MuatAsync()).Catatan);
            if (form.Batas48Jam || form.KolomBatas48Jam.Length > 0)
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => service.UbahAsync(usang, lama, "", baru));
                await Assert.ThrowsAsync<InvalidOperationException>(() => service.HapusAsync(usang));
                await Layanan(admin).UbahAsync(usang, sebelumRegistrasi, akun.UserId, baru);
                await Layanan(admin).HapusAsync(Assert.Single((await service.MuatAsync()).Catatan));
            }
            else await service.HapusAsync(usang);
            await Assert.ThrowsAsync<InvalidOperationException>(() => Layanan(admin).SimpanAsync(sekarang, "TIDAKADA", isi));
            Assert.Empty((await service.MuatAsync()).Catatan);
        }

        // Checklist memakai dua petugas yang keduanya berhak mengubah atau menghapus.
        var checklist = FormKlinisKatalog.Cari("btnChecklistPreOperasi")!;
        FormKlinisService Checklist(AuthenticatedUser u) => new(settings, u, checklist, "R1");
        var checklistIsi = checklist.Isian.ToDictionary(i => i.Kolom, i =>
            i.Kolom == "nip_perawat_ok" ? "P2" : i.LookupSql is not null ? "D1" : i.Pilihan?[0] ?? "uji");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Checklist(tanpaHak).SimpanAsync(sekarang, "P1", checklistIsi));
        await Assert.ThrowsAsync<ArgumentException>(() => Checklist(petugas).SimpanAsync(sekarang, "P1", new Dictionary<string, string>(checklistIsi) { ["tindakan"] = "" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Checklist(petugas).SimpanAsync(sekarang.AddDays(-6), "P1", checklistIsi));
        await Checklist(petugas).SimpanAsync(sekarang, "P1", checklistIsi);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Checklist(petugas).SimpanAsync(sekarang, "P1", checklistIsi));
        var c1 = Assert.Single((await Checklist(petugas).MuatAsync()).Catatan);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Checklist(dokter).HapusAsync(c1));
        checklistIsi["tindakan"] = "Perubahan perawat OK";
        await Checklist(lain).UbahAsync(c1, sekarang, "P1", checklistIsi);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Checklist(petugas).HapusAsync(c1));
        var c2 = Assert.Single((await Checklist(petugas).MuatAsync()).Catatan);
        Assert.Equal("P2", c2.Isi["nip_perawat_ok"]);
        var checklistPdf = FormKlinisReport.GeneratePdf(checklist, await Checklist(lain).CetakAsync(c2), kop);
        Assert.True(new FileInfo(checklistPdf).Length > 1000);
        File.Delete(checklistPdf);
        await Checklist(petugas).HapusAsync(c2);
        await Checklist(petugas).SimpanAsync(sekarang.AddMinutes(1), "P1", checklistIsi);
        await Checklist(lain).HapusAsync(Assert.Single((await Checklist(lain).MuatAsync()).Catatan));
        await Checklist(petugas).SimpanAsync(sekarang.AddDays(-3), "P1", checklistIsi);
        var cLama = Assert.Single((await Checklist(petugas).MuatAsync()).Catatan);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Checklist(lain).HapusAsync(cLama));
        await Checklist(admin).HapusAsync(cLama);

        var bedah = new AuthenticatedUser { UserId = "D2", Permissions = izin };
        foreach (var tile in new[] { "btnTimeOutSebelumInsisi", "btnSignOutSebelumMenutupLuka" })
        {
            var form = Assert.IsType<FormKlinis>(FormKlinisKatalog.Cari(tile));
            FormKlinisService Layanan(AuthenticatedUser u) => new(settings, u, form, "R1");
            var isi = form.Isian.ToDictionary(i => i.Kolom, i => i.Pilihan?.First() ?? "");
            isi["sncn"] = "SN-UJI";
            isi["tindakan"] = "Tindakan sintetis";
            isi["kd_dokter_bedah"] = "D2";
            isi["kd_dokter_anestesi"] = "D1";
            if (isi.ContainsKey("tanggal_steril")) isi["tanggal_steril"] = "2026-01-01";
            await Layanan(petugas).SimpanAsync(sekarang, "P1", isi);
            var lama = Assert.Single((await Layanan(petugas).MuatAsync()).Catatan);
            await Assert.ThrowsAsync<InvalidOperationException>(() => Layanan(lain).HapusAsync(lama));
            var pengubah = dokter;
            if (form.KolomPemilikKetiga is not null)
                pengubah = bedah;
            else
                await Assert.ThrowsAsync<InvalidOperationException>(() => Layanan(bedah).HapusAsync(lama));

            isi["tindakan"] = "Koreksi tindakan sintetis";
            await Layanan(pengubah).UbahAsync(lama, sekarang.AddMinutes(1), "P1", isi);
            var baru = Assert.Single((await Layanan(petugas).MuatAsync()).Catatan);
            Assert.Equal(sekarang.AddMinutes(1), baru.Waktu);
            Assert.Equal(isi["tindakan"], baru.Isi["tindakan"]);
            var cetak = await Layanan(dokter).CetakAsync(baru);
            Assert.Equal("Dokter Satu", cetak.NamaPemilikKedua);
            Assert.Equal(form.KolomPemilikKetiga is null ? null : "Dokter Bedah Uji", cetak.DokterBedah?.Nama);
            var pdf = FormKlinisReport.GeneratePdf(form, cetak, kop);
            Assert.True(new FileInfo(pdf).Length > 1000);
            File.Delete(pdf);
            await Layanan(pengubah).HapusAsync(baru);
            Assert.Empty((await Layanan(petugas).MuatAsync()).Catatan);
        }

        // Catatan ranap memakai kunci tanggal dan jam: satu kunjungan dapat punya beberapa catatan.
        var ranap = new FormKlinisService(settings, petugas, FormKlinisKatalog.CatatanKeperawatanRanap, "R1");
        await ranap.SimpanAsync(sekarang, "", new Dictionary<string, string> { ["uraian"] = "Catatan pertama" });
        await ranap.SimpanAsync(sekarang.AddMinutes(1), "", new Dictionary<string, string> { ["uraian"] = "Catatan kedua" });
        var catatanRanap = (await ranap.MuatAsync()).Catatan;
        Assert.Equal(2, catatanRanap.Count);
        await ranap.HapusAsync(catatanRanap[0]);
        Assert.Equal("Catatan pertama", Assert.Single((await ranap.MuatAsync()).Catatan).Isi["uraian"]);
        await ranap.HapusAsync(Assert.Single((await ranap.MuatAsync()).Catatan));

        // Dua perubahan bersamaan atas catatan yang sama: hanya satu yang menang.
        var keperawatan = new FormKlinisService(settings, petugas, FormKlinisKatalog.CatatanKeperawatanRalan, "R1");
        await keperawatan.SimpanAsync(sekarang, "", new Dictionary<string, string> { ["uraian"] = "awal" });
        var asal = Assert.Single((await keperawatan.MuatAsync()).Catatan);
        var hasil = await Task.WhenAll(new[] { "A", "B" }.Select(async teks =>
        {
            try
            {
                await keperawatan.UbahAsync(asal, sekarang, "", new Dictionary<string, string> { ["uraian"] = teks });
                return true;
            }
            catch (InvalidOperationException) { return false; }
        }));
        Assert.Single(hasil, ok => ok);
        await keperawatan.HapusAsync(Assert.Single((await keperawatan.MuatAsync()).Catatan));

        // TANGGALMUNDUR=no: waktu pilihan akun biasa diganti waktu server, dan tidak bisa digeser saat diubah.
        var terkunci = new DatabaseSettings { Host = settings.Host, User = settings.User, Database = settings.Database,
            Port = settings.Port, TanggalMundur = false };
        var catatanForm = FormKlinisKatalog.CatatanKeperawatanRalan;
        var dikunci = new FormKlinisService(terkunci, petugas, catatanForm, "R1");
        Assert.True(dikunci.TanggalTerkunci);
        Assert.False(keperawatan.TanggalTerkunci);
        Assert.False(new FormKlinisService(terkunci, admin, catatanForm, "R1").TanggalTerkunci);
        Assert.False(new FormKlinisService(terkunci, petugas, FormKlinisKatalog.RisikoJatuhDewasa, "R1").TanggalTerkunci);
        await dikunci.SimpanAsync(sekarang.AddDays(-1), "", new Dictionary<string, string> { ["uraian"] = "kunci" });
        var tercatat = Assert.Single((await dikunci.MuatAsync()).Catatan);
        Assert.InRange(tercatat.Waktu, sekarang, sekarang.AddMinutes(5));
        await dikunci.UbahAsync(tercatat, sekarang.AddDays(-1), "", new Dictionary<string, string> { ["uraian"] = "ubah" });
        var sesudah = Assert.Single((await dikunci.MuatAsync()).Catatan);
        Assert.Equal((tercatat.Waktu, "ubah"), (sesudah.Waktu, sesudah.Isi["uraian"]));
        // Admin Utama tetap bisa memilih waktu.
        await new FormKlinisService(terkunci, admin, catatanForm, "R1").UbahAsync(sesudah, sekarang.AddDays(-1), "P1", sesudah.Isi);
        Assert.Equal(sekarang.AddDays(-1), Assert.Single((await dikunci.MuatAsync()).Catatan).Waktu);

        // alergi_pasien: dilewati pada skema lama, dicatat pada skema baru, panjang mengikuti kolom database.
        var medis = FormKlinisKatalog.Semua.First(f => f.Tabel == "penilaian_medis_ralan");
        var penilaian = new FormKlinisService(settings, dokter, medis, "R1");
        var isiMedis = medis.Isian.Where(i => !i.Otomatis).ToDictionary(i => i.Kolom, i =>
            i.Pilihan?[0] ?? (i.Maks > 0 ? "1" : ""));
        await db.ExecAsync("DROP TABLE IF EXISTS alergi_pasien");
        await db.ExecAsync("ALTER TABLE penilaian_medis_ralan MODIFY alergi varchar(50) NOT NULL DEFAULT ''");
        Assert.Equal(("alergi", 50, ""), await penilaian.AlergiAsync());
        isiMedis["alergi"] = new string('a', 51);
        await Assert.ThrowsAsync<ArgumentException>(() => penilaian.SimpanAsync(sekarang, "", isiMedis));
        isiMedis["alergi"] = "Penisilin";
        await penilaian.SimpanAsync(sekarang, "", isiMedis);

        await db.ExecAsync("CREATE TABLE alergi_pasien (no_rkm_medis varchar(15) NOT NULL PRIMARY KEY, alergi varchar(80))");
        await db.ExecAsync("ALTER TABLE penilaian_medis_ralan MODIFY alergi varchar(80) NOT NULL DEFAULT ''");
        var alergi80 = new string('b', 80);
        isiMedis["alergi"] = alergi80;
        await penilaian.UbahAsync(Assert.Single((await penilaian.MuatAsync()).Catatan), sekarang, "", isiMedis);
        Assert.Equal(("alergi", 80, alergi80), await penilaian.AlergiAsync());
        isiMedis["alergi"] = "";
        await penilaian.UbahAsync(Assert.Single((await penilaian.MuatAsync()).Catatan), sekarang, "", isiMedis);
        Assert.Equal(alergi80, await AlergiPasien.BacaAsync(settings, "R1"));
        await penilaian.HapusAsync(Assert.Single((await penilaian.MuatAsync()).Catatan));
        Assert.Equal(alergi80, await AlergiPasien.BacaAsync(settings, "R1"));
        await db.ExecAsync("DROP TABLE alergi_pasien");
    }
}
