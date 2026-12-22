using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Master;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Tests;

public sealed class AsetPengadaanTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_PENGADAAN_ASET_FIXTURE_PORT"), out _))
                Skip = "Memerlukan skema sintetis simrs_pengadaan_aset_fixture.";
        }
    }

    [FixtureFact]
    public async Task FakturAsetBerjurnalCssdDanPengajuan()
    {
        var settings = new DatabaseSettings
        {
            Host = "127.0.0.1", Database = "simrs_pengadaan_aset_fixture", User = "root",
            Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_PENGADAAN_ASET_FIXTURE_PORT")!),
        };
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        var s = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
        string nip = "A" + s, sup = "S" + s, brg = "B" + s, jns = "J" + s, inv = "V" + s;
        string aset = "X1" + s, kas = "X2" + s, hutang = "X3" + s, hibahRek = "X4" + s, ppnRek = "X5" + s;
        await db.ExecAsync("INSERT INTO pegawai(nik,nama,stts_aktif) VALUES(@p0,'Gudang','AKTIF')", nip);
        await db.ExecAsync("INSERT INTO petugas(nip,nama,status) VALUES(@p0,'Gudang','1')", nip);
        await db.ExecAsync("INSERT INTO rekening(kd_rek,nm_rek) VALUES(@p0,'Aset'),(@p1,'Kas'),(@p2,'Hutang'),(@p3,'Hibah'),(@p4,'PPN')", aset, kas, hutang, hibahRek, ppnRek);
        await db.ExecAsync("DELETE FROM set_akun");
        await db.ExecAsync("INSERT INTO set_akun(PPN_Masukan,Kontra_Penerimaan_AsetInventaris,Kontra_Hibah_Aset) VALUES(@p0,@p1,@p2)", ppnRek, hutang, hibahRek);
        await db.ExecAsync("INSERT INTO akun_bayar(nama_bayar,kd_rek,ppn) VALUES(@p0,@p1,0)", "Kas " + s, kas);
        await db.ExecAsync("INSERT INTO akun_aset_inventaris(kd_rek,id_jenis) VALUES(@p0,@p1)", aset, jns);
        await db.ExecAsync("INSERT INTO inventaris_barang(kode_barang,nama_barang,id_jenis) VALUES(@p0,'Kursi',@p1)", brg, jns);
        await db.ExecAsync("INSERT INTO inventaris_suplier(kode_suplier,nama_suplier) VALUES(@p0,'Suplier')", sup);
        await db.ExecAsync("INSERT INTO pemberihibah(kode_pemberi,nama_pemberi) VALUES(@p0,'Dinas')", sup);
        var user = new AuthenticatedUser { UserId = nip, Permissions = new HashSet<string> { "pengadaan_aset_inventaris", "penerimaan_aset_inventaris", "hibah_aset_inventaris", "sirkulasi_cssd" } };
        var hari = DateTime.Today;
        decimal Saldo(string rek, string no) => Convert.ToDecimal(db.ScalarAsync(
            "SELECT IFNULL(SUM(debet-kredit),0) FROM detailjurnal WHERE kd_rek=@p0 AND no_jurnal IN (SELECT no_jurnal FROM jurnal WHERE no_bukti=@p1)", rek, no).Result);
        AsetFaktur F(double dis = 0, double ppn = 0, double meterai = 0) =>
            new(hari, sup, nip, aset, [new(brg, 2, 1000, dis)], ppn, meterai, "Kas " + s, "PO-" + s);

        var beli = new AsetPengadaanService(settings, user, JenisPengadaanAset.Pembelian);
        await Assert.ThrowsAsync<ArgumentException>(() => beli.SimpanAsync(F() with { Baris = [] }));
        Assert.Single(await beli.BarangAsync(aset, ""));
        var a = await beli.SimpanAsync(F(10, 11, 100));
        Assert.StartsWith("PA" + hari.ToString("yyyyMMdd"), a);
        // 2000 - 10% = 1800; PPN 11% = 198; meterai 100 -> aset 1900, PPN 198, kas 2098
        Assert.Equal((1900m, 198m, -2098m), (Saldo(aset, a), Saldo(ppnRek, a), Saldo(kas, a)));
        Assert.Contains(await beli.DaftarAsync(hari, hari, a), r => r.S("no") == a && r.D("nilai") == 2098);
        await beli.BatalAsync(a);
        Assert.Equal((0m, 0m, 0), (Saldo(aset, a), Saldo(kas, a), await db.CountAsync("SELECT COUNT(*) FROM inventaris_detail_beli WHERE no_faktur=@p0", a)));

        var terima = new AsetPengadaanService(settings, user, JenisPengadaanAset.Penerimaan);
        var b = await terima.SimpanAsync(F());
        Assert.Equal((2000m, -2000m), (Saldo(aset, b), Saldo(hutang, b)));
        await db.ExecAsync("UPDATE inventaris_pemesanan SET status='Sudah Dibayar' WHERE no_faktur=@p0", b);
        await Assert.ThrowsAsync<InvalidOperationException>(() => terima.BatalAsync(b));
        await db.ExecAsync("UPDATE inventaris_pemesanan SET status='Belum Dibayar' WHERE no_faktur=@p0", b);
        await terima.BatalAsync(b);
        Assert.Equal(0m, Saldo(hutang, b));

        var hibah = new AsetPengadaanService(settings, user, JenisPengadaanAset.Hibah);
        var h = await hibah.SimpanAsync(F(50, 11, 100));
        Assert.Equal((2000m, -2000m), (Saldo(aset, h), Saldo(hibahRek, h)));
        Assert.Single(await hibah.DaftarAsync(hari, hari, h));
        await hibah.BatalAsync(h);
        Assert.Equal(0m, Saldo(aset, h));

        // CSSD
        await db.ExecAsync("INSERT INTO inventaris(no_inventaris,kode_barang,status_barang) VALUES(@p0,@p1,'Ada')", inv, brg);
        await db.ExecAsync("INSERT INTO cssd_barang(no_inventaris,jenis_barang) VALUES(@p0,'Set Bedah')", inv);
        var cssd = new CssdSirkulasiService(settings, user);
        async Task<string> Status() => await db.StrAsync("SELECT status_barang FROM inventaris WHERE no_inventaris=@p0", inv);
        var c = await cssd.AmbilAsync(inv, nip, "Operasi", DateTime.Now);
        Assert.Equal("Dipinjam", await Status());
        await Assert.ThrowsAsync<InvalidOperationException>(() => cssd.AmbilAsync(inv, nip, "Lagi", DateTime.Now));
        await cssd.SterilisasiAsync(c, nip, "Steril", DateTime.Now);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cssd.HapusAsync(c));
        await cssd.KembaliAsync(c, nip, "Kembali", DateTime.Now);
        Assert.Equal("Ada", await Status());
        await Assert.ThrowsAsync<InvalidOperationException>(() => cssd.KembaliAsync(c, nip, "Kembali", DateTime.Now));
        var c2 = await cssd.AmbilAsync(inv, nip, "Salah input", DateTime.Now);
        await cssd.HapusAsync(c2);
        Assert.Equal("Ada", await Status());

        // Pengajuan
        var repo = new MasterRepository(settings);
        var spec = MenuGSpecs.Masters["btnPengajuanAsetInventaris"];
        var no = (await repo.SaveAsync(spec, new()
        {
            ["no_pengajuan"] = "", ["tanggal"] = hari, ["nik"] = nip, ["urgensi"] = "Biasa", ["latar_belakang"] = "Perlu", ["nama_barang"] = "Meja",
            ["spesifikasi"] = "Kayu", ["jumlah"] = 3d, ["harga"] = 500d, ["keterangan"] = "-", ["nik_pj"] = nip,
        }, null))!;
        Assert.Equal(1500, Assert.Single(await repo.ListAsync(spec, no, hari, hari)).D("total"));
        var kunci = new Dictionary<string, object?> { ["no_pengajuan"] = no };
        var setujui = spec.Actions.Single(x => x.Label == "Setujui").Handler!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => setujui(settings, kunci, "orang lain"));
        await setujui(settings, kunci, nip);
        Assert.Equal("Disetujui", await db.StrAsync("SELECT status FROM pengajuan_inventaris WHERE no_pengajuan=@p0", no));
    }
}
