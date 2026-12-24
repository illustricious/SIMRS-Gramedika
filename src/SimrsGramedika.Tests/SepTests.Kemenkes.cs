using SimrsGramedika.Data.Bridging;

namespace SimrsGramedika.Tests;

/// <summary>Sisrute, SIRANAP, ICare, dan INA-CBG dengan server tiruan.</summary>
public partial class SepTests
{
    [FixtureFact]
    public async Task Sisrute_SimpanGantiBatal()
    {
        var (db, d, _) = await KontrolAsync();
        await using var tutup = db;
        var rawat = await db.StrAsync("SELECT no_rawat FROM reg_periksa LIMIT 1");
        await db.ExecAsync("SET FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT IGNORE INTO dokter(kd_dokter,nm_dokter) SELECT kd_dokter,'DOKTER UJI' FROM reg_periksa WHERE no_rawat=@p0", rawat);
        await db.ExecAsync("SET FOREIGN_KEY_CHECKS=1");
        await db.ExecAsync("DELETE FROM sisrute_rujukan_keluar WHERE no_rawat=@p0", rawat);
        await db.ExecAsync("DELETE FROM rujuk WHERE no_rawat=@p0", rawat);
        var nomor = NomorSurat(d, "R");
        var server = new Bpjs
        {
            Jawab =
            {
                ["POST /rujukan"] = () => """{"status":422,"detail":"Faskes tidak dikenal"}""",
            },
        };
        var setelan = Setelan();
        setelan.KhanzaProperties["URLAPISISRUTE"] = "https://sisrute.invalid";
        setelan.KhanzaProperties["IDSISRUTE"] = "RS1";
        setelan.KhanzaProperties["PASSSISRUTE"] = "uji";
        var layanan = new SisruteService(setelan, new HttpClient(server));
        var r = new RujukanSisrute { NoRawat = rawat! };
        foreach (var (k, v) in new[] { ("no_rkm_medis", "1"), ("jk", "L"), ("tgl_lahir", "2000-01-01"), ("jns_rujukan", RujukanSisrute.Jenis[0]),
                     ("tgl_rujuk", "2026-12-24 10:00:00"), ("kd_faskes_tujuan", "F1"), ("nm_faskes_tujuan", "RS TUJUAN"), ("kd_alasan", "1"),
                     ("kd_diagnosa", "A00"), ("nik_dokter", "1"), ("nik_petugas", "2"), ("kesadaran", RujukanSisrute.Kesadaran[0]),
                     ("tingkat_nyeri", RujukanSisrute.Nyeri[2]) })
            r[k] = v;
        Task<long> Jumlah() => db.CountAsync("SELECT COUNT(*) FROM sisrute_rujukan_keluar WHERE no_rawat=@p0", rawat!);

        await Assert.ThrowsAsync<InvalidOperationException>(() => layanan.SimpanAsync(r));
        Assert.Equal(0, await Jumlah());
        server.Jawab["POST /rujukan"] = () => $$$$"""{"status":200,"detail":"ok","data":{"RUJUKAN":{"NOMOR":"{{{{nomor}}}}"}}}""";
        Assert.Equal(nomor, await layanan.SimpanAsync(r));
        Assert.Contains("\"NYERI\":2", server.Permintaan[^1].Isi);
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM rujuk WHERE no_rujuk=@p0", nomor));

        server.Jawab["PUT /rujukan/batal/"] = () => null;
        await Assert.ThrowsAsync<HasilTidakPastiException>(() => layanan.BatalAsync(nomor, "2", "PETUGAS"));
        Assert.Equal(1, await Jumlah());
        server.Jawab["PUT /rujukan/batal/"] = () => """{"status":200,"detail":"ok"}""";
        await layanan.BatalAsync(nomor, "2", "PETUGAS");
        Assert.Equal(0, await Jumlah());
    }

    [FixtureFact]
    public async Task Siranap_HanyaTersimpanBilaDiterima()
    {
        var (db, _, _) = await KontrolAsync();
        await using var tutup = db;
        await db.ExecAsync("INSERT IGNORE INTO bangsal(kd_bangsal,nm_bangsal,status) VALUES('SRN1','RUANG UJI','1')");
        await db.ExecAsync("DELETE FROM siranap_ketersediaan_kamar WHERE kd_bangsal='SRN1'");
        var server = new Bpjs { Jawab = { ["POST /ranap"] = () => """{"deskripsi":"Gagal"}""" } };
        var setelan = Setelan();
        setelan.KhanzaProperties["URLAPISIRS"] = "https://sirs.invalid";
        setelan.KhanzaProperties["IDSIRS"] = "3300001";
        setelan.KhanzaProperties["PASSSIRS"] = "uji";
        var layanan = new SiranapService(setelan, new HttpClient(server));
        var kamar = new KamarSiranap(SiranapService.Ruang[1], SiranapService.KelasRuang[2], "SRN1", "Kelas 1", 4, 3, 1, 2, 0);
        Task<long> Jumlah() => db.CountAsync("SELECT COUNT(*) FROM siranap_ketersediaan_kamar WHERE kd_bangsal='SRN1'");

        await Assert.ThrowsAsync<InvalidOperationException>(() => layanan.SimpanAsync(kamar));
        Assert.Equal(0, await Jumlah());
        server.Jawab["POST /ranap"] = () => """{"deskripsi":"Data berhasil disimpan"}""";
        await layanan.SimpanAsync(kamar);
        Assert.Equal(1, await Jumlah());
        Assert.Contains("<kode_ruang>0003</kode_ruang><tipe_pasien>0001</tipe_pasien>", server.Permintaan[^1].Isi);
        server.Jawab["POST /sisrute/hapusdata/3300001/0003/0001"] = () => """{"deskripsi":"Data berhasil dihapus"}""";
        await layanan.HapusAsync(kamar);
        Assert.Equal(0, await Jumlah());
    }

    [FixtureFact]
    public async Task Inacbg_CoderDanAlamat_IcareMenolakAlamatBukanWeb()
    {
        var (db, _, _) = await KontrolAsync();
        await using var tutup = db;
        const string nik = "UJICODER";
        await db.ExecAsync("SET FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT IGNORE INTO pegawai(nik,nama) VALUES(@p0,'CODER UJI')", nik);
        await db.ExecAsync("SET FOREIGN_KEY_CHECKS=1");
        await db.ExecAsync("DELETE FROM inacbg_coder_nik WHERE nik=@p0", nik);
        var setelan = Setelan();
        var layanan = new InacbgService(setelan);
        await layanan.SimpanAsync(nik, "CODER1", false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => layanan.SimpanAsync(nik, "CODER2", false));
        Assert.Equal("CODER1", await layanan.NoIkAsync(nik));
        Assert.Throws<InvalidOperationException>(() => layanan.AlamatKlaim("KlaimBaruManual", "CODER1"));

        foreach (var k in new[] { "URL", "CONSID", "SECRETKEY", "USERKEY" })
            setelan.KhanzaProperties[k + "APIICARE"] = setelan.KhanzaProperties[k + "APIBPJS"];
        var server = new Bpjs { Jawab = { ["POST /validate"] = () => """{"metaData":{"code":"200"},"response":{"url":"file:///C:/x"}}""" } };
        var icare = new IcareService(setelan, new BpjsClient(setelan, new HttpClient(server)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => icare.AlamatAsync("0001", "123"));
    }
}
