using SimrsGramedika.Config;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Bridging;

namespace SimrsGramedika.Tests;

/// <summary>Layar mapping, layar daftar, PCare, Apotek, dan Inhealth terhadap database sintetis.</summary>
public partial class SepTests
{
    [FixtureFact]
    public async Task SemuaMapping_QueryCocokDenganSkema()
    {
        var (db, _, _) = await KontrolAsync();
        await using var tutup = db;
        var repo = new MapRepository(Setelan());
        var salah = new List<string>();
        foreach (var (key, spec) in MapSpecs.Tiles)
        {
            try
            {
                await repo.DaftarAsync(spec, "");
                foreach (var k in spec.Kolom) if (k.Ref is { } r) await repo.PilihAsync(r, "a");
            }
            catch (Exception ex) { salah.Add($"{key}: {ex.Message}"); }
        }
        Assert.True(salah.Count == 0, string.Join('\n', salah));
    }

    [FixtureFact]
    public async Task Mapping_SimpanGantiHapus_TermasukKolomRahasia()
    {
        var (db, _, _) = await KontrolAsync();
        await using var tutup = db;
        await db.ExecAsync("INSERT IGNORE INTO rekening(kd_rek,nm_rek) VALUES('UJI99','REKENING UJI')");
        await db.ExecAsync("DELETE FROM set_akun_bankpapua WHERE kd_rek='UJI99'");
        var repo = new MapRepository(Setelan());
        var spec = MapSpecs.Tiles["btnAkunRekeningHtHBankPapua"];
        await repo.SimpanAsync(spec, ["UJI99", "pengguna", "rahasia"], null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SimpanAsync(spec, ["UJI99", "a", "b"], null));
        var baris = Assert.Single(await repo.DaftarAsync(spec, "UJI99"));
        Assert.Equal("rahasia", baris.S("passworde"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM set_akun_bankpapua WHERE usere=AES_ENCRYPT('pengguna','nur')"));
        await repo.SimpanAsync(spec, ["UJI99", "baru", "rahasia"], baris);
        await repo.HapusAsync(spec, baris);
        Assert.Empty(await repo.DaftarAsync(spec, "UJI99"));
    }

    [FixtureFact]
    public async Task SemuaLayarDaftarLokal_QueryCocokDenganSkema()
    {
        var (db, _, _) = await KontrolAsync();
        await using var tutup = db;
        var setelan = Setelan();
        var salah = new List<string>();
        var hari = DateOnly.FromDateTime(DateTime.Today);
        // Query yang sama dengan yang dipakai layar, tanpa membuka jendela.
        foreach (var (key, muat) in new (string, Func<Task>)[]
        {
            ("pcare-daftar", () => new PcareService(setelan).PendaftaranAsync(hari, hari, "a")),
            ("pcare-kegiatan", () => new PcareService(setelan).KegiatanAsync("a")),
            ("pcare-peserta", () => new PcareService(setelan).PesertaKegiatanAsync("a")),
            ("pcare-kunjungan", () => new PcareService(setelan).KunjunganAsync("a")),
            ("inhealth-sjp", () => new InhealthService(setelan).SjpAsync(hari, hari, "a")),
            ("inhealth-kunjungan", () => new InhealthService(setelan).KunjunganAsync("a")),
        })
        {
            try { await muat(); }
            catch (Exception ex) { salah.Add($"{key}: {ex.Message}"); }
        }
        Assert.True(salah.Count == 0, string.Join('\n', salah));
    }

    [FixtureFact]
    public async Task Pcare_GagalHapusTidakMengubahDatabase_DanHeaderOtorisasi()
    {
        var (db, _, _) = await KontrolAsync();
        await using var tutup = db;
        await db.ExecAsync("DELETE FROM pcare_kegiatan_kelompok WHERE eduId='EDUUJI'");
        await db.ExecAsync("INSERT INTO pcare_kegiatan_kelompok VALUES('EDUUJI','1','CLUB',CURDATE(),'01 Senam','02 Hipertensi','m','p','l','k',0)");
        var setelan = Setelan();
        foreach (var k in new[] { "URL", "CONSID", "SECRETKEY", "USERKEY" })
            setelan.KhanzaProperties[k + "APIPCARE"] = setelan.KhanzaProperties[k + "APIBPJS"];
        (setelan.KhanzaProperties["USERPCARE"], setelan.KhanzaProperties["PASSPCARE"]) = ("u", "p");
        var server = new Bpjs { Jawab = { ["DELETE /kelompok/kegiatan/EDUUJI"] = () => Tolak("Tidak bisa dihapus", "412") } };
        var layanan = new PcareService(setelan, new BpjsClient(setelan, new HttpClient(server)));
        Task<long> Jumlah() => db.CountAsync("SELECT COUNT(*) FROM pcare_kegiatan_kelompok WHERE eduId='EDUUJI'");
        await Assert.ThrowsAsync<BpjsException>(() => layanan.HapusKegiatanAsync("EDUUJI"));
        Assert.Equal(1, await Jumlah());
        server.Jawab["DELETE /kelompok/kegiatan/EDUUJI"] = () => Terima;
        await layanan.HapusKegiatanAsync("EDUUJI");
        Assert.Equal(0, await Jumlah());
    }

    [FixtureFact]
    public async Task Fhir_SemuaResource_DisusunDanDikirimTersandi()
    {
        var (db, d, _) = await KontrolAsync();
        await using var tutup = db;
        await db.ExecAsync("SET FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT IGNORE INTO kelurahan(kd_kel,nm_kel) VALUES(1,'KEL')");
        await db.ExecAsync("INSERT IGNORE INTO kecamatan(kd_kec,nm_kec) VALUES(1,'KEC')");
        await db.ExecAsync("INSERT IGNORE INTO kabupaten(kd_kab,nm_kab) VALUES(1,'KAB')");
        await db.ExecAsync("INSERT IGNORE INTO propinsi(kd_prop,nm_prop) VALUES(1,'PROP')");
        await db.ExecAsync("UPDATE pasien SET kd_kel=1,kd_kec=1,kd_kab=1,kd_prop=1 WHERE no_rkm_medis=@p0", d.NoRm);
        await db.ExecAsync("INSERT IGNORE INTO setting(nama_instansi,kode_ppk,aktifkan) VALUES('RS UJI','0001R001','Yes')");
        await db.ExecAsync("INSERT IGNORE INTO mapping_penyakit_smart_klaim_bpjs(icd10,kode_snomed,display,system) " +
                           "SELECT diagawal,'111','Uji \"kutip\"','http://snomed.info/sct' FROM bridging_sep WHERE no_sep=@p0", Nomor(d));
        await db.ExecAsync("REPLACE INTO resume_pasien(no_rawat,keluhan_utama,jalannya_penyakit) VALUES(@p0,'demam\nbatuk','baik')", d.NoRawat);
        await db.ExecAsync("REPLACE INTO resume_pasien_ranap(no_rawat,keluhan_utama,jalannya_penyakit) VALUES(@p0,'sesak','baik')", d.NoRawat);
        await db.ExecAsync("DELETE FROM bridging_smart_klaim_bpjs WHERE no_sep=@p0", Nomor(d));

        var setelan = Setelan();
        foreach (var k in new[] { "URL", "CONSID", "SECRETKEY", "USERKEY" })
            setelan.KhanzaProperties[k + "APISMARTCLAIM"] = setelan.KhanzaProperties[k + "APIBPJS"];
        var server = new Bpjs { Jawab = { ["POST /eclaim/rekammedis/insert"] = () => Terima } };
        var layanan = new FhirKlaimService(setelan, new HttpClient(server));
        var semua = FhirKlaimService.Resource.ToHashSet();
        var hari = DateOnly.FromDateTime(DateTime.Today);
        async Task<Row> BarisAsync() => Assert.Single(await layanan.DaftarAsync(hari.AddYears(-2), hari.AddYears(2), "Semua", "Semua", Nomor(d)));

        foreach (var (jenis, keluhan) in new[] { ("2", "demam<br>batuk"), ("1", "sesak") })
        {
            await db.ExecAsync("UPDATE bridging_sep SET jnspelayanan=@p0 WHERE no_sep=@p1", jenis, Nomor(d));
            var json = await layanan.SusunAsync(await BarisAsync(), semua);
            var akar = JsonDocument.Parse(json).RootElement;
            var jenisnya = akar.GetProperty("entry").EnumerateArray().Select(e => e.GetProperty("resource"))
                .Where(x => x.ValueKind == JsonValueKind.Object).Select(x => x.GetProperty("resourceType").GetString()).ToList();
            foreach (var wajib in new[] { "Patient", "Organization", "Encounter", "Composition" }) Assert.Contains(wajib, jenisnya);
            Assert.Contains(keluhan, json);
        }

        var baris = await BarisAsync();
        var kirim = await layanan.SusunAsync(baris, semua);
        var tanggal = await layanan.KirimAsync(baris, kirim);
        var (_, isi, _) = Assert.Single(server.Permintaan);
        var sandi = JsonDocument.Parse(isi).RootElement.GetProperty("request").GetProperty("dataMR").GetString()!;
        var kunci = SHA256.HashData(Encoding.UTF8.GetBytes(
            setelan.KhanzaProperties["CONSIDAPIBPJS"].Trim() + setelan.KhanzaProperties["SECRETKEYAPIBPJS"].Trim() +
            await db.StrAsync("SELECT kode_ppk FROM setting ORDER BY (aktifkan='Yes') DESC,nama_instansi LIMIT 1")));
        using var aes = Aes.Create();
        aes.Key = kunci;
        var padat = Convert.FromBase64String(Encoding.UTF8.GetString(aes.DecryptCbc(Convert.FromBase64String(sandi), kunci.AsSpan(0, 16))));
        using var buka = new StreamReader(new GZipStream(new MemoryStream(padat), CompressionMode.Decompress));
        Assert.Equal(kirim, await buka.ReadToEndAsync());
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM bridging_smart_klaim_bpjs WHERE no_sep=@p0", Nomor(d)));
        Assert.Equal(hari, tanggal);
    }

    [Fact]
    public void Fhir_UuidSamaDenganKhanza()
    {
        // SHA-256("abc") diambil 16 byte pertama, seperti jadikanUUID.
        Assert.Equal("ba7816bf-8f01-cfea-4141-40de5dae2223", FhirKlaimService.Uuid("abc"));
    }

    [FixtureFact]
    public async Task VansLab_KirimSekaliDanAmbilHasil()
    {
        var (db, d, _) = await KontrolAsync();
        await using var tutup = db;
        // Database perantara terpisah, bentuk tabelnya dari sik_bridging_lab.sql.
        await db.ExecAsync("DROP DATABASE IF EXISTS simrs_vanslab_uji");
        await db.ExecAsync("CREATE DATABASE simrs_vanslab_uji");
        await db.ExecAsync("""
            CREATE TABLE simrs_vanslab_uji.permintaan_lab (noorder varchar(15) NOT NULL,no_rawat varchar(17) NOT NULL,no_rkm_medis varchar(15) NOT NULL,
              nm_pasien varchar(40) NOT NULL,email varchar(50) NOT NULL,jk enum('L','P'),tmp_lahir varchar(15),tgl_lahir date,alamat varchar(200),
              tgl_permintaan date NOT NULL,jam_permintaan time NOT NULL,kode_dokter_perujuk varchar(20) NOT NULL,dokter_perujuk varchar(50) NOT NULL,
              status enum('ralan','ranap') NOT NULL,kode_ruang varchar(20) NOT NULL,nama_ruang varchar(50) NOT NULL,kode_carabayar varchar(20) NOT NULL,
              nama_carabayar varchar(50) NOT NULL,informasi_tambahan varchar(60) NOT NULL,diagnosa_klinis varchar(80) NOT NULL,
              status_ambil enum('0','1') NOT NULL) ENGINE=MyISAM
            """);
        await db.ExecAsync("CREATE TABLE simrs_vanslab_uji.detail_permintaan_lab (noorder varchar(15) NOT NULL,kd_jenis_prw varchar(15) NOT NULL,id_template int NOT NULL) ENGINE=MyISAM");
        await db.ExecAsync("CREATE TABLE simrs_vanslab_uji.detail_hasil_lab (noorder varchar(15) NOT NULL,kd_jenis_prw varchar(15) NOT NULL,id_template int NOT NULL," +
                           "nilai varchar(60) NOT NULL,nilai_rujukan varchar(30) NOT NULL,keterangan varchar(60) NOT NULL) ENGINE=MyISAM");
        await db.ExecAsync("SET FOREIGN_KEY_CHECKS=0");
        await db.ExecAsync("INSERT IGNORE INTO dokter(kd_dokter,nm_dokter) VALUES('D1','DOKTER UJI')");
        await db.ExecAsync("INSERT IGNORE INTO penjab(kd_pj,png_jawab) VALUES('BPJ','BPJS')");
        await db.ExecAsync("UPDATE reg_periksa SET kd_pj='BPJ' WHERE no_rawat=@p0", d.NoRawat);
        await db.ExecAsync("DELETE FROM permintaan_detail_permintaan_lab WHERE noorder='PKUJI1'");
        await db.ExecAsync("REPLACE INTO permintaan_lab(noorder,no_rawat,tgl_permintaan,jam_permintaan,dokter_perujuk,status,diagnosa_klinis,informasi_tambahan) " +
                           "VALUES('PKUJI1',@p0,CURDATE(),'08:00:00','D1','ralan','demam',REPEAT('x',60))", d.NoRawat);
        await db.ExecAsync("INSERT INTO permintaan_detail_permintaan_lab(noorder,kd_jenis_prw,id_template,stts_bayar) VALUES('PKUJI1','J1',7,'Belum'),('PKUJI1','J1',8,'Belum')");

        var setelan = Setelan();
        foreach (var (k, v) in new[] { ("HOST", "127.0.0.1"), ("PORT", setelan.Port.ToString()), ("DATABASE", "simrs_vanslab_uji"), ("USER", "root"), ("PAS", "") })
            setelan.KhanzaProperties[k + "VANSLAB"] = v;
        var lis = new LisLabService(setelan);
        await lis.KirimAsync(Lis.VansLab, "PKUJI1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => lis.KirimAsync(Lis.VansLab, "PKUJI1"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM simrs_vanslab_uji.permintaan_lab WHERE noorder='PKUJI1' AND status_ambil='0'"));
        Assert.Equal(2, await db.CountAsync("SELECT COUNT(*) FROM simrs_vanslab_uji.detail_permintaan_lab WHERE noorder='PKUJI1'"));

        Assert.Empty(await lis.HasilAsync(Lis.VansLab, "PKUJI1"));
        await db.ExecAsync("INSERT INTO simrs_vanslab_uji.detail_hasil_lab VALUES('PKUJI1','J1',7,'13.5','12-16','normal')");
        Assert.Equal(new HasilLis("13.5", "12-16", "normal"), (await lis.HasilAsync(Lis.VansLab, "PKUJI1"))["7"]);
        await UjiLisLainAsync(db, setelan);
        await UjiRisAsync(db, setelan, d.NoRawat);
    }

    private sealed class ServerLis(List<string> catatan) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage m, CancellationToken ct)
        {
            var alamat = m.RequestUri!.AbsoluteUri;
            catatan.Add($"{m.Method} {alamat} {(m.Content is null ? "" : await m.Content.ReadAsStringAsync(ct))}");
            var jawab = alamat.Contains("/get/") ? """{"tpas":[{"tindakan_id":"7","hasil":"1","nn":"0-2","keterangan":"N"}]}"""
                : alamat.Contains("/result/") ? """{"response":{"sampel":{"result_test":[{"test_id":"7","hasil":"2","nilai_normal":"0-3","flag":"null"}]}}}"""
                : alamat.Contains("getResult") ? """{"metaData":{"code":"200"},"response":{"data":{"pemeriksaan":[{"testid_simrs":"J1","value":"","childs":[{"testid_simrs":"7","value":"3","value_string":"tiga","nilai_normal":"1-4","flag":""}]}]}}}"""
                : """{"metaData":{"code":"200","message":"OK"}}""";
            return new(System.Net.HttpStatusCode.OK) { Content = new StringContent(jawab) };
        }
    }

    private static async Task UjiLisLainAsync(Db db, DatabaseSettings setelan)
    {
        // Kolom Sysmex dan SmartLab tidak diketahui; tiruannya hanya mengikuti jumlah dan urutan nilai yang dikirim Khanza.
        static string Kolom(int n, string awalan) => string.Join(',', Enumerable.Range(1, n).Select(i => $"{awalan}{i} varchar(300)"));
        foreach (var t in new[] { "LIS_ORDER", "LIS_ORDER_DETAIL" })
            await db.ExecAsync($"CREATE TABLE simrs_vanslab_uji.{t} ({Kolom(22, "c")})");
        await db.ExecAsync("CREATE TABLE simrs_vanslab_uji.RESDT (ONO varchar(20),TEST_NM varchar(80),DATA_TYP varchar(5),RESULT_VALUE varchar(40),RESULT_FT varchar(90),UNIT varchar(20),FLAG varchar(5),REF_RANGE varchar(30))");
        var header = Kolom(29, "c").Replace("c1 varchar(300)", "RowID int AUTO_INCREMENT PRIMARY KEY").Replace("c3 varchar(300)", "HisNoOrder varchar(20)");
        await db.ExecAsync($"CREATE TABLE simrs_vanslab_uji.HisToLisHeader ({header})");
        await db.ExecAsync($"CREATE TABLE simrs_vanslab_uji.HisToLisDetail ({Kolom(6, "c")})");
        foreach (var nama in new[] { "SYSMEX", "SMARTLAB", "ELIMS", "SLIMS" })
            foreach (var k in new[] { "HOST", "PORT", "DATABASE", "USER", "PAS" })
                setelan.KhanzaProperties[k + nama] = setelan.KhanzaProperties[k + "VANSLAB"];
        foreach (var (k, v) in new[]
        {
            ("HOSTWSLICA", "http://lis.uji"), ("KEYWSLICA", "k"), ("URLAPISOFTMEDIX", "http://lis.uji"), ("USERIDSOFTMEDIX", "u"), ("KEYSOFTMEDIX", "k"),
            ("PRODUCTSOFTMEDIX", "p"), ("VERSIONSOFTMEDIX", "1"), ("URLAPIMEDQLAB", "http://lis.uji"), ("CONSIDAPIMEDQLAB", "c"), ("SECRETKEYAPIMEDQLAB", "s"),
        })
            setelan.KhanzaProperties[k] = v;
        await db.ExecAsync("UPDATE permintaan_lab SET noorder='PK202612240001' WHERE noorder='PKUJI1'");
        await db.ExecAsync("UPDATE permintaan_detail_permintaan_lab SET noorder='PK202612240001' WHERE noorder='PKUJI1'");
        const string no = "PK202612240001";

        var catatan = new List<string>();
        using var http = new HttpClient(new ServerLis(catatan));
        var lis = new LisLabService(setelan, http);
        foreach (var l in new[] { Lis.Elims, Lis.Sysmex, Lis.SmartLab })
        {
            // ELIMS memakai tabel yang sama dengan VANSLAB di tiruan ini.
            await lis.KirimAsync(l, no);
            await Assert.ThrowsAsync<InvalidOperationException>(() => lis.KirimAsync(l, no));
        }
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM simrs_vanslab_uji.LIS_ORDER WHERE c13=@p0 AND c22='0'", no));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM simrs_vanslab_uji.LIS_ORDER_DETAIL WHERE c21 LIKE '%7%'"));
        Assert.Equal(2, await db.CountAsync("SELECT COUNT(*) FROM simrs_vanslab_uji.HisToLisDetail"));
        await db.ExecAsync("INSERT INTO simrs_vanslab_uji.RESDT VALUES(@p0,'Hb','NM','12','','g/dL','LL','12-16')", no);
        Assert.Equal(new HasilLis("12", "12-16", "L"), (await lis.HasilAsync(Lis.Sysmex, no))["Hb"]);

        foreach (var l in new[] { Lis.Lica, Lis.Softmedix, Lis.Medqlab }) await lis.KirimAsync(l, no);
        Assert.Equal(new HasilLis("1", "0-2", "N"), (await lis.HasilAsync(Lis.Lica, no))["7"]);
        Assert.Equal(new HasilLis("2", "0-3", ""), (await lis.HasilAsync(Lis.Softmedix, no))["7"]);
        Assert.Equal(new HasilLis("tiga", "1-4", ""), (await lis.HasilAsync(Lis.Medqlab, no))["7"]);
        Assert.Contains(catatan, c => c.StartsWith("POST http://lis.uji/api/v1/saveOrder", StringComparison.Ordinal) && c.Contains("\"no_pendaftaran\":\"2612240001\""));
    }

    private static async Task UjiRisAsync(Db db, DatabaseSettings setelan, string noRawat)
    {
        foreach (var k in new[] { "HOST", "PORT", "DATABASE", "USER", "PAS" })
            setelan.KhanzaProperties[k + "FUJI"] = setelan.KhanzaProperties[k + "VANSLAB"];
        setelan.KhanzaProperties["URLCARESTREAM"] = "http://ris.uji";
        var kolom = string.Join(',', Enumerable.Range(1, 23).Select(i => $"c{i} varchar(300)"));
        await db.ExecAsync($"CREATE TABLE simrs_vanslab_uji.order_in ({kolom})");
        await db.ExecAsync("CREATE TABLE simrs_vanslab_uji.order_out (no_rontgen varchar(20),kode_tindakan varchar(15),proyeksi varchar(50),kV varchar(10),mAS varchar(10)," +
                           "FFD varchar(10),BSF varchar(10),inak varchar(10),jml_penyinaran varchar(10),dosis varchar(10),expertise_finding text," +
                           "expertise_conclusion text,expertise_bookmark text,statusupdate varchar(1))");
        await db.ExecAsync("INSERT IGNORE INTO jns_perawatan_radiologi(kd_jenis_prw,nm_perawatan,kd_pj) VALUES('RO1','Thorax','BPJ')");
        await db.ExecAsync("REPLACE INTO permintaan_radiologi(noorder,no_rawat,tgl_permintaan,jam_permintaan,dokter_perujuk,status,diagnosa_klinis,informasi_tambahan) " +
                           "VALUES('PR202612240001',@p0,CURDATE(),'09:00:00','D1','ralan','batuk','-')", noRawat);
        await db.ExecAsync("DELETE FROM permintaan_pemeriksaan_radiologi WHERE noorder='PR202612240001'");
        await db.ExecAsync("INSERT INTO permintaan_pemeriksaan_radiologi(noorder,kd_jenis_prw,stts_bayar) VALUES('PR202612240001','RO1','Belum')");

        var catatan = new List<string>();
        using var http = new HttpClient(new ServerLis(catatan));
        var ris = new RisRadiologiService(setelan, http);
        await ris.KirimFujiAsync("PR202612240001");
        await Assert.ThrowsAsync<InvalidOperationException>(() => ris.KirimFujiAsync("PR202612240001"));
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM simrs_vanslab_uji.order_in WHERE c3='202612240001' AND c11='RO1' AND c23='0'"));
        await ris.KirimCareStreamAsync("PR202612240001");
        Assert.Contains(catatan, c => c.StartsWith("POST http://ris.uji/putOrder/", StringComparison.Ordinal) && c.Contains("\"serviceCode\":\"RO1\""));

        await db.ExecAsync("INSERT INTO simrs_vanslab_uji.order_out VALUES('202612240001','RO1','AP','70','10','100','1','1','1','0.1','bersih','normal','-','0')");
        var hasil = await ris.HasilFujiAsync("PR202612240001");
        Assert.Equal("70", hasil.Eksposi["RO1"].Kv);
        Assert.StartsWith("Finding : bersih", hasil.Ekspertise);
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM simrs_vanslab_uji.order_out WHERE statusupdate='1'"));
    }
}
