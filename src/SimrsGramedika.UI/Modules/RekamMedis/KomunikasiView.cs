using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.RekamMedis;

/// <summary>Konsultasi medik/perawat dan pelayanan informasi obat: daftar, isian permintaan, dan jawabannya.</summary>
public sealed class KomunikasiView : PageView
{
    private readonly Komunikasi _jenis;
    private readonly AuthenticatedUser _user;
    private readonly string? _noRawat;
    private readonly DatabaseSettings _settings;
    private readonly KomunikasiService _service;
    private readonly DataGrid _grid;
    private readonly DateTimeBox _dari = new(DateTime.Today, withTime: false);
    private readonly DateTimeBox _sampai = new(DateTime.Today, withTime: false);
    private readonly TextBox _cari = Ui.Text("Cari nomor atau pasien...");
    private readonly CheckBox _belum = new() { Content = "Belum dijawab" };
    private readonly TextBox _kunjungan = new() { IsReadOnly = true, MinWidth = 240 };
    private readonly DateTimeBox _waktu = new(DateTime.Now);
    private readonly DateTimeBox _waktuJawab = new(DateTime.Now);
    private readonly LookupBox _pengirim = new();
    private readonly LookupBox _dikonsuli = new();
    private readonly LookupBox _apoteker = new();
    private readonly Control[] _minta;
    private readonly Control[] _jawab;
    private readonly Avalonia.Controls.Primitives.ToggleButton _input;
    private string _nomor = "";
    private bool _rujukanSiap;

    public KomunikasiView(Komunikasi jenis, AuthenticatedUser user, string? noRawat = null, DatabaseSettings? settings = null)
    {
        _jenis = jenis;
        _user = user;
        _noRawat = noRawat;
        _settings = settings ?? DatabaseSettings.Load();
        _service = new(_settings, user);

        var kolom = new List<Col>
        {
            new("no_permintaan", "No. Permintaan"), new("tanggal", "Waktu"), new("no_rawat", "No. Rawat"),
            new("nm_pasien", "Pasien"),
        };
        if (jenis.Konsultasi) kolom.AddRange([new("nama_pengirim", jenis.JudulPengirim!), new("nama_dikonsuli", "Dikonsuli")]);
        kolom.AddRange(jenis.Minta.Select(f => new Col(f.Kolom, f.Label, f.Maks > 80 ? 260 : 0)));
        kolom.Add(new("j_waktu", "Dijawab"));
        if (!jenis.Konsultasi) kolom.Add(new("nama_penjawab", "Apoteker"));
        kolom.AddRange(jenis.Jawab.Select(f => new Col("j_" + f.Kolom, f.Label, f.Maks > 80 ? 260 : 0)));
        _grid = Ui.Grid(kolom.ToArray());
        _grid.SelectionChanged += (_, _) => { if (Ui.Selected<Row>(_grid) is { } r) Isi(r); };
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await ReloadAsync(); };

        _minta = jenis.Minta.Select(Editor).ToArray();
        _jawab = jenis.Jawab.Select(Editor).ToArray();

        var permintaan = new List<(string, Control)> { ("Kunjungan :", _kunjungan), ("Waktu :", _waktu) };
        if (jenis.Konsultasi)
            permintaan.AddRange([(jenis.JudulPengirim + " :", _pengirim), ("Dokter Dikonsuli :", _dikonsuli)]);
        permintaan.AddRange(jenis.Minta.Zip(_minta, (f, c) => (f.Label + " :", c)));
        var jawaban = new List<(string, Control)> { ("Waktu Jawab :", _waktuJawab) };
        if (jenis.PenjawabPetugas) jawaban.Add(("Apoteker :", _apoteker));
        jawaban.AddRange(jenis.Jawab.Zip(_jawab, (f, c) => (f.Label + " :", c)));

