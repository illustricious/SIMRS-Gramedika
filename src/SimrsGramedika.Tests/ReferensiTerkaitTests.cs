using SimrsGramedika.Config;
using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class ReferensiTerkaitTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_REFERENSI_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_referensi_fixture.";
        }
    }

    [FixtureFact]
    public async Task SemuaDaftarTerbukaDanSampahAman()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_referensi_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_REFERENSI_FIXTURE_PORT")!),
        };
        var repo = new MasterRepository(settings);
        foreach (var spec in ReferensiTerkait.Tiles.Values.SelectMany(s => s))
        {
            await repo.ListAsync(spec, "");
            foreach (var f in spec.Fields.Where(f => f.Kind == FieldKind.Lookup)) await repo.LookupAsync(f.LookupSql!);
        }

        await using var db = await Db.OpenAsync(settings);
        var s = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
        string poli = "P" + s, rek = "Z" + s, anak = "Y" + s;
        await db.ExecAsync("INSERT INTO poliklinik(kd_poli,nm_poli,registrasi,registrasilama,status) VALUES(@p0,'Uji',0,0,'0')", poli);
        var sampah = ReferensiTerkait.Tiles["btnTindakanRalan"].Single(x => x.Title == "Data Sampah Poliklinik");
        var kunci = new Dictionary<string, object?> { ["kd_poli"] = poli };
        Assert.Single(await repo.ListAsync(sampah, poli));
        await repo.RunActionAsync(sampah.Actions.Single(), kunci, "uji");
        Assert.Empty(await repo.ListAsync(sampah, poli));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(sampah, kunci));
        await db.ExecAsync("UPDATE poliklinik SET status='0' WHERE kd_poli=@p0", poli);
        await repo.DeleteAsync(sampah, kunci);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM poliklinik WHERE kd_poli=@p0", poli));

        // Sub rekening dan penolakan hapus data yang masih dirujuk.
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES(@p0,'Induk'),(@p1,'Anak')", rek, anak);
        var sub = ReferensiTerkait.Tiles["btnRekening"][0];
        await repo.SaveAsync(sub, new() { ["kd_rek2"] = anak, ["kd_rek"] = rek }, null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReferensiTerkait.TolakBilaDirujukAsync(db, "rekening", "kd_rek", anak));
        await repo.DeleteAsync(sub, new() { ["kd_rek2"] = anak });
        await ReferensiTerkait.TolakBilaDirujukAsync(db, "rekening", "kd_rek", anak);

        // Akun & template: simpan pengaturan satu baris lalu hapus.
        var ranap2 = ReferensiTerkait.Tiles["btnPengaturanRekening"].Single(x => x.Table == "set_akun_ranap2");
        await db.ExecAsync("DELETE FROM set_akun_ranap2");
        var akun = ranap2.Fields.ToDictionary(f => f.Column, f => (object?)rek);
        akun["Harian_Ranap"] = "";
        await repo.SaveAsync(ranap2, akun, null);
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM set_akun_ranap2 WHERE Harian_Ranap IS NULL"));
        akun["Sisa_Uang_Muka_Ranap"] = "";
        await Assert.ThrowsAsync<ArgumentException>(() => repo.SaveAsync(ranap2, akun, null));
        await repo.DeleteSingletonAsync(ranap2);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM set_akun_ranap2"));

        var instansi = ReferensiTerkait.Tiles["btnSetupAplikasi"][0];
        await repo.SaveAsync(instansi, new() { ["nama_instansi"] = "RS " + s, ["kontak"] = "-", ["email"] = "-", ["aktifkan"] = "No" }, null);
        await repo.DeleteAsync(instansi, new() { ["nama_instansi"] = "RS " + s });

        // Sandi perusahaan terbaca dengan kunci Khanza.
        await db.ExecAsync("INSERT INTO perusahaan_pasien(kode_perusahaan,nama_perusahaan) VALUES(@p0,'PT Uji')", "PT" + s);
        await repo.SaveAsync(ReferensiTerkait.Tiles["btnPerusahaan"][0], new() { ["kode_perusahaan"] = "PT" + s, ["password"] = "rahasia" }, null);
        Assert.Equal("rahasia", await db.StrAsync("SELECT CAST(AES_DECRYPT(password,'windi') AS CHAR) FROM password_perusahaan_pasien WHERE kode_perusahaan=@p0", "PT" + s));
    }
}
