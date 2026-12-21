using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class PemberianObatRanapTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_UDD_RANAP_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_udd_ranap_fixture.";
        }
    }

    [FixtureFact]
    public async Task PemberianObatRanapMenulisDetailReturDanMenolakStokKurang()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_udd_ranap_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_UDD_RANAP_FIXTURE_PORT")!),
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var barang = "UD" + suffix;
        var bangsal = "UB" + suffix[..3];
        var noRawat = $"{DateTime.Today:yyyy/MM/dd}/8{suffix[..5]}";
        var rm = "RU" + suffix[..4];
        var tanggal = DateTime.Today;
        await db.ExecAsync("INSERT INTO bangsal(kd_bangsal,nm_bangsal,status) VALUES(@p0,'Depo UDD','1')", bangsal);
        await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES(@p0,'Pasien UDD')", rm);
        await db.ExecAsync("INSERT INTO reg_periksa(no_rawat,no_rkm_medis,status_bayar,kd_pj) VALUES(@p0,@p1,'Belum Bayar','A01')", noRawat, rm);
        await db.ExecAsync("INSERT INTO databarang(kode_brng,nama_brng,kelas1,kelas2,kelas3,utama,vip,vvip,beliluar,karyawan,h_beli,dasar,status) VALUES(@p0,'Obat UDD',1000,2000,3000,4000,5000,6000,7000,8000,500,400,'1')", barang);
        await db.ExecAsync("INSERT INTO stok_obat_pasien(tanggal,jam,no_rawat,kode_brng,jumlah,kd_bangsal,no_batch,no_faktur,aturan_pakai,jam00,jam01,jam02,jam03,jam04,jam05,jam06,jam07,jam08,jam09,jam10,jam11,jam12,jam13,jam14,jam15,jam16,jam17,jam18,jam19,jam20,jam21,jam22,jam23) VALUES(@p0,'08:00:00',@p1,@p2,10,@p3,'','','3x1',"
            + string.Join(",", Enumerable.Repeat("'false'", 24)) + ")", tanggal, noRawat, barang, bangsal);

        var user = new AuthenticatedUser { UserId = "AP1", Permissions = new HashSet<string> { "beri_obat" } };
        var service = new PemberianObatRanapService(settings, user);
        var konteks = await service.KonteksAsync(noRawat);
        var baris = Assert.Single(await service.MuatAsync(noRawat, tanggal));
        Assert.Equal((10d, 10d, 0d), (baris.TotalMasuk, baris.MasukHariIni, baris.TotalKeluar));

        // Tanpa hak akses ditolak.
        await Assert.ThrowsAsync<InvalidOperationException>(() => new PemberianObatRanapService(settings, new AuthenticatedUser()).MuatAsync(noRawat, tanggal));

        // Dosis melebihi stok: ditolak.
        baris.Pagi = 6; baris.Siang = 6;
        await Assert.ThrowsAsync<ArgumentException>(() => service.SimpanAsync(konteks, tanggal, bangsal, "Kelas 1", [baris]));
        Assert.Equal(0, await db.CountAsync("SELECT COUNT(*) FROM detail_pemberian_obat WHERE no_rawat=@p0", noRawat));

        // 2 pagi + 1 siang + 1 malam = 4 pada tarif Kelas 2 (2000).
        baris.Pagi = 2; baris.Siang = 1; baris.Sore = 0; baris.Malam = 1;
        await service.SimpanAsync(konteks, tanggal, bangsal, "Kelas 2", [baris]);
        Assert.Equal((3, 4d, 8000d), (
            await db.CountAsync("SELECT COUNT(*) FROM detail_pemberian_obat WHERE no_rawat=@p0 AND status='Ranap'", noRawat),
            Convert.ToDouble(await db.ScalarAsync("SELECT SUM(jml) FROM detail_pemberian_obat WHERE no_rawat=@p0", noRawat)),
            Convert.ToDouble(await db.ScalarAsync("SELECT SUM(total) FROM detail_pemberian_obat WHERE no_rawat=@p0", noRawat))));
        Assert.Equal(400d, Convert.ToDouble(await db.ScalarAsync("SELECT h_beli FROM detail_pemberian_obat WHERE no_rawat=@p0 AND jam='07:00:00'", noRawat)));

        // Muat ulang: dosis kembali per jendela waktu; simpan ulang menggantikan, bukan menggandakan.
        baris = Assert.Single(await service.MuatAsync(noRawat, tanggal));
        Assert.Equal((2d, 1d, 0d, 1d, 4d), (baris.Pagi, baris.Siang, baris.Sore, baris.Malam, baris.TotalKeluar));
        baris.Siang = 0;
        await service.SimpanAsync(konteks, tanggal, bangsal, "Kelas 2", [baris]);
        Assert.Equal(3d, Convert.ToDouble(await db.ScalarAsync("SELECT SUM(jml) FROM detail_pemberian_obat WHERE no_rawat=@p0", noRawat)));

        // Retur 2 dari sisa 7: stok depo +2, riwayat Simpan. Retur melebihi sisa ditolak.
        baris = Assert.Single(await service.MuatAsync(noRawat, tanggal));
        baris.Retur = 8;
        await Assert.ThrowsAsync<ArgumentException>(() => service.SimpanAsync(konteks, tanggal, bangsal, "Kelas 2", [baris]));
        baris.Retur = 2;
        await service.SimpanAsync(konteks, tanggal, bangsal, "Kelas 2", [baris]);
        Assert.Equal((2d, 2d), (
            Convert.ToDouble(await db.ScalarAsync("SELECT jml FROM returpasien WHERE no_rawat=@p0", noRawat)),
            Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch='' AND no_faktur=''", barang, bangsal))));
        Assert.Equal(("Retur Pasien", "Simpan"), (
            await db.StrAsync("SELECT posisi FROM riwayat_barang_medis WHERE kode_brng=@p0", barang),
            await db.StrAsync("SELECT status FROM riwayat_barang_medis WHERE kode_brng=@p0", barang)));

        // Ganti retur menjadi 3: stok depo jadi 3 (balik 2, tambah 3), tetap satu baris retur.
        baris = Assert.Single(await service.MuatAsync(noRawat, tanggal));
        Assert.Equal(2d, baris.ReturSebelumnya);
        baris.Retur = 3;
        await service.SimpanAsync(konteks, tanggal, bangsal, "Kelas 2", [baris]);
        Assert.Equal((1, 3d, 3d), (
            await db.CountAsync("SELECT COUNT(*) FROM returpasien WHERE no_rawat=@p0", noRawat),
            Convert.ToDouble(await db.ScalarAsync("SELECT jml FROM returpasien WHERE no_rawat=@p0", noRawat)),
            Convert.ToDouble(await db.ScalarAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch='' AND no_faktur=''", barang, bangsal))));

        // Billing sudah dibayar: ditolak.
        await db.ExecAsync("UPDATE reg_periksa SET status_bayar='Sudah Bayar' WHERE no_rawat=@p0", noRawat);
        baris = Assert.Single(await service.MuatAsync(noRawat, tanggal));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SimpanAsync(konteks, tanggal, bangsal, "Kelas 2", [baris]));
    }
}
