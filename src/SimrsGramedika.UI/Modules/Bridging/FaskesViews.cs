using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Pendaftaran PCare. Kunjungan, rujukan, obat, dan tindakan belum dikirim dari sini.</summary>
public sealed class PcarePendaftaranView : BridgingLayar
{
    private static readonly Col[] Kolom =
    [
        new("no_rawat", "No. Rawat"), new("tglDaftar", "Tgl. Daftar"), new("no_rkm_medis", "No. RM"), new("nm_pasien", "Pasien"),
        new("noKartu", "No. Kartu"), new("nmPoli", "Poli"), new("keluhan", "Keluhan"), new("kunjSakit", "Kunjungan"),
        new("noUrut", "No. Urut"), new("status", "Status"),
    ];

    private readonly PcareService _service;
    private readonly Dictionary<string, TextBox> _isi = [];
    private readonly ComboBox _jenis = Ui.Choice(["Kunjungan Sakit", "Kunjungan Sehat"], "Kunjungan Sakit"),
        _tkp = Ui.Choice(["10 Rawat Jalan", "20 Rawat Inap", "50 Promotif Preventif"], "10 Rawat Jalan");
    private readonly CalendarDatePicker _tanggal = Tanggal(), _dari = Tanggal(), _sampai = Tanggal();
    private readonly TextBox _cari = Ui.Text("Key Word");
    private readonly DataGrid _grid = Ui.Grid(Kolom);

    public PcarePendaftaranView(DatabaseSettings? settings = null)
    {
        _service = new(settings ?? DatabaseSettings.Load());
        TextBox Kotak(string nama, bool baca = false) => _isi[nama] = baca ? Baca() : Ui.Text();
        var isian = Isian([
            ("No. Rawat", Dampingi(Kotak("no_rawat", true), "Kunjungan", KunjunganAsync)), ("Pasien", Kotak("nm_pasien", true)),
            ("No. RM", Kotak("no_rkm_medis", true)), ("No. Kartu", Dampingi(Kotak("noKartu"), "Peserta", PesertaAsync)),
            ("Provider Peserta", Kotak("kdProviderPeserta")), ("Kode Poli PCare", Kotak("kdPoli")), ("Poli PCare", Kotak("nmPoli")),
            ("Tgl. Daftar", _tanggal), ("Jenis Kunjungan", _jenis), ("Perawatan", _tkp), ("Keluhan", Kotak("keluhan")),
            ("Sistole", Kotak("sistole")), ("Diastole", Kotak("diastole")), ("Berat Badan", Kotak("beratBadan")),
            ("Tinggi Badan", Kotak("tinggiBadan")), ("Respiratory Rate", Kotak("respRate")), ("Lingkar Perut", Kotak("lingkarPerut")),
            ("Heart Rate", Kotak("heartRate")),
        ]);
        var daftar = new DockPanel();
        var cari = Ui.Bar(Ui.L("Tanggal"), _dari, Ui.L("s.d."), _sampai, _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync)));
        DockPanel.SetDock(cari, Dock.Top);
        daftar.Children.Add(cari);
        daftar.Children.Add(_grid);
        Tab.Items.Add(new TabItem { Header = "Data Pendaftaran", Content = daftar });
        Tab.Items.Add(new TabItem { Header = "Pendaftaran Baru", Content = new ScrollViewer { Content = isian } });
        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(SimpanAsync));
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await HapusAsync());
        hapus.Classes.Add("danger");
        Perintah = Ui.Bar(simpan, Ui.Btn("Baru", (_, _) => Kosongkan()), hapus);
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build("Pendaftaran PCare", Tab, null, Perintah);
    }

    public override Task ReloadAsync() => KerjaAsync(MuatAsync);

    private async Task MuatAsync() => Ui.Fill(_grid, await _service.PendaftaranAsync(Hari(_dari), Hari(_sampai), _cari.Text ?? ""));

    private void Kosongkan()
    {
        foreach (var t in _isi.Values) t.Text = "";
    }

    private async Task KunjunganAsync()
    {
        if (await PilihAsync("Kunjungan", [new("no_rawat", "No. Rawat"), new("no_rkm_medis", "No. RM"), new("nm_pasien", "Pasien"), new("tgl_registrasi", "Tanggal")],
                _service.KunjunganAsync) is not { } r) return;
        foreach (var k in new[] { "no_rawat", "no_rkm_medis", "nm_pasien" }) _isi[k].Text = r.S(k);
        (_isi["noKartu"].Text, _isi["kdPoli"].Text, _isi["nmPoli"].Text) = (r.S("no_peserta"), r.S("kd_poli_pcare"), r.S("nm_poli_pcare"));
    }

    private Task PesertaAsync() => KerjaAsync(async () =>
    {
        var p = await _service.PesertaAsync(T(_isi["noKartu"]));
        _isi["kdProviderPeserta"].Text = p.Provider;
        Ui.Ok(StatusText, $"{p.Nama}, aktif: {p.Aktif}");
    });

    private async Task SimpanAsync()
    {
        var isi = _isi.ToDictionary(x => x.Key, x => T(x.Value));
        (isi["kunjSakit"], isi["kdTkp"]) = ((string)_jenis.SelectedItem!, (string)_tkp.SelectedItem!);
        var urut = await _service.DaftarkanAsync(Hari(_tanggal), isi);
        Kosongkan();
        await MuatAsync();
        Ui.Ok(StatusText, $"Terdaftar di PCare, nomor urut {urut}.");
    }

    private async Task HapusAsync()
    {
        if (Sibuk) return;
        if (Ui.Selected<Row>(_grid) is not { } r) { Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Hapus pendaftaran PCare {r.S("nm_pasien")} (urut {r.S("noUrut")})?")) return;
        await KerjaAsync(async () => { await _service.HapusPendaftaranAsync(r); await MuatAsync(); });
    }
}