        var isian = new Avalonia.Controls.Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 24 };
        var kiri = new StackPanel { Spacing = 4, Children = { Ui.Section("Permintaan"), Ui.Form(permintaan.ToArray()) } };
        var kanan = new StackPanel { Spacing = 4, Children = { Ui.Section("Jawaban"), Ui.Form(jawaban.ToArray()) } };
        Avalonia.Controls.Grid.SetColumn(kanan, 1);
        isian.Children.Add(kiri);
        isian.Children.Add(kanan);
        var (panel, toggle) = Ui.InputPanel(new ScrollViewer { Content = isian, MaxHeight = 360, Padding = new Thickness(0, 0, 24, 0) });
        _input = toggle;

        var filter = new List<Control>();
        if (noRawat is null) filter.AddRange([Ui.L("Periode"), _dari, Ui.L("s.d."), _sampai]);
        filter.AddRange([_cari, _belum, Ui.Btn("Cari", async (_, _) => await ReloadAsync())]);

        var bolehMinta = user.HasPermission(jenis.Izin);
        var aksi = Ui.Bar(
            Ui.Btn("Baru", async (_, _) => await BaruAsync(), bolehMinta),
            Ui.Btn("Simpan Permintaan", async (_, _) => await SimpanAsync(), bolehMinta),
            Ui.Btn("Hapus", async (_, _) => await HapusAsync(), bolehMinta),
            Ui.Btn("Simpan Jawaban", async (_, _) => await JawabAsync(), user.HasPermission(jenis.IzinJawab)));

        var body = new Avalonia.Controls.Grid { RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 6 };
        Avalonia.Controls.Grid.SetRow(_grid, 1);
        body.Children.Add(panel);
        body.Children.Add(_grid);
        Build(jenis.Judul, body, footer: new StackPanel { Spacing = 4, Children = { Ui.Bar(filter.ToArray()), aksi } });
        Kosongkan();
    }

    public override Task ReloadAsync() => RunAsync(MuatAsync);

    private async Task MuatAsync()
    {
        if (!_rujukanSiap)
        {
            await using var db = await Db.OpenAsync(_settings);
            var dokter = (await db.QueryAsync("SELECT kd_dokter,nm_dokter FROM dokter ORDER BY nm_dokter"))
                .Select(r => (r.S("kd_dokter"), r.S("nm_dokter"))).ToList();
            var petugas = (await db.QueryAsync("SELECT nip,nama FROM petugas ORDER BY nama"))
                .Select(r => (r.S("nip"), r.S("nama"))).ToList();
            _pengirim.SetItems(_jenis == KomunikasiKatalog.Medik ? dokter : petugas);
            _dikonsuli.SetItems(dokter);
            _apoteker.SetItems(petugas);
            _rujukanSiap = true;
            Kosongkan();
        }
        var rows = await _service.DaftarAsync(_jenis, _dari.Value, _sampai.Value, _cari.Text ?? "", _noRawat);
        if (_belum.IsChecked == true) rows = rows.Where(r => r.Dt("j_waktu") is null).ToList();
        Ui.Fill(_grid, rows);
    }

    private static Control Editor(IsianKomunikasi f) => f.Pilihan is { } pilihan ? Ui.Choice(pilihan)
        : new TextBox
        {
            MaxLength = f.Maks, MinWidth = 160, TextWrapping = TextWrapping.Wrap, AcceptsReturn = f.Maks > 80,
            MinHeight = f.Maks > 200 ? 64 : 0,
        };

    private static string Baca(Control c) => c is ComboBox pilih ? pilih.SelectedItem as string ?? "" : ((TextBox)c).Text ?? "";

    private static void Tulis(Control c, string nilai)
    {
        if (c is ComboBox pilih) pilih.SelectedItem = nilai.Length == 0 ? (pilih.ItemsSource as IEnumerable<string>)?.First() : nilai;
        else ((TextBox)c).Text = nilai;
    }

    private void Kosongkan()
    {
        _nomor = "";
        _grid.SelectedItem = null;
        _kunjungan.Text = _noRawat ?? "";
        _waktu.Value = _waktuJawab.Value = DateTime.Now;
        foreach (var c in _minta.Concat(_jawab)) Tulis(c, "");
        // Seperti Khanza, selain admin pengirim dan apoteker terisi akun login dan terkunci.
        _pengirim.Kode = _user.IsAdminUtama ? "" : _user.UserId;
        _apoteker.Kode = _user.IsAdminUtama ? "" : _user.UserId;
        _dikonsuli.Kode = "";
        _pengirim.IsEnabled = _apoteker.IsEnabled = _user.IsAdminUtama;
    }

    private void Isi(Row r)
    {
        _nomor = r.S("no_permintaan");
        _kunjungan.Text = r.S("no_rawat");
        _waktu.Value = r.Dt("tanggal") ?? DateTime.Now;
        if (_jenis.Konsultasi)
        {
            _pengirim.Kode = r.S(_jenis.KolomPengirim!);
            _dikonsuli.Kode = r.S("kd_dokter_dikonsuli");
        }
        for (var i = 0; i < _minta.Length; i++) Tulis(_minta[i], r.S(_jenis.Minta[i].Kolom));
        for (var i = 0; i < _jawab.Length; i++) Tulis(_jawab[i], r.S("j_" + _jenis.Jawab[i].Kolom));
        _waktuJawab.Value = r.Dt("j_waktu") ?? DateTime.Now;
        if (_jenis.PenjawabPetugas) _apoteker.Kode = r.S("j_nip").Length > 0 && _user.IsAdminUtama ? r.S("j_nip")
            : _user.IsAdminUtama ? "" : _user.UserId;
        _input.IsChecked = true;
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

    private Task SimpanAsync()
    {
        var baru = _nomor.Length == 0;
        return RunAsync(async () =>
        {
            var isi = new PermintaanKomunikasi(_kunjungan.Text ?? "", _waktu.Value, _pengirim.Kode, _dikonsuli.Kode,
                _minta.Select(Baca).ToArray());
            if (baru) await _service.TambahAsync(_jenis, isi);
            else await _service.UbahAsync(_jenis, _nomor, isi);
            await SetelahSimpanAsync();
        }, "Permintaan tersimpan.");
    }

    private async Task HapusAsync()
    {
        if (_nomor.Length == 0) { Ui.Err(StatusText, "Pilih permintaan yang akan dihapus."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Hapus", $"Hapus permintaan {_nomor} beserta jawabannya?")) return;
        await RunAsync(async () =>
        {
            await _service.HapusAsync(_jenis, _nomor);
            await SetelahSimpanAsync();
        }, "Permintaan dihapus.");
    }

    private Task JawabAsync() => RunAsync(async () =>
    {
        if (_nomor.Length == 0) throw new InvalidOperationException("Pilih permintaan yang akan dijawab.");
        await _service.JawabAsync(_jenis, _nomor, _waktuJawab.Value, _jawab.Select(Baca).ToArray(), _apoteker.Kode);
        await SetelahSimpanAsync();
    }, "Jawaban tersimpan.");

    private async Task SetelahSimpanAsync()
    {
        Kosongkan();
        // Data bertanggal di luar periode akan tampak hilang bila periode tidak diperlebar.
        await MuatAsync();
    }
}
