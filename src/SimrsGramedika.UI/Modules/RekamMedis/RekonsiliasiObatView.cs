using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.RekamMedis;

/// <summary>Rekonsiliasi obat: wawancara dan daftar obat per pasien, serta konfirmasi apoteker.</summary>
public sealed class RekonsiliasiObatView : PageView
{
    private readonly AuthenticatedUser _user;
    private readonly string? _noRawat;
    private readonly DatabaseSettings _settings;
    private readonly RekonsiliasiObatService _service;
    private readonly DataGrid _grid = Ui.Grid(new Col("no_rekonsiliasi", "No. Rekonsiliasi"), new Col("tanggal_wawancara", "Wawancara"),
        new Col("no_rawat", "No. Rawat"), new Col("nm_pasien", "Pasien"), new Col("rekonsiliasi_obat_saat", "Saat"),
        new Col("alergi_obat", "Alergi"), new Col("jumlah_obat", "Obat"), new Col("nama_petugas", "Petugas"),
        new Col("dikonfirmasi_apoteker", "Dikonfirmasi"), new Col("nama_apoteker", "Apoteker"));
    private readonly DataGrid _gridObat = Ui.Grid(new Col("nama_obat", "Obat"), new Col("dosis_obat", "Dosis"), new Col("frekuensi", "Frekuensi"),
        new Col("cara_pemberian", "Aturan Pakai"), new Col("waktu_pemberian_terakhir", "Pemberian Terakhir"),
        new Col("tindak_lanjut", "Tindak Lanjut"), new Col("perubahan_aturan_pakai", "Perubahan Aturan"));
    private readonly DateTimeBox _dari = new(DateTime.Today, withTime: false);
    private readonly DateTimeBox _sampai = new(DateTime.Today, withTime: false);
    private readonly TextBox _cari = Ui.Text("Cari nomor atau pasien...");
    private readonly TextBox _kunjungan = new() { IsReadOnly = true, MinWidth = 240 };
    private readonly DateTimeBox _waktu = new(DateTime.Now);
    private readonly ComboBox _saat = Ui.Choice(RekonsiliasiObatService.Saat);
    private readonly TextBox _alergi = Ui.Text(maxLen: 70);
    private readonly TextBox _manifestasi = Ui.Text(maxLen: 70);
    private readonly ComboBox _dampak = Ui.Choice(RekonsiliasiObatService.Dampak);
    private readonly LookupBox _petugas = new();
    private readonly TextBox _nama = Ui.Text(maxLen: 100);
    private readonly TextBox _dosis = Ui.Text(maxLen: 20);
    private readonly TextBox _frekuensi = Ui.Text(maxLen: 10);
    private readonly TextBox _aturan = Ui.Text(maxLen: 150);
    private readonly TextBox _terakhir = Ui.Text(maxLen: 20);
    private readonly ComboBox _tindak = Ui.Choice(RekonsiliasiObatService.TindakLanjut);
    private readonly TextBox _perubahan = Ui.Text(maxLen: 150);
    private readonly DataGrid _draf = Ui.Grid(new Col("nama", "Obat"), new Col("dosis", "Dosis"), new Col("frek", "Frekuensi"),
        new Col("aturan", "Aturan Pakai"), new Col("terakhir", "Pemberian Terakhir"), new Col("tindak", "Tindak Lanjut"));
    private readonly DateTimeBox _diterima = new(DateTime.Now);
    private readonly DateTimeBox _dikonfirmasi = new(DateTime.Now);
    private readonly DateTimeBox _diserahkan = new(DateTime.Now);
    private readonly LookupBox _apoteker = new();
    private readonly Avalonia.Controls.Primitives.ToggleButton _input;
    private readonly List<ObatRekonsiliasi> _obat = [];
    private string _nomor = "";
    private bool _siap;

    public RekonsiliasiObatView(AuthenticatedUser user, string? noRawat = null, DatabaseSettings? settings = null)
    {
        _user = user;
        _noRawat = noRawat;
        _settings = settings ?? DatabaseSettings.Load();
        _service = new(_settings, user);
        _grid.SelectionChanged += async (_, _) => await PilihAsync();
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await ReloadAsync(); };

        var obat = new Avalonia.Controls.Grid { RowDefinitions = new RowDefinitions("Auto,Auto") };
        var tambah = Ui.Bar(Ui.Btn("Tambah Obat", (_, _) => TambahObat()), Ui.Btn("Hapus Obat Terpilih", (_, _) => HapusObatDraf()));
        var formObat = Ui.Form(("Nama Obat :", _nama), ("Dosis :", _dosis), ("Frekuensi :", _frekuensi), ("Aturan Pakai :", _aturan),
            ("Pemberian Terakhir :", _terakhir), ("Tindak Lanjut :", _tindak), ("Perubahan Aturan :", _perubahan));
        _draf.Height = 120;
        obat.Children.Add(new StackPanel { Spacing = 4, Children = { Ui.Section("Obat yang digunakan pasien"), formObat, tambah, _draf } });

