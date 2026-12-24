using SimrsGramedika.Data.Bridging;

namespace SimrsGramedika.Tests;

/// <summary>Pendaftaran Mobile JKN dan ketersediaan kamar Aplicare.</summary>
public partial class SepTests
{
    [FixtureFact]
    public async Task PendaftaranJkn_BatalLaluCheckin()
    {
        var (db, d, _) = await KontrolAsync();
        await using var tutup = db;
        var rm = await db.StrAsync("SELECT nomr FROM bridging_sep WHERE no_sep=@p0", Nomor(d));
        var booking = NomorSurat(d, "J")[^12..];
        await db.ExecAsync("""
            INSERT INTO referensi_mobilejkn_bpjs (nobooking,no_rawat,norm,tanggalperiksa,pasienbaru,nomorreferensi,nomorantrean,angkaantrean,
                estimasidilayani,sisakuotajkn,kuotajkn,sisakuotanonjkn,kuotanonjkn,status,validasi,statuskirim)
            VALUES (@p0,@p0,@p1,@p2,'0','REF1','A1','1','0',0,0,0,0,'Belum',NOW(),'Belum')
            """, booking, rm, Senin.ToDateTime(TimeOnly.MinValue));
        var layanan = new MobileJknService(Setelan());
        await layanan.UbahStatusAsync(booking, "Batal");
        Assert.Single(await layanan.PembatalanAsync(DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today), booking == "" ? "" : "REF1"));
        await layanan.UbahStatusAsync(booking, "Checkin");
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM referensi_mobilejkn_bpjs_batal WHERE nobooking=@p0", booking));
        Assert.Equal("Checkin", Assert.Single(await layanan.PendaftaranAsync(Senin, Senin, booking)).S("status"));
    }

    [FixtureFact]
    public async Task Aplicare_GagalKirimTidakMengubahDatabase()
    {
        var (db, _, _) = await KontrolAsync();
        await using var tutup = db;
        await db.ExecAsync("INSERT IGNORE INTO bangsal(kd_bangsal,nm_bangsal,status) VALUES('APL1','RUANG UJI','1')");
        await db.ExecAsync("DELETE FROM aplicare_ketersediaan_kamar WHERE kd_bangsal='APL1'");
        await db.ExecAsync("INSERT IGNORE INTO setting(nama_instansi,kode_ppk,aktifkan) VALUES('RS UJI','0001R001','Yes')");
        var bpjs = new Bpjs { Jawab = { ["POST /rest/bed/create"] = () => Tolak("Kelas tidak dikenal") } };
        var setelan = Setelan();
        foreach (var k in new[] { "URL", "CONSID", "SECRETKEY", "USERKEY" })
            setelan.KhanzaProperties[k + "APIAPLICARE"] = setelan.KhanzaProperties[k + "APIBPJS"];
        var layanan = new AplicareService(setelan, new BpjsClient(setelan, new HttpClient(bpjs)));
        var kamar = new KamarAplicare("VIP", "APL1", "RUANG UJI", "Kelas 1", 4, 2, 0, 0, 2);
        await Assert.ThrowsAsync<BpjsException>(() => layanan.SimpanAsync(kamar));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM aplicare_ketersediaan_kamar WHERE kd_bangsal='APL1'"));
        bpjs.Jawab["POST /rest/bed/create"] = () => Terima;
        await layanan.SimpanAsync(kamar);
        Assert.Equal(1, await db.CountAsync("SELECT COUNT(*) FROM aplicare_ketersediaan_kamar WHERE kd_bangsal='APL1'"));
    }
}
