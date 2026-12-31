using SimrsGramedika.Config;
using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class SuratPersetujuanTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_SURAT_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema penuh simrs_surat_fixture.";
        }
    }

    [Fact]
    public void SemuaSuratPersetujuanBisaDisimpan_TanpaKolomKunciGanda()
    {
        Assert.Equal(18, MenuPSuratPersetujuan.All.Count);
        foreach (var (tombol, spec) in MenuPSuratPersetujuan.All)
        {
            Assert.True(spec.CanInsert && spec.CanEdit && spec.CanDelete, tombol);
            Assert.Single(spec.Fields, f => f.Key);
            Assert.Equal(spec.Fields.Count(), spec.Fields.Select(f => f.Column).Distinct().Count());
        }
    }

    private static object? Nilai(MasterField f, Dictionary<string, string> lookup) => f.Kind switch
    {
        FieldKind.Date or FieldKind.DateTime => DateTime.Today,
        FieldKind.Choice => f.Choices![0],
        FieldKind.Lookup => lookup[f.Column],
        FieldKind.Number => 1.0,
        FieldKind.Integer => 1,
        _ => "x",
    };

    [FixtureFact]
    public async Task SimpanUbahHapus_SemuaSurat_DanDpjpIkutTercatat()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_surat_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_SURAT_FIXTURE_PORT")!) };
        await using (var db = await Db.OpenAsync(settings))
        {
            await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
            await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES('RM1','Pasien Uji')");
            await db.ExecAsync("INSERT INTO reg_periksa(no_reg,no_rawat,tgl_registrasi,jam_reg,no_rkm_medis) VALUES('001','2026/01/01/000001',CURDATE(),'08:00:00','RM1')");
            await db.ExecAsync("INSERT INTO dokter(kd_dokter,nm_dokter,status) VALUES('D1','Dokter Uji','1')");
            await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES('P1','Petugas Uji','1')");
            await db.ExecAsync("INSERT INTO pegawai(id,nik,nama,stts_aktif) VALUES(1,'N1','Pegawai Uji','AKTIF')");
            await db.ExecAsync("INSERT INTO master_menolak_anjuran_medis(kode_penolakan,nama_penolakan) VALUES('K1','Alasan Uji')");
            await db.ExecAsync("INSERT INTO bangsal(kd_bangsal,nm_bangsal,status) VALUES('B1','Bangsal Uji','1')");
        }
        var lookup = new Dictionary<string, string> { ["no_rawat"] = "2026/01/01/000001", ["kd_dokter"] = "D1", ["nip"] = "P1", ["kd_bangsal"] = "B1", ["nik"] = "N1", ["kode_penolakan"] = "K1" };
        var repo = new MasterRepository(settings);

        foreach (var (tombol, spec) in MenuPSuratPersetujuan.All)
        {
            var keyField = spec.Fields.Single(f => f.Key);
            var data = spec.Fields.Where(f => !f.Key).ToDictionary(f => f.Column, f => Nilai(f, lookup));
            var kunci = await repo.SaveAsync(spec, data, null) ?? await repo.NextKeyAsync(spec);
            var daftar = await repo.ListAsync(spec, "", DateTime.Today, DateTime.Today);
            Assert.True(daftar.Count == 1, $"{tombol}: daftar {daftar.Count}");
            var no = daftar[0].S(keyField.Column);
            Assert.Matches(@"^[A-Z]+\d{8}\d{3,4}$", no);

            var ubah = new Dictionary<string, object?>(data) { [keyField.Column] = no };
            var teks = spec.Fields.FirstOrDefault(f => f.Kind == FieldKind.Text && f.MaxLen >= 2 && f.Column is not "nip");
            if (teks is not null) ubah[teks.Column] = "yy";
            await repo.SaveAsync(spec, ubah, new() { [keyField.Column] = no });

            if (tombol is "btnSuratPernyataanMemilihDPJP" or "btnSuratPermintaanSecondOpinion")
                Assert.Equal(1, await CountAsync(settings, "SELECT COUNT(*) FROM dpjp_ranap WHERE no_rawat='2026/01/01/000001' AND kd_dokter='D1'"));

            // Antrean tanda tangan: satu baris berisi surat ini, menggantikan antrean sebelumnya.
            var aksi = Assert.Single(spec.Actions);
            await repo.RunActionAsync(aksi, new() { [keyField.Column] = no });
            await repo.RunActionAsync(aksi, new() { [keyField.Column] = no });
            var antrean = System.Text.RegularExpressions.Regex.Match(aksi.Sql, @"INSERT INTO (\w+)").Groups[1].Value;
            Assert.Equal(1, await CountAsync(settings, $"SELECT COUNT(*) FROM {antrean} WHERE no_rawat='2026/01/01/000001'"));

            await repo.DeleteAsync(spec, new() { [keyField.Column] = no });
            Assert.Empty(await repo.ListAsync(spec, "", DateTime.Today, DateTime.Today));
        }
        Assert.Equal(0, await CountAsync(settings, "SELECT COUNT(*) FROM dpjp_ranap"));
    }

    [Fact]
    public void Naranjo_SkorDanKategoriSepertiJava()
    {
        var kosong = Enumerable.Repeat("-", 10).ToArray();
        Assert.Equal((0, "-"), (MesoSpecs.HitungNaranjo(kosong).Total, MesoSpecs.HitungNaranjo(kosong).Kategori));
        string[] maksimum = ["Ya", "Ya", "Ya", "Ya", "Tidak", "Tidak", "Ya", "Ya", "Ya", "Ya"];
        Assert.Equal((13, "Highly Probable"), (MesoSpecs.HitungNaranjo(maksimum).Total, MesoSpecs.HitungNaranjo(maksimum).Kategori));
        string[] minus = ["-", "Tidak", "-", "-", "Ya", "-", "-", "-", "-", "-"];
        Assert.Equal((-2, "Doubtful"), (MesoSpecs.HitungNaranjo(minus).Total, MesoSpecs.HitungNaranjo(minus).Kategori));
    }

    [FixtureFact]
    public async Task Meso_SimpanDenganSkorDanObat_HanyaPelaporYangBolehMengubah()
    {
        var settings = new DatabaseSettings { Host = "127.0.0.1", Database = "simrs_surat_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_SURAT_FIXTURE_PORT")!) };
        await using (var db = await Db.OpenAsync(settings))
        {
            await db.ExecAsync("SET SESSION sql_mode='',FOREIGN_KEY_CHECKS=0");
            await db.ExecAsync("INSERT INTO pasien(no_rkm_medis,nm_pasien) VALUES('RM9','Pasien Meso')");
            await db.ExecAsync("INSERT INTO reg_periksa(no_reg,no_rawat,tgl_registrasi,jam_reg,no_rkm_medis) VALUES('009','2026/01/01/000009',CURDATE(),'00:00:00','RM9')");
            // Tanpa sesi login kode pengguna adalah "-".
            await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES('-','Pelapor Uji','1'),('P9','Petugas Lain','1')");
        }
        var repo = new MasterRepository(settings);
        var data = MesoSpecs.Laporan.Fields.Where(f => !f.Key).ToDictionary(f => f.Column, f => f.Kind switch
        {
            FieldKind.Date => (object?)DateTime.Today,
            FieldKind.DateTime => DateTime.Now,
            FieldKind.Choice => f.Choices![0],
            _ => "x",
        });
        (data["no_rawat"], data["nip"], data["naranjo_2"]) = ("2026/01/01/000009", "-", "Ya");

        var no = (await repo.SaveAsync(MesoSpecs.Laporan, data, null))!;
        Assert.Matches(@"^ESO\d{8}001$", no);
        Assert.Equal(1, await CountAsync(settings, "SELECT COUNT(*) FROM laporan_meso WHERE skor_naranjo_2=2 AND skor_naranjo=2 AND kategori_naranjo='Possible'"));

        var obat = new Dictionary<string, object?>
        {
            ["no_laporan"] = no, ["nama_obat"] = "Obat Uji", ["bentuk_sediaan"] = "Tablet", ["obat_jkn"] = "Ya", ["no_batch"] = "",
            ["obat_dicurigai"] = "Ya", ["cara"] = "Oral", ["dosis_waktu"] = "3x1", ["tgl_mulai"] = DateTime.Today,
            ["tgl_akhir"] = DateTime.Today, ["indikasi"] = "Uji",
        };
        await repo.SaveAsync(MesoSpecs.Obat, obat, null);
        Assert.Single(await repo.ListAsync(MesoSpecs.Obat, no));

        var kunci = new Dictionary<string, object?> { ["no_laporan"] = no };
        await using (var db = await Db.OpenAsync(settings))
            await db.ExecAsync("UPDATE laporan_meso SET nip='P9' WHERE no_laporan=@p0", no);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(MesoSpecs.Laporan, kunci));
        await using (var db = await Db.OpenAsync(settings))
            await db.ExecAsync("UPDATE laporan_meso SET nip='-',tanggal=NOW()-INTERVAL 3 DAY WHERE no_laporan=@p0", no);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(MesoSpecs.Laporan, kunci));
        await using (var db = await Db.OpenAsync(settings))
            await db.ExecAsync("UPDATE laporan_meso SET tanggal=NOW() WHERE no_laporan=@p0", no);
        await repo.DeleteAsync(MesoSpecs.Laporan, kunci);
        Assert.Equal(0, await CountAsync(settings, "SELECT COUNT(*) FROM laporan_meso"));
    }

    private static async Task<long> CountAsync(DatabaseSettings settings, string sql)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.CountAsync(sql);
    }
}
