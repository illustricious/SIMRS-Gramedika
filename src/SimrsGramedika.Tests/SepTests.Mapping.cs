using SimrsGramedika.Data.Bridging;

namespace SimrsGramedika.Tests;

/// <summary>Mapping VClaim, rujukan khusus, dan monitoring klaim.</summary>
public partial class SepTests
{
    [FixtureFact]
    public async Task MappingPoli_TolakKodeBpjsGanda()
    {
        var (db, _, _) = await KontrolAsync();
        await using var tutup = db;
        await db.ExecAsync("INSERT IGNORE INTO poliklinik(kd_poli,nm_poli) VALUES('MP1','UNIT SATU'),('MP2','UNIT DUA')");
        await db.ExecAsync("DELETE FROM maping_poli_bpjs WHERE kd_poli_rs IN ('MP1','MP2') OR kd_poli_bpjs='ZZ1'");
        var layanan = new MappingBpjsService(Setelan(), dokter: false);
        await layanan.SimpanAsync("MP1", "ZZ1", "POLI UJI");
        await Assert.ThrowsAsync<InvalidOperationException>(() => layanan.SimpanAsync("MP2", "ZZ1", "POLI UJI"));
        await layanan.SimpanAsync("MP2", "ZZ1", "POLI UJI", lama: "MP1");
        Assert.Equal("MP2", await db.StrAsync("SELECT kd_poli_rs FROM maping_poli_bpjs WHERE kd_poli_bpjs='ZZ1'"));
        await layanan.HapusAsync("MP2");
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM maping_poli_bpjs WHERE kd_poli_bpjs='ZZ1'"));
    }

    [FixtureFact]
    public async Task RujukanKhusus_SimpanHapus_DanKlaim()
    {
        var (db, d, _) = await KontrolAsync();
        await using var tutup = db;
        var nomor = NomorSurat(d, "K");
        await db.ExecAsync("INSERT INTO bridging_rujukan_bpjs(no_sep,no_rujukan,tglRujukan) VALUES(@p0,@p1,@p2)", Nomor(d), nomor, Senin.ToDateTime(TimeOnly.MinValue));
        var bpjs = new Bpjs
        {
            Jawab =
            {
                ["POST /Rujukan/Khusus/insert"] = () => """{"metaData":{"code":"200"},"response":{"rujukan":{"tglrujukan_awal":"2026-03-02","tglrujukan_berakhir":"2026-05-30"}}}""",
                ["GET /Rujukan/Khusus/List"] = () => $$$$"""{"metaData":{"code":"200"},"response":{"rujukan":[{"idrujukan":"77","norujukan":"{{{{nomor}}}}"}]}}""",
                ["DELETE /Rujukan/Khusus/delete"] = () => Terima,
                ["GET /Monitoring/Klaim"] = () => $$$$"""{"metaData":{"code":"200"},"response":{"klaim":[{"noSEP":"{{{{Nomor(d)}}}}","status":"Klaim","biaya":{"bySetujui":"100","byTarifRS":"60","byTopup":"10"}}]}}""",
            },
        };
        var layanan = new RujukanKhususService(Setelan(), "PETUGAS01", KlienBpjs(bpjs));
        await layanan.SimpanAsync(nomor, [new("E11", "DM"), new("I10", "HT")], []);
        Assert.Equal("P;E11", System.Text.Json.JsonDocument.Parse(bpjs.Permintaan[^1].Isi).RootElement.GetProperty("diagnosa")[0].GetProperty("kode").GetString());
        Assert.Equal(2, await db.CountAsync("SELECT COUNT(*) FROM bridging_rujukan_bpjs_khusus_diagnosa WHERE no_rujukan=@p0", nomor));
        await layanan.HapusAsync(nomor);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM bridging_rujukan_bpjs_khusus WHERE no_rujukan=@p0", nomor));

        var tglSep = DateOnly.FromDateTime((await db.FirstAsync("SELECT tglsep FROM bridging_sep WHERE no_sep=@p0", Nomor(d)))!.Dt("tglsep")!.Value);
        var klaim = await new MonitoringKlaimService(Setelan(), KlienBpjs(bpjs)).CariAsync(tglSep, tglSep, 1, 3, Nomor(d));
        Assert.Equal(30d, Assert.Single(klaim).D("selisih"));
    }
}