        var wawancara = Ui.Form(("Kunjungan :", _kunjungan), ("Waktu Wawancara :", _waktu), ("Saat :", _saat), ("Alergi Obat :", _alergi),
            ("Manifestasi Alergi :", _manifestasi), ("Dampak Alergi :", _dampak), ("Petugas :", _petugas));
        var konfirmasi = Ui.Form(("Diterima Farmasi :", _diterima), ("Dikonfirmasi Apoteker :", _dikonfirmasi),
            ("Diserahkan ke Pasien :", _diserahkan), ("Apoteker :", _apoteker));
        var isian = new Avalonia.Controls.Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 24 };
        var kiri = new StackPanel { Spacing = 6, Children = { Ui.Section("Wawancara"), wawancara, Ui.Section("Konfirmasi apoteker"), konfirmasi } };
        Avalonia.Controls.Grid.SetColumn(obat, 1);
        isian.Children.Add(kiri);
        isian.Children.Add(obat);
        var (panel, toggle) = Ui.InputPanel(new ScrollViewer { Content = isian, MaxHeight = 420, Padding = new Thickness(0, 0, 24, 0) });
        _input = toggle;

        var filter = new List<Control>();
        if (noRawat is null) filter.AddRange([Ui.L("Periode"), _dari, Ui.L("s.d."), _sampai]);
        filter.AddRange([_cari, Ui.Btn("Cari", async (_, _) => await ReloadAsync())]);
        var aksi = Ui.Bar(
            Ui.Btn("Baru", async (_, _) => await BaruAsync(), user.HasPermission(RekonsiliasiObatService.Izin)),
            Ui.Btn("Simpan", async (_, _) => await SimpanAsync(), user.HasPermission(RekonsiliasiObatService.Izin)),
            Ui.Btn("Hapus", async (_, _) => await HapusAsync(), user.HasPermission(RekonsiliasiObatService.Izin)),
            Ui.Btn("Simpan Konfirmasi", async (_, _) => await KonfirmasiAsync(), user.HasPermission(RekonsiliasiObatService.IzinKonfirmasi)));

        var tabel = new Avalonia.Controls.Grid { RowDefinitions = new RowDefinitions("*,Auto"), RowSpacing = 6 };
        _gridObat.Height = 130;
        Avalonia.Controls.Grid.SetRow(_gridObat, 1);
        tabel.Children.Add(_grid);
        tabel.Children.Add(_gridObat);
        var body = new Avalonia.Controls.Grid { RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 6 };
        Avalonia.Controls.Grid.SetRow(tabel, 1);
        body.Children.Add(panel);
        body.Children.Add(tabel);
        Build("Rekonsiliasi Obat", body, footer: new StackPanel { Spacing = 4, Children = { Ui.Bar(filter.ToArray()), aksi } });
        Kosongkan();
    }

    public override Task ReloadAsync() => RunAsync(MuatAsync);

    private async Task MuatAsync()
    {
        if (!_siap)
        {
            await using var db = await Db.OpenAsync(_settings);
            var petugas = (await db.QueryAsync("SELECT nip,nama FROM petugas ORDER BY nama")).Select(r => (r.S("nip"), r.S("nama"))).ToList();
            _petugas.SetItems(petugas);
            _apoteker.SetItems(petugas);
            _siap = true;
            Kosongkan();
        }
        Ui.Fill(_grid, await _service.DaftarAsync(_dari.Value, _sampai.Value, _cari.Text ?? "", _noRawat));
    }

    private void Kosongkan()
    {
        _nomor = "";
        _obat.Clear();
        _draf.ItemsSource = null;
        _kunjungan.Text = _noRawat ?? "";
        _waktu.Value = _diterima.Value = _dikonfirmasi.Value = _diserahkan.Value = DateTime.Now;
        _saat.SelectedIndex = _dampak.SelectedIndex = _tindak.SelectedIndex = 0;
        _alergi.Text = _manifestasi.Text = "";
        _nama.Text = _dosis.Text = _frekuensi.Text = _aturan.Text = _terakhir.Text = _perubahan.Text = "";
        var kode = _user.IsAdminUtama ? "" : _user.UserId;
        _petugas.Kode = _apoteker.Kode = kode;
        _petugas.IsEnabled = _apoteker.IsEnabled = _user.IsAdminUtama;
        Ui.Fill(_gridObat, []);
    }

    private async Task PilihAsync()
    {
        if (Ui.Selected<Row>(_grid) is not { } r) return;
        _nomor = r.S("no_rekonsiliasi");
        _kunjungan.Text = r.S("no_rawat");
        _waktu.Value = r.Dt("tanggal_wawancara") ?? DateTime.Now;
        _saat.SelectedItem = r.S("rekonsiliasi_obat_saat");
        _alergi.Text = r.S("alergi_obat");
        _manifestasi.Text = r.S("manifestasi_alergi");
        _dampak.SelectedItem = r.S("dampak_alergi");
        if (_user.IsAdminUtama) _petugas.Kode = r.S("nip");
        _diterima.Value = r.Dt("diterima_farmasi") ?? DateTime.Now;
        _dikonfirmasi.Value = r.Dt("dikonfirmasi_apoteker") ?? DateTime.Now;
        _diserahkan.Value = r.Dt("diserahkan_pasien") ?? DateTime.Now;
        _input.IsChecked = true;
        try { Ui.Fill(_gridObat, await _service.ObatAsync(_nomor)); }
        catch (Exception ex) { Ui.Err(StatusText, ex.Message); }
    }

    private async Task BaruAsync()
    {
        Kosongkan();
        _input.IsChecked = true;
        if (_noRawat is not null || TopLevel.GetTopLevel(this) is not Window owner) return;
        var queries = new Data.MenuA.MenuAQueries(_settings);
        var pasien = await Controls.SearchPickerDialog.ShowAsync<Row>(owner, "Pilih Kunjungan",
            q => queries.CariPasienAsync(q, true),
            r => $"{r.S("no_rawat")}  •  {r.S("no_rkm_medis")}  •  {r.S("nm_pasien")}");
        if (pasien is not null) _kunjungan.Text = pasien.S("no_rawat");
    }

    private void TambahObat()
    {
        if (new[] { _nama, _dosis, _frekuensi, _aturan, _terakhir }.Any(t => string.IsNullOrWhiteSpace(t.Text)))
        {
            Ui.Err(StatusText, "Nama obat, dosis, frekuensi, aturan pakai dan pemberian terakhir wajib diisi.");
            return;
        }
        _obat.Add(new(_nama.Text!, _dosis.Text!, _frekuensi.Text!, _aturan.Text!, _terakhir.Text!,
            _tindak.SelectedItem as string ?? "", _perubahan.Text ?? ""));
        _nama.Text = _dosis.Text = _frekuensi.Text = _aturan.Text = _terakhir.Text = _perubahan.Text = "";
        TampilkanDraf();
        StatusText.Text = "";
    }

    private void HapusObatDraf()
    {
        if (_draf.SelectedIndex < 0 || _draf.SelectedIndex >= _obat.Count) return;
        _obat.RemoveAt(_draf.SelectedIndex);
        TampilkanDraf();
    }

    private void TampilkanDraf() => Ui.FillRows(_draf, _obat.Select(o => new GridRow(
        [o.Nama, o.Dosis, o.Frekuensi, o.CaraPemberian, o.PemberianTerakhir, o.TindakLanjut])));

    private Task SimpanAsync() => RunAsync(async () =>
    {
        if (_nomor.Length > 0) throw new InvalidOperationException("Rekonsiliasi tersimpan tidak bisa diubah. Tekan Baru untuk membuat yang baru.");
        await _service.SimpanAsync(new(_kunjungan.Text ?? "", _waktu.Value, _saat.SelectedItem as string ?? "", _alergi.Text ?? "",
            _manifestasi.Text ?? "", _dampak.SelectedItem as string ?? "", _petugas.Kode, [.. _obat]));
        Kosongkan();
        await MuatAsync();
    }, "Rekonsiliasi tersimpan.");

    private async Task HapusAsync()
    {
        if (_nomor.Length == 0) { Ui.Err(StatusText, "Pilih rekonsiliasi yang akan dihapus."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Hapus", $"Hapus rekonsiliasi {_nomor} beserta daftar obatnya?")) return;
        await RunAsync(async () =>
        {
            await _service.HapusAsync(_nomor);
            Kosongkan();
            await MuatAsync();
        }, "Rekonsiliasi dihapus.");
    }

    private Task KonfirmasiAsync() => RunAsync(async () =>
    {
        await _service.KonfirmasiAsync(_nomor, _diterima.Value, _dikonfirmasi.Value, _diserahkan.Value, _apoteker.Kode);
        var nomor = _nomor;
        Kosongkan();
        await MuatAsync();
        Ui.Ok(StatusText, $"Konfirmasi {nomor} tersimpan.");
    });
}
