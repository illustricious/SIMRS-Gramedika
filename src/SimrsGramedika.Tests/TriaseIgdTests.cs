using SimrsGramedika.Config;
using SimrsGramedika.Core.Entities;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class TriaseIgdTests
{
    private sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_IGD_FIXTURE_PORT"), out _))
                Skip = "Memerlukan fixture MariaDB sintetis simrs_igd_fixture.";
        }
    }

    private static DatabaseSettings Settings => new()
    {
        Host = "127.0.0.1", User = "root", Database = "simrs_igd_fixture",
        Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_IGD_FIXTURE_PORT")!),
        Password = Environment.GetEnvironmentVariable("SIMRS_IGD_FIXTURE_PASSWORD") ?? ""
    };

    [FixtureFact]
    public async Task SimpanTriasePrimerDanSkalaDalamSatuTransaksi()
    {
        await SiapkanAsync("TRI-PRIMER", "S1A", "master_triase_skala1");
        using var ctx = SimrsGramedikaDbContextFactory.Create(Settings);
        var repo = new IgdRepository(ctx);
        await repo.SaveTriaseAsync(Triase("TRI-PRIMER"), new(true, "Sesak napas", "Airborne", "Perlu penanganan segera", "Ruang Resusitasi", "NIK-UJI", ["S1A"]));
        await using var db = await Db.OpenAsync(Settings);
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM data_triase_igd WHERE no_rawat='TRI-PRIMER'"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM data_triase_igdprimer WHERE no_rawat='TRI-PRIMER' AND nik='NIK-UJI'"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM data_triase_igddetail_skala1 WHERE no_rawat='TRI-PRIMER' AND kode_skala1='S1A'"));
    }

    [FixtureFact]
    public async Task SimpanTriaseSekunderDanSkalaDalamSatuTransaksi()
    {
        await SiapkanAsync("TRI-SEKUNDER", "S3A", "master_triase_skala3");
        using var ctx = SimrsGramedikaDbContextFactory.Create(Settings);
        await new IgdRepository(ctx).SaveTriaseAsync(Triase("TRI-SEKUNDER"),
            new(false, "Demam sejak kemarin", "-", "Kondisi stabil", "Zona Kuning", "NIK-UJI", ["S3A"]));
        await using var db = await Db.OpenAsync(Settings);
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM data_triase_igdsekunder WHERE no_rawat='TRI-SEKUNDER' AND nik='NIK-UJI'"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM data_triase_igddetail_skala3 WHERE no_rawat='TRI-SEKUNDER' AND kode_skala3='S3A'"));
    }

    private static TriaseIgd Triase(string noRawat) => new()
    {
        NoRawat = noRawat, TanggalKunjungan = DateTime.Now, CaraMasuk = CaraMasukIgd.Jalan,
        AlatTransportasi = AlatTransportasiIgd.Sendiri, AlasanKedatangan = AlasanKedatanganIgd.DatangSendiri,
        KeteranganKedatangan = "", KodeKasus = "K01", TekananDarah = "120/80", Nadi = "80",
        Pernapasan = "20", Suhu = "36.5", SaturasiO2 = "98", Nyeri = "0"
    };

    private static async Task SiapkanAsync(string rawat, string kodeSkala, string master)
    {
        await using var db = await Db.OpenAsync(Settings);
        await db.ExecAsync("SET SESSION FOREIGN_KEY_CHECKS=0,sql_mode=''");
        await db.ExecAsync("DELETE FROM data_triase_igd WHERE no_rawat=@p0", rawat);
        await db.ExecAsync("INSERT IGNORE INTO pasien(no_rkm_medis,nm_pasien,jk,tgl_lahir) VALUES('RM-UJI','Pasien Uji','L','2000-01-01')");
        await db.ExecAsync("INSERT IGNORE INTO dokter(kd_dokter,nm_dokter) VALUES('DR-UJI','Dokter Uji')");
        await db.ExecAsync("INSERT IGNORE INTO poliklinik(kd_poli,nm_poli) VALUES('IGD','IGD Uji')");
        await db.ExecAsync("INSERT IGNORE INTO penjab(kd_pj,png_jawab) VALUES('PJ-UJI','Umum')");
        await db.ExecAsync("INSERT IGNORE INTO reg_periksa(no_rawat,no_rkm_medis,kd_dokter,kd_poli,kd_pj,tgl_registrasi,stts_daftar,status_poli,stts,status_bayar,status_lanjut) VALUES(@p0,'RM-UJI','DR-UJI','IGD','PJ-UJI',CURRENT_DATE,'Lama','Lama','Belum','Belum Bayar','Ralan')", rawat);
        await db.ExecAsync("INSERT IGNORE INTO master_triase_macam_kasus(kode_kasus,macam_kasus) VALUES('K01','Kasus sintetis')");
        await db.ExecAsync("INSERT IGNORE INTO pegawai(nik,nama,jk,jbtn,jnj_jabatan,kode_kelompok,kode_resiko,kode_emergency,departemen,bidang,stts_wp,stts_kerja,npwp,pendidikan,gapok,tmp_lahir,tgl_lahir,alamat,kota,mulai_kerja,ms_kerja,indexins,bpd,rekening,stts_aktif,wajibmasuk,pengurang,indek,cuti_diambil,dankes,no_ktp) VALUES('NIK-UJI','Petugas Uji','Pria','','','','','','','','','','','',0,'','2000-01-01','','','2000-01-01','<1','','','', 'AKTIF',0,0,0,0,0,'')");
        var level = master[^1].ToString();
        await db.ExecAsync("INSERT IGNORE INTO master_triase_pemeriksaan(kode_pemeriksaan,nama_pemeriksaan) VALUES('PM','Pemeriksaan Uji')");
        await db.ExecAsync($"INSERT IGNORE INTO {master}(kode_pemeriksaan,kode_skala{level},pengkajian_skala{level}) VALUES('PM',@p0,'Kriteria sintetis')", kodeSkala);
    }
}
