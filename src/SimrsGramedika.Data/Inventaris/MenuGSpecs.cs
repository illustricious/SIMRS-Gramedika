using SimrsGramedika.Data.Master;

namespace SimrsGramedika.Data.Inventaris;

public static class MenuGSpecs
{
    private static MasterSpec Master(string title, string table, string key, int keyLength, string name, int nameLength,
        params MasterField[] contacts) => new(
        title, table,
        [new(key, "Kode", MaxLen: keyLength, Key: true), new(name, "Nama", MaxLen: nameLength, Required: true), .. contacts],
        $"SELECT * FROM {table} WHERE CONCAT_WS(' ',{string.Join(",", new[] { key, name }.Concat(contacts.Select(c => c.Column)))}) LIKE @p0 ORDER BY {name},{key}",
        [(key, "Kode"), (name, "Nama"), .. contacts.Select(c => (c.Column, c.Label))]);

    public static readonly IReadOnlyDictionary<string, MasterSpec> Masters = new Dictionary<string, MasterSpec>(MenuGFormSpecs.Masters)
    {
        ["btnBarangInventaris"] = MenuGAsetSpecs.Masters["btnBarangInventaris"],
        ["btnInventaris"] = MenuGAsetSpecs.Masters["btnInventaris"],
        ["btnSirkulasiInventaris"] = MenuGAsetSpecs.Masters["btnSirkulasiInventaris"],
        ["btnPermintaanPerbaikanInventaris"] = MenuGAsetSpecs.Masters["btnPermintaanPerbaikanInventaris"],
        ["btnPerbaikanInventaris"] = MenuGAsetSpecs.Masters["btnPerbaikanInventaris"],
        ["btnPemeliharaanInventaris"] = MenuGAsetSpecs.Masters["btnPemeliharaanInventaris"],
        ["btnPengajuanAsetInventaris"] = MenuGAsetSpecs.Masters["btnPengajuanAsetInventaris"],
        ["btnJenisInventaris"] = Master("Jenis Inventaris", "inventaris_jenis", "id_jenis", 10, "nama_jenis", 40)
            with { CanDelete = false, Hint = "Jenis inventaris dapat terkait dengan akun aset." },
        ["btnKategoriInventaris"] = Master("Kategori Inventaris", "inventaris_kategori", "id_kategori", 10, "nama_kategori", 40),
        ["btnMerkInventaris"] = Master("Merk Inventaris", "inventaris_merk", "id_merk", 10, "nama_merk", 40),
        ["btnRuangInventaris"] = Master("Ruang Inventaris", "inventaris_ruang", "id_ruang", 5, "nama_ruang", 40)
            with { CanDelete = false, Hint = "Ruang inventaris dapat terkait dengan riwayat peminjaman berkas." },
        ["btnProdusenInventaris"] = Master("Produsen Inventaris", "inventaris_produsen", "kode_produsen", 10, "nama_produsen", 40,
            new("alamat_produsen", "Alamat", MaxLen: 70), new("no_telp", "Telepon", MaxLen: 13),
            new("email", "Email", MaxLen: 25), new("website_produsen", "Situs Web", MaxLen: 30)),
        ["btnSuplierInventaris"] = Master("Suplier Aset/Inventaris", "inventaris_suplier", "kode_suplier", 5, "nama_suplier", 50,
            new("alamat", "Alamat", MaxLen: 50), new("kota", "Kota", MaxLen: 20), new("no_telp", "Telepon", MaxLen: 13),
            new("nama_bank", "Bank", MaxLen: 30), new("rekening", "No. Rekening", MaxLen: 20)),
    };

    public static readonly IReadOnlyDictionary<string, ReportSpec> Reports = new Dictionary<string, ReportSpec>(MenuGReportSpecs.Reports)
    {
    };
}
