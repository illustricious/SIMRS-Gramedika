using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.Data.Utd;

namespace SimrsGramedika.Tests;

public sealed class UtdTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_UTD_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_utd_fixture.";
        }
    }

    [FixtureFact]
    public async Task DonorCekalPisahDanBhpRusak()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_utd_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_UTD_FIXTURE_PORT")!),
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var s = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
        string nip = "U" + s, pendonor = "P" + s, obat = "O" + s, barang = "B" + s, komp = "K" + s[..3];
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES(@p0,'Analis','1')", nip);
        await db.ExecAsync("INSERT INTO utd_pendonor(no_pendonor,nama,golongan_darah,resus) VALUES(@p0,'Donor Uji','O','(+)')", pendonor);
        await db.ExecAsync("INSERT INTO databarang(kode_brng,nama_brng) VALUES(@p0,'Kantong Darah')", obat);
        await db.ExecAsync("INSERT INTO ipsrsbarang(kode_brng,nama_brng) VALUES(@p0,'Kapas')", barang);
        await db.ExecAsync("INSERT INTO utd_stok_medis(kode_brng,stok,hargaterakhir) VALUES(@p0,10,1000)", obat);
        await db.ExecAsync("INSERT INTO utd_stok_penunjang(kode_brng,stok,hargaterakhir) VALUES(@p0,10,500)", barang);
        await db.ExecAsync("INSERT INTO utd_komponen_darah(kode,nama,lama) VALUES(@p0,'PRC',35)", komp);
        var svc = new UtdService(settings, new AuthenticatedUser
        {
            UserId = nip,
            Permissions = new HashSet<string> { "utd_donor", "utd_cekal_darah", "utd_pemisahan_darah", "utd_medis_rusak", "utd_penunjang_rusak" },
        });
        var hari = DateTime.Today;
        async Task<double> Stok(string tabel, string kode) => Convert.ToDouble(await db.ScalarAsync($"SELECT stok FROM {tabel} WHERE kode_brng=@p0", kode));
        var d = new UtdDonorData(pendonor, hari, "Pagi", "120/80", 1, "SB", "DS", "Dalam Gedung", nip, "Negatif", "Negatif", "Negatif", "Negatif", "Negatif", nip);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanDonorAsync(null, d, [new(obat, 11)], []));
        var no = await svc.SimpanDonorAsync(null, d, [new(obat, 2)], [new(barang, 3)]);
        Assert.StartsWith(hari.ToString("yyyy/MM") + "/UTD", no);
        Assert.Equal((8d, 7d), (await Stok("utd_stok_medis", obat), await Stok("utd_stok_penunjang", barang)));
        await svc.SimpanDonorAsync(no, d, [new(obat, 1)], []);
        Assert.Equal((9d, 10d), (await Stok("utd_stok_medis", obat), await Stok("utd_stok_penunjang", barang)));

        // Reaktif tidak boleh dipisah.
        var reaktif = await svc.SimpanDonorAsync(null, d with { Hiv = "Positif" }, [], []);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.PisahAsync(reaktif, hari, "Pagi", nip, [komp], [], []));

        await svc.PisahAsync(no, hari, "Pagi", nip, [komp], [new(obat, 1)], []);
        var kantong = komp + no;
        var stok = await db.FirstAsync("SELECT status,golongan_darah,tanggal_kadaluarsa FROM utd_stok_darah WHERE no_kantong=@p0", kantong);
        Assert.Equal(("Ada", "O"), (stok!.S("status"), stok.S("golongan_darah")));
        Assert.Equal(hari.AddDays(35), stok.Dt("tanggal_kadaluarsa"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.HapusDonorAsync(no));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SimpanDonorAsync(no, d with { Hbsag = "Positif" }, [], []));
        var spec = MenuNRSpecs.Masters["btnUTDStokDarah"];
        var repo = new MasterRepository(settings);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(spec, new() { ["no_kantong"] = kantong }));

        Assert.Equal(1, await svc.CekalSimpanAsync(no, hari, "Pagi", nip, "Uji ulang reaktif"));
        Assert.Equal("Cekal", await db.StrAsync("SELECT status FROM utd_donor WHERE no_donor=@p0", no));
        await svc.CekalHapusAsync(no);

        await db.ExecAsync("UPDATE utd_stok_darah SET status='Diambil' WHERE no_kantong=@p0", kantong);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.PisahHapusAsync(no));
        await db.ExecAsync("UPDATE utd_stok_darah SET status='Ada' WHERE no_kantong=@p0", kantong);
        await svc.PisahHapusAsync(no);
        Assert.Equal((0, 9d), (await db.CountAsync("SELECT COUNT(*) FROM utd_stok_darah WHERE no_kantong=@p0", kantong), await Stok("utd_stok_medis", obat)));
        await svc.HapusDonorAsync(no);
        Assert.Equal(10d, await Stok("utd_stok_medis", obat));
        Assert.Single(await svc.DonorAsync(hari, hari, reaktif));

        // BHP rusak
        foreach (var (medis, tabel, kode) in new[] { (true, "utd_stok_medis", obat), (false, "utd_stok_penunjang", barang) })
        {
            await svc.RusakSimpanAsync(medis, [new(kode, 4)], nip, DateTime.Now, "Pecah");
            Assert.Equal(6d, await Stok(tabel, kode));
            var r = Assert.Single(await svc.RusakAsync(medis, hari, hari, kode));
            await svc.RusakHapusAsync(medis, kode, nip, r.Dt("tanggal") ?? default);
            Assert.Equal(10d, await Stok(tabel, kode));
        }

        // Penyerahan darah
        await db.ExecAsync("UPDATE utd_komponen_darah SET total=250000,jasa_sarana=250000 WHERE kode=@p0", komp);
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES(@p0,'Kas'),(@p1,'Darah')", "R1" + s, "R2" + s);
        await db.ExecAsync("INSERT INTO akun_bayar(nama_bayar,kd_rek,ppn) VALUES(@p0,@p1,0)", "Kas " + s, "R1" + s);
        await db.ExecAsync("DELETE FROM set_akun");
        await db.ExecAsync("INSERT INTO set_akun(Penyerahan_Darah) VALUES(@p0)", "R2" + s);
        await db.ExecAsync("DELETE FROM set_nota");
        await db.ExecAsync("INSERT INTO set_nota(verifikasi_penyerahan_darah_di_kasir) VALUES('No')");
        var bag = "H" + s;
        await db.ExecAsync("INSERT INTO utd_stok_darah(no_kantong,kode_komponen,golongan_darah,resus,tanggal_aftap,tanggal_kadaluarsa,asal_darah,status) VALUES(@p0,@p1,'O','(+)',@p2,@p3,'Hibah','Ada')",
            bag, komp, hari, hari.AddDays(10));
        var serah = new UtdPenyerahanService(settings, new AuthenticatedUser { UserId = nip, Permissions = new HashSet<string> { "utd_penyerahan_darah" } });
        var x = new UtdPenyerahan(hari, "Pagi", nip, nip, "RS lain", "Kas " + s, "Keluarga", "Jalan", 11, [bag], [new(obat, 2)], []);
        await Assert.ThrowsAsync<InvalidOperationException>(() => serah.SimpanAsync(x with { Tanggal = hari.AddDays(11) }));
        decimal Kredit(string nota) => Convert.ToDecimal(db.ScalarAsync(
            "SELECT IFNULL(SUM(kredit-debet),0) FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal IN (SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", "R2" + s, nota).Result);
        async Task<string> Bag() => await db.StrAsync("SELECT status FROM utd_stok_darah WHERE no_kantong=@p0", bag);

        var nota = await serah.SimpanAsync(x);
        Assert.StartsWith(hari.ToString("yyyy/MM") + "/PD", nota);
        Assert.Equal(("Diambil", 8d, 250000m), (await Bag(), await Stok("utd_stok_medis", obat), Kredit(nota)));
        Assert.Single(await serah.DaftarAsync(hari, hari, nota));
        await serah.BatalAsync(nota);
        Assert.Equal(("Ada", 10d, 0m), (await Bag(), await Stok("utd_stok_medis", obat), Kredit(nota)));

        // Verifikasi kasir: stok dan jurnal baru saat diverifikasi.
        await db.ExecAsync("UPDATE set_nota SET verifikasi_penyerahan_darah_di_kasir='Yes'");
        var tunda = await serah.SimpanAsync(x);
        Assert.Equal((10d, 0m), (await Stok("utd_stok_medis", obat), Kredit(tunda)));
        await serah.VerifikasiAsync(tunda);
        await Assert.ThrowsAsync<InvalidOperationException>(() => serah.VerifikasiAsync(tunda));
        Assert.Equal((8d, 250000m), (await Stok("utd_stok_medis", obat), Kredit(tunda)));
        await serah.BatalAsync(tunda);
        Assert.Equal(("Ada", 10d, 0), (await Bag(), await Stok("utd_stok_medis", obat), await db.CountAsync("SELECT COUNT(*) FROM tagihan_sadewa WHERE no_nota=@p0", tunda)));
    }
}
