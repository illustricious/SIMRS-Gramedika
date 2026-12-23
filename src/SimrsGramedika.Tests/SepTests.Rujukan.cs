using SimrsGramedika.Data.Bridging;

namespace SimrsGramedika.Tests;

/// <summary>Rujukan keluar dan program PRB, memakai database dan server tiruan yang sama dengan SEP.</summary>
public partial class SepTests
{
    private static BpjsClient KlienBpjs(Bpjs server) => new(Setelan(), new HttpClient(server));

    [FixtureFact]
    public async Task RujukanKeluar_SimpanGantiHapus()
    {
        var (db, d, _) = await KontrolAsync();
        await using var tutup = db;
        await db.ExecAsync("INSERT IGNORE INTO dokter(kd_dokter) VALUES('D1')");
        var nomor = NomorSurat(d, "R");
        var bpjs = new Bpjs
        {
            Jawab =
            {
                ["POST /Rujukan/2.0/insert"] = () => $$$$"""{"metaData":{"code":"200"},"response":{"rujukan":{"noRujukan":"{{{{nomor}}}}"}}}""",
                ["PUT /Rujukan/2.0/Update"] = () => Tolak("Sudah dipakai"), ["DELETE /Rujukan/delete"] = () => Terima,
            },
        };
        var layanan = new RujukanBpjsService(Setelan(), "PETUGAS 0001", KlienBpjs(bpjs));
        var r = (await layanan.MuatSepAsync(Nomor(d))) with
        {
            TanggalRujukan = Senin, TanggalKunjungan = Senin.AddDays(2), KodePpk = "0101R002", NamaPpk = "RS TUJUAN", Catatan = "uji",
            KodePoli = "INT", NamaPoli = "PENYAKIT DALAM",
        };
        Assert.Equal(nomor, await layanan.SimpanAsync(r));
        var kirim = Request(bpjs.Permintaan[^1].Isi).GetProperty("t_rujukan");
        Assert.Equal((Nomor(d), "0", "2"), (kirim.GetProperty("noSep").GetString(), kirim.GetProperty("tipeRujukan").GetString(),
            kirim.GetProperty("jnsPelayanan").GetString()));
        Assert.Equal("RS TUJUAN", await db.StrAsync("SELECT rujuk_ke FROM rujuk WHERE no_rujuk=@p0", nomor));

        var lama = RujukanBpjsService.DariBaris(Assert.Single(await layanan.DaftarAsync(Senin, Senin, nomor)));
        await Assert.ThrowsAsync<BpjsException>(() => layanan.UbahAsync(lama with { Catatan = "diubah" }));
        Assert.Equal("uji", await db.StrAsync("SELECT catatan FROM bridging_rujukan_bpjs WHERE no_rujukan=@p0", nomor));

        await layanan.HapusAsync(nomor);
        Assert.Equal(0, await db.CountAsync("SELECT (SELECT COUNT(*) FROM bridging_rujukan_bpjs WHERE no_rujukan=@p0)+(SELECT COUNT(*) FROM rujuk WHERE no_rujuk=@p0)", nomor));
    }

    [FixtureFact]
    public async Task Prb_SimpanGantiHapusBesertaObat()
    {
        var (db, d, _) = await KontrolAsync();
        await using var tutup = db;
        var nomor = "P" + d.NoKartu[^6..];
        var bpjs = new Bpjs
        {
            Jawab =
            {
                ["POST /PRB/insert"] = () => Jawaban("noSRB", nomor), ["PUT /PRB/Update"] = () => Terima, ["DELETE /PRB/Delete"] = () => Terima,
            },
        };
        var layanan = new PrbService(Setelan(), KlienBpjs(bpjs));
        var p = (await layanan.MuatSepAsync(Nomor(d))) with
        {
            Tanggal = Senin, KodeProgram = "01", NamaProgram = "Diabetes Mellitus", KodeDpjp = "1234", NamaDpjp = "DOKTER UJI",
            Keterangan = "uji", Saran = "kontrol", Obat = [new("00001", "OBAT UJI", "30", "1", "1")],
        };
        Assert.Equal(nomor, await layanan.SimpanAsync(p));
        var obat = Request(bpjs.Permintaan[^1].Isi).GetProperty("t_prb").GetProperty("obat")[0];
        Assert.Equal(("00001", "30"), (obat.GetProperty("kdObat").GetString(), obat.GetProperty("jmlObat").GetString()));

        var lama = await layanan.DariBarisAsync(Assert.Single(await layanan.DaftarAsync(Senin, Senin, nomor)));
        Assert.Equal("30", Assert.Single(lama.Obat).Jumlah);
        await layanan.UbahAsync(lama with { Saran = "baru", Obat = [] });
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM bridging_srb_bpjs_obat WHERE no_srb=@p0", nomor));
        await layanan.HapusAsync(lama);
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM bridging_srb_bpjs WHERE no_srb=@p0", nomor));
    }
}
