using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Keuangan;

/// <summary>Penagihan Piutang Pasien: susun tagihan per penjamin, daftar tagihan, rincian, dan status.</summary>
public sealed class PenagihanPiutangView : PageView
{
    public sealed class Baris(Row asal) : INotifyPropertyChanged
    {
        private bool _pilih;
        public event PropertyChangedEventHandler? PropertyChanged;
        public bool Pilih { get => _pilih; set { _pilih = value; PropertyChanged?.Invoke(this, new(nameof(Pilih))); } }
        public string NoRawat => asal.S("no_rawat");
        public string Tanggal => asal.Dt("tgl_piutang")?.ToString("dd-MM-yyyy") ?? "";
        public string NoRm => asal.S("no_rkm_medis");
        public string Pasien => asal.S("nm_pasien");
        public string Layanan => asal.S("status_lanjut");
        public string Peserta => asal.S("no_peserta");
        public string Perusahaan => asal.S("nama_perusahaan");
        public double Sisa => asal.D("sisa");
    }

    private readonly PenagihanPiutangService _svc;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false), _tempo = new(DateTime.Today.AddDays(30), withTime: false);
    private readonly TextBox _nomor = new() { IsReadOnly = true };
    private readonly LookupBox _penjamin = new(), _petugas = new(), _menyetujui = new(), _rekening = new();
    private readonly ComboBox _layanan = Ui.Choice(["Semua", "Ralan", "Ranap"]);
    private readonly ComboBox _status = Ui.Choice(new[] { "Semua" }.Concat(PenagihanPiutangService.Status));
    private readonly CheckBox _belumDitagih = new() { Content = "Hanya yang belum pernah ditagih", IsChecked = true };
    private readonly TextBox _catatan = Ui.Text("Catatan"), _cari = Ui.Text("Cari rawat / RM / nama..."), _cariTagihan = Ui.Text("Cari...");
    private readonly PeriodPicker _periode = new(false, DateTime.Today.AddMonths(-1));
    private readonly ObservableCollection<Baris> _items = [];
    private readonly DataGrid _piutang = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly DataGrid _tagihan = Ui.Grid(new("no_tagihan", "No. Tagihan"), new("tanggal", "Tanggal"), new("tanggaltempo", "Jatuh Tempo"), new("png_jawab", "Penjamin"),
        new("status", "Status"), new("jumlah", "Jml"), new("total", "Total"), new("petugas", "Petugas"), new("penyetuju", "Menyetujui"),
        new("nama_bank", "Bank"), new("no_rek", "No. Rek"), new("catatan", "Catatan"));
    private readonly DataGrid _rincian = Ui.Grid(new("no_rawat", "No. Rawat"), new("tgl_piutang", "Tgl. Piutang"), new("no_rkm_medis", "No. RM"), new("nm_pasien", "Pasien"),
        new("no_peserta", "No. Peserta"), new("nama_perusahaan", "Perusahaan"), new("status_lanjut", "Layanan"), new("sisapiutang", "Piutang"));
    private readonly TextBlock _total = new() { FontWeight = Avalonia.Media.FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private string _pjDimuat = "";

    public PenagihanPiutangView(AuthenticatedUser user)
    {
        _svc = new PenagihanPiutangService(DatabaseSettings.Load(), user);
        _layanan.SelectedIndex = 0;
        _status.SelectedIndex = 0;

        _piutang.ItemsSource = _items;
        _piutang.Columns.Add(new DataGridTemplateColumn
        {
            Header = "Pilih",
            CellTemplate = new FuncDataTemplate<Baris>((_, _) =>
            {
                var cek = new CheckBox { [!Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty] = new Binding(nameof(Baris.Pilih)) { Mode = BindingMode.TwoWay } };
                cek.IsCheckedChanged += (_, _) => Hitung();
                return cek;
            }),
        });
        foreach (var (h, p) in new[] { ("No. Rawat", "NoRawat"), ("Tgl. Piutang", "Tanggal"), ("No. RM", "NoRm"), ("Pasien", "Pasien"), ("Layanan", "Layanan"),
                     ("No. Peserta", "Peserta"), ("Perusahaan", "Perusahaan"), ("Sisa", "Sisa") })
            _piutang.Columns.Add(new DataGridTextColumn { Header = h, Binding = new Binding(p), IsReadOnly = true });

        _cari.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await MuatAsync(); };
        _cariTagihan.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await DaftarAsync(); };
        _tagihan.SelectionChanged += async (_, _) => await RincianAsync();

        var buat = new DockPanel();
        var form = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("Nomor"), _nomor, Ui.L("Tanggal"), _tanggal, Ui.L("Jatuh tempo"), _tempo),
                Ui.Bar(Ui.L("Petugas"), _petugas, Ui.L("Menyetujui"), _menyetujui),
                Ui.Bar(Ui.L("Rekening tujuan"), _rekening, Ui.L("Catatan"), _catatan),
                Ui.Bar(Ui.L("Penjamin"), _penjamin, Ui.L("Layanan"), _layanan, _belumDitagih, _cari, Ui.Btn("Tampilkan", async (_, _) => await MuatAsync())),
                Ui.Bar(Ui.Btn("Pilih Semua", (_, _) => { foreach (var b in _items) b.Pilih = true; Hitung(); }),
                    Ui.Btn("Bersihkan", (_, _) => { foreach (var b in _items) b.Pilih = false; Hitung(); }),
                    Ui.Btn("Simpan Tagihan", async (_, _) => await SimpanAsync()), _total),
            },
        };
        DockPanel.SetDock(form, Dock.Top);
        buat.Children.Add(form);
        buat.Children.Add(_piutang);

        var daftar = new DockPanel();
        var bar = Ui.Bar(_cariTagihan, _periode, Ui.L("Status"), _status, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()),
            Ui.Btn("Tandai Sudah Dibayar", async (_, _) => await StatusAsync("Sudah Dibayar")),
            Ui.Btn("Kembalikan ke Proses", async (_, _) => await StatusAsync("Proses Penagihan")));
        if (_svc.BolehHapus) bar = Ui.Bar(bar, Ui.Btn("Hapus", async (_, _) => await HapusAsync()));
        DockPanel.SetDock(bar, Dock.Top);
        daftar.Children.Add(bar);
        var bagi = new Grid { RowDefinitions = new RowDefinitions("*,4,*") };
        var garis = new GridSplitter { ResizeDirection = GridResizeDirection.Rows };
        Grid.SetRow(garis, 1);
        Grid.SetRow(_rincian, 2);
        bagi.Children.Add(_tagihan);
        bagi.Children.Add(garis);
        bagi.Children.Add(_rincian);
        daftar.Children.Add(bagi);

        Build("Penagihan Piutang Pasien", new TabControl { Items = { new TabItem { Header = "Buat Tagihan", Content = buat }, new TabItem { Header = "Daftar Tagihan", Content = daftar } } },
            "Pilih penjamin, centang piutang yang ditagih, lalu simpan. Penagihan tidak membuat jurnal.");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            var r = await _svc.ReferensiAsync();
            _penjamin.SetItems(r.Penjamin);
            _petugas.SetItems(r.Pegawai);
            _menyetujui.SetItems(r.Pegawai);
            _rekening.SetItems(r.Rekening);
            _petugas.Kode = AppSession.CurrentUser?.UserId ?? "";
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
        });
        await DaftarAsync();
    }

    private void Hitung() => _total.Text = $"{_items.Count(b => b.Pilih)} dipilih · {Ui.Money(_items.Where(b => b.Pilih).Sum(b => b.Sisa))}";

    private async Task MuatAsync() => await RunAsync(async () =>
    {
        _items.Clear();
        _pjDimuat = "";
        if (_penjamin.Kode.Length == 0) { Hitung(); Ui.Info(StatusText, "Pilih penjamin, lalu tekan Tampilkan."); return; }
        var layanan = _layanan.SelectedIndex > 0 ? (string)_layanan.SelectedItem! : "";
        foreach (var r in await _svc.PiutangAsync(_penjamin.Kode, layanan, _belumDitagih.IsChecked == true, _cari.Text)) _items.Add(new Baris(r));
        _pjDimuat = _penjamin.Kode;
        Hitung();
        Ui.Info(StatusText, $"{_items.Count} piutang");
    });

    private async Task SimpanAsync()
    {
        if (_penjamin.Kode != _pjDimuat) { Ui.Err(StatusText, "Penjamin berubah; tekan Tampilkan lagi."); return; }
        var pilih = _items.Where(b => b.Pilih).ToList();
        if (pilih.Count == 0) { Ui.Err(StatusText, "Belum ada piutang yang dicentang."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan Tagihan", $"Tagihkan {pilih.Count} piutang senilai {Ui.Money(pilih.Sum(b => b.Sisa))} ke {_penjamin.Nama}?")) return;
        await RunAsync(async () =>
        {
            var no = await _svc.SimpanAsync(_tanggal.Value, _tempo.Value, _petugas.Kode, _menyetujui.Kode, _pjDimuat, _rekening.Kode, _catatan.Text ?? "",
                pilih.Select(b => b.NoRawat).ToList());
            _catatan.Text = "";
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
            await MuatAsync(); await DaftarAsync();
            Ui.Ok(StatusText, $"{no} tersimpan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
    {
        var status = _status.SelectedIndex > 0 ? (string)_status.SelectedItem! : "";
        Ui.Fill(_tagihan, await _svc.DaftarAsync(_periode.From, _periode.To, status, _cariTagihan.Text));
        Ui.Fill(_rincian, []);
    });

    private async Task RincianAsync()
    {
        if (Ui.Selected<Row>(_tagihan) is { } r) await RunAsync(async () => Ui.Fill(_rincian, await _svc.RincianAsync(r.S("no_tagihan"))));
    }

    private async Task StatusAsync(string status)
    {
        if (Ui.Selected<Row>(_tagihan) is not { } r) { Ui.Err(StatusText, "Pilih tagihan."); return; }
        var no = r.S("no_tagihan");
        if (!await Dialogs.ConfirmAsync(this, "Ubah Status", $"Ubah status {no} menjadi {status}?")) return;
        await RunAsync(async () => { await _svc.UbahStatusAsync(no, status); await DaftarAsync(); Ui.Ok(StatusText, $"{no}: {status}."); });
    }

    private async Task HapusAsync()
    {
        if (Ui.Selected<Row>(_tagihan) is not { } r) { Ui.Err(StatusText, "Pilih tagihan."); return; }
        var no = r.S("no_tagihan");
        if (!await Dialogs.ConfirmAsync(this, "Hapus", $"Hapus tagihan {no}?")) return;
        await RunAsync(async () => { await _svc.HapusAsync(no); await DaftarAsync(); Ui.Ok(StatusText, $"{no} dihapus."); });
    }
}