/// <summary>Kegiatan Kelompok PCare dan penambahan pesertanya.</summary>
public sealed class PcareKegiatanView : BridgingLayar
{
    private static readonly Col[] Kolom =
    [
        new("eduId", "Edu ID"), new("clubId", "Club ID"), new("namaClub", "Club"), new("tglPelayanan", "Tanggal"), new("nmKegiatan", "Kegiatan"),
        new("nmKelompok", "Kelompok"), new("materi", "Materi"), new("pembicara", "Pembicara"), new("lokasi", "Lokasi"), new("biaya", "Biaya"),
    ];

    private readonly PcareService _service;
    private readonly TextBox _club = Ui.Text(maxLen: 10), _namaClub = Ui.Text(maxLen: 50), _materi = Ui.Text(maxLen: 100),
        _pembicara = Ui.Text(maxLen: 50), _lokasi = Ui.Text(maxLen: 50), _ket = Ui.Text(maxLen: 100), _biaya = Ui.Text(value: "0"),
        _noRm = Ui.Text(maxLen: 15), _cari = Ui.Text("Key Word");
    private readonly ComboBox _kegiatan = Ui.Choice(["01 Senam", "02 Penyuluhan", "11 Lainnya"], "01 Senam"),
        _kelompok = Ui.Choice(["01 Diabetes Melitus", "02 Hipertensi", "03 Penyakit Jantung", "04 PPOK", "05 Asma", "99 Lainnya"], "01 Diabetes Melitus");
    private readonly CalendarDatePicker _tanggal = Tanggal();
    private readonly DataGrid _grid = Ui.Grid(Kolom);

    public PcareKegiatanView(DatabaseSettings? settings = null)
    {
        _service = new(settings ?? DatabaseSettings.Load());
        var isian = Isian([
            ("Club ID", _club), ("Nama Club", _namaClub), ("Tanggal", _tanggal), ("Kegiatan", _kegiatan), ("Kelompok", _kelompok),
            ("Materi", _materi), ("Pembicara", _pembicara), ("Lokasi", _lokasi), ("Keterangan", _ket), ("Biaya", _biaya),
            ("No. RM Peserta", _noRm),
        ]);
        DockPanel.SetDock(isian, Dock.Top);
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatAsync); };
        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(SimpanAsync));
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await HapusAsync());
        hapus.Classes.Add("danger");
        Perintah = Ui.Bar(simpan, hapus, Ui.Btn("Tambah Peserta", async (_, _) => await KerjaAsync(PesertaAsync)), _cari,
            Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync)));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build("Kegiatan Kelompok PCare", new DockPanel { Children = { isian, _grid } }, null, Perintah);
    }

    public override Task ReloadAsync() => KerjaAsync(MuatAsync);

    private async Task MuatAsync() => Ui.Fill(_grid, await _service.KegiatanAsync(_cari.Text ?? ""));

    private async Task SimpanAsync()
    {
        var edu = await _service.SimpanKegiatanAsync(T(_club), T(_namaClub), Hari(_tanggal), (string)_kegiatan.SelectedItem!,
            (string)_kelompok.SelectedItem!, T(_materi), T(_pembicara), T(_lokasi), T(_ket), T(_biaya));
        await MuatAsync();
        Ui.Ok(StatusText, $"Kegiatan terkirim, Edu ID {edu}.");
    }

    private async Task PesertaAsync()
    {
        if (Ui.Selected<Row>(_grid) is not { } r) throw new InvalidOperationException("Pilih kegiatan lebih dulu.");
        await _service.TambahPesertaAsync(r.S("eduId"), T(_noRm));
        _noRm.Text = "";
        Ui.Ok(StatusText, "Peserta ditambahkan.");
    }

    private async Task HapusAsync()
    {
        if (Sibuk) return;
        if (Ui.Selected<Row>(_grid) is not { } r) { Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Hapus kegiatan {r.S("eduId")} dari PCare?")) return;
        await KerjaAsync(async () => { await _service.HapusKegiatanAsync(r.S("eduId")); await MuatAsync(); });
    }
}

