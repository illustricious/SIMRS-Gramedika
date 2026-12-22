using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class InventarisAsetTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_INVENTARIS_ASET_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_inventaris_aset_fixture.";
        }
    }

    [FixtureFact]
    public async Task PinjamPerbaikiDanStatusBarang()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_inventaris_aset_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_INVENTARIS_ASET_FIXTURE_PORT")!),
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var s = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
        var nip = "I" + s;
        await db.ExecAsync("INSERT INTO pegawai(nik,nama,stts_aktif) VALUES(@p0,'Teknisi','AKTIF')", nip);
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES(@p0,'Teknisi','1')", nip);
        await db.ExecAsync("INSERT INTO inventaris_produsen(kode_produsen,nama_produsen) VALUES(@p0,'Pabrik')", s);
        await db.ExecAsync("INSERT INTO inventaris_merk(id_merk,nama_merk) VALUES(@p0,@p1)", s, "Merk" + s);
        await db.ExecAsync("INSERT INTO inventaris_kategori(id_kategori,nama_kategori) VALUES(@p0,@p1)", s, "Kat" + s);
        await db.ExecAsync("INSERT INTO inventaris_jenis(id_jenis,nama_jenis) VALUES(@p0,@p1)", s, "Jns" + s);
        await db.ExecAsync("INSERT INTO inventaris_ruang(id_ruang,nama_ruang) VALUES(@p0,@p1)", s, "Ruang" + s);
        var repo = new MasterRepository(settings);
        var m = MenuGSpecs.Masters;
        async Task<string> Status(string no) => await db.StrAsync("SELECT status_barang FROM inventaris WHERE no_inventaris=@p0", no);
        Task Aksi(string tile, string label, Dictionary<string, object?> k, string petugas) =>
            m[tile].Actions.Single(a => a.Label == label).Handler!(settings, k, petugas);

        var barang = (await repo.SaveAsync(m["btnBarangInventaris"], new()
        {
            ["kode_barang"] = "", ["nama_barang"] = "Tensimeter " + s, ["jml_barang"] = 1L, ["kode_produsen"] = s, ["id_merk"] = s,
            ["thn_produksi"] = 2025L, ["isbn"] = "", ["id_kategori"] = s, ["id_jenis"] = s,
        }, null))!;
        Assert.StartsWith("BI", barang);
        var aset = (await repo.SaveAsync(m["btnInventaris"], new()
        {
            ["no_inventaris"] = "", ["kode_barang"] = barang, ["asal_barang"] = "Beli", ["tgl_pengadaan"] = DateTime.Today, ["harga"] = 100d,
            ["status_barang"] = "Ada", ["id_ruang"] = s, ["no_rak"] = "1", ["no_box"] = "1",
        }, null))!;
        Assert.StartsWith("I", aset);
        Assert.Contains(await repo.ListAsync(m["btnBarangInventaris"], s), r => r.S("thn_produksi") == "2025");
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(m["btnBarangInventaris"], new() { ["kode_barang"] = barang }));

        Dictionary<string, object?> pinjam = new() { ["no_inventaris"] = aset, ["peminjam"] = "Poli " + s, ["tlp"] = "-", ["tgl_pinjam"] = DateTime.Today, ["nip"] = nip };
        var kunciPinjam = new Dictionary<string, object?>(pinjam); kunciPinjam.Remove("tlp");
        await repo.SaveAsync(m["btnSirkulasiInventaris"], new(pinjam), null);
        Assert.Equal("Dipinjam", await Status(aset));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(m["btnSirkulasiInventaris"], kunciPinjam));
        await Aksi("btnSirkulasiInventaris", "Kembalikan", kunciPinjam, nip);
        Assert.Equal("Ada", await Status(aset));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Aksi("btnSirkulasiInventaris", "Kembalikan", kunciPinjam, nip));

        var minta = (await repo.SaveAsync(m["btnPermintaanPerbaikanInventaris"], new()
        {
            ["no_permintaan"] = "", ["no_inventaris"] = aset, ["nik"] = nip, ["tanggal"] = DateTime.Now, ["deskripsi_kerusakan"] = "Rusak",
        }, null))!;
        Assert.StartsWith("PPI" + DateTime.Today.ToString("yyyyMMdd"), minta);
        Assert.Equal("Perbaikan", await Status(aset));
        var kunci = new Dictionary<string, object?> { ["no_permintaan"] = minta };
        await repo.SaveAsync(m["btnPerbaikanInventaris"], new()
        {
            ["no_permintaan"] = minta, ["tanggal"] = DateTime.Today, ["uraian_kegiatan"] = "Ganti selang", ["nip"] = nip, ["pelaksana"] = "Teknisi Rumah Sakit",
            ["biaya"] = 10d, ["keterangan"] = "-", ["status"] = "Tidak Bisa Diperbaiki",
        }, null);
        Assert.Equal("Rusak", await Status(aset));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Aksi("btnPermintaanPerbaikanInventaris", "Hapus Permintaan", kunci, nip));
        await repo.DeleteAsync(m["btnPerbaikanInventaris"], kunci);
        Assert.Equal("Perbaikan", await Status(aset));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Aksi("btnPermintaanPerbaikanInventaris", "Hapus Permintaan", kunci, "orang lain"));
        await Aksi("btnPermintaanPerbaikanInventaris", "Hapus Permintaan", kunci, nip);
        Assert.Equal("Ada", await Status(aset));

        await repo.SaveAsync(m["btnPemeliharaanInventaris"], new()
        {
            ["no_inventaris"] = aset, ["tanggal"] = DateTime.Today, ["uraian_kegiatan"] = "Kalibrasi", ["nip"] = nip, ["pelaksana"] = "Pihak ke III",
            ["biaya"] = 5d, ["jenis_pemeliharaan"] = "Running Maintenance",
        }, null);
        Assert.Single(await repo.ListAsync(m["btnPemeliharaanInventaris"], aset, DateTime.Today, DateTime.Today));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(m["btnInventaris"], new() { ["no_inventaris"] = aset }));
    }
}
