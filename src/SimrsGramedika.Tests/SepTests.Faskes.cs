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
}