/// <summary>Cek eligibilitas dan SJP Inhealth.</summary>
public sealed class InhealthSjpView : BridgingLayar
{
    private static readonly Col[] Kolom =
    [
        new("no_sjp", "No. SJP"), new("no_rawat", "No. Rawat"), new("tglsep", "Tgl. SJP"), new("nomr", "No. RM"), new("nama_pasien", "Pasien"),
        new("no_kartu", "No. Kartu"), new("nmpolitujuan", "Poli"), new("diagawal", "Diagnosa"), new("catatan", "Catatan"),
    ];

    private readonly InhealthService _service;
    private readonly string _user;
    private readonly Dictionary<string, TextBox> _isi = [];
    private readonly CalendarDatePicker _tanggal = Tanggal(), _dari = Tanggal(), _sampai = Tanggal();
    private readonly TextBox _cari = Ui.Text("Key Word");
    private readonly DataGrid _grid = Ui.Grid(Kolom);

    public InhealthSjpView(string judul, string user, DatabaseSettings? settings = null)
    {
        _service = new(settings ?? DatabaseSettings.Load());
        _user = user;
        var baris = new List<(string, Control)>();
        foreach (var (kolom, label) in InhealthService.Isian)
        {
            var t = _isi[kolom] = kolom == "no_rawat" ? Baca() : Ui.Text();
            baris.Add((label, kolom == "no_rawat" ? Dampingi(t, "Kunjungan", KunjunganAsync) : t));
        }
        baris.Add(("Tgl. Pelayanan", _tanggal));
        var daftar = new DockPanel();
        var cari = Ui.Bar(Ui.L("Tanggal"), _dari, Ui.L("s.d."), _sampai, _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync)));
        DockPanel.SetDock(cari, Dock.Top);
        daftar.Children.Add(cari);
        daftar.Children.Add(_grid);
        Tab.Items.Add(new TabItem { Header = "Data SJP", Content = daftar });
        Tab.Items.Add(new TabItem { Header = "Isian SJP", Content = new ScrollViewer { Content = Isian(baris) } });
        _grid.SelectionChanged += (_, _) =>
        {
            if (Ui.Selected<Row>(_grid) is not { } r) return;
            foreach (var (kolom, t) in _isi) t.Text = r.S(kolom);
            if (r["tglrujukan"] is DateTime w) _isi["tglrujukan"].Text = w.ToString("yyyy-MM-dd");
        };
        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(SimpanAsync));
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await HapusAsync());
        hapus.Classes.Add("danger");
        Perintah = Ui.Bar(simpan, Ui.Btn("Baru", (_, _) => Kosongkan()), hapus,
            Ui.Btn("Ganti", async (_, _) => await KerjaAsync(GantiAsync)),
            Ui.Btn("Cek Eligibilitas", async (_, _) => await KerjaAsync(async () =>
                Ui.Ok(StatusText, await _service.EligibilitasAsync(T(_isi["no_kartu"]), Hari(_tanggal))))));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build(judul, Tab, null, Perintah);
        Kosongkan();
    }

    public override Task ReloadAsync() => KerjaAsync(MuatAsync);

    private async Task MuatAsync() => Ui.Fill(_grid, await _service.SjpAsync(Hari(_dari), Hari(_sampai), _cari.Text ?? ""));

    private void Kosongkan()
    {
        _grid.SelectedItem = null;
        foreach (var t in _isi.Values) t.Text = "";
        _isi["tglrujukan"].Text = DateTime.Today.ToString("yyyy-MM-dd");
        (_isi["jnspelayanan"].Text, _isi["lakalantas"].Text) = ("3", "0");
    }

    private Dictionary<string, string> Ambil() => _isi.ToDictionary(x => x.Key, x => T(x.Value));

    private async Task KunjunganAsync()
    {
        if (await PilihAsync("Kunjungan", [new("no_rawat", "No. Rawat"), new("nomr", "No. RM"), new("nama_pasien", "Pasien")],
                _service.KunjunganAsync) is not { } r) return;
        foreach (var k in new[] { "no_rawat", "nomr", "nama_pasien", "tanggal_lahir", "jkel", "no_kartu" }) _isi[k].Text = r.S(k);
    }

    private async Task SimpanAsync()
    {
        var nomor = await _service.SimpanAsync(Ambil(), Hari(_tanggal), _user);
        Kosongkan();
        await MuatAsync();
        Ui.Ok(StatusText, $"SJP {nomor} terbit.");
    }

    private async Task GantiAsync()
    {
        if (Ui.Selected<Row>(_grid) is not { } r) throw new InvalidOperationException("Pilih SJP di tab Data SJP lebih dulu.");
        await _service.UbahAsync(r.S("no_sjp"), Ambil(), _user);
        await MuatAsync();
        Ui.Ok(StatusText, "SJP diperbarui.");
    }

    private async Task HapusAsync()
    {
        if (Sibuk) return;
        if (Ui.Selected<Row>(_grid) is not { } r) { Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Hapus SJP {r.S("no_sjp")} milik {r.S("nama_pasien")}?")) return;
        await KerjaAsync(async () => { await _service.HapusAsync(r.S("no_sjp"), _user); Kosongkan(); await MuatAsync(); });
    }
}
