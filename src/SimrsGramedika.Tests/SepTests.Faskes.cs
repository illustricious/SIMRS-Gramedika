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
}
