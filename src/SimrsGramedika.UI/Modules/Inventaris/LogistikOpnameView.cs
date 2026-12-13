using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Inventaris;

/// <summary>Stok opname barang non medis / dapur (legacy IPSRSInputStok, DapurInputStok): list barang, key in the counted stock, save.</summary>
public class LogistikOpnameView : PageView
{
    private sealed class Baris(LogistikOpnameBaris item) : INotifyPropertyChanged
    {
        private string _real = "";
        public LogistikOpnameBaris Item { get; } = item;
        public event PropertyChangedEventHandler? PropertyChanged;
        public string Real
        {
            get => _real;
            set
            {
                _real = value ?? "";
                PropertyChanged?.Invoke(this, new(nameof(Real)));
                PropertyChanged?.Invoke(this, new(nameof(Hilang)));
                PropertyChanged?.Invoke(this, new(nameof(Lebih)));
            }
        }
        public double? Angka => double.TryParse(_real.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
        public string Hilang => Angka is { } a && a >= 0 ? Fmt(Math.Max(Item.Stok - a, 0)) : "";
        public string Lebih => Angka is { } a && a >= 0 ? Fmt(Math.Max(a - Item.Stok, 0)) : "";
    }

    private static string Fmt(double v) => v.ToString("0.##", Ui.Id);

    private readonly LogistikOpnameService _svc;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false);
    private readonly TextBox _ket = Ui.Text(maxLen: 60);
    private readonly TextBox _cari = Ui.Text("Cari kode / nama / satuan / jenis...");
    private readonly ComboBox _tampil = new() { ItemsSource = new[] { "Belum diopname", "Sudah diopname" }, SelectedIndex = 0 };
    private readonly ObservableCollection<Baris> _items = [];
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly TextBlock _total = new() { FontWeight = FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly DataGrid _daftar = Ui.Grid(new Col("tanggal", "Tanggal"), new Col("kode_brng", "Kode"), new Col("nama_brng", "Nama Barang"),
        new Col("h_beli", "Harga"), new Col("stok", "Stok"), new Col("real", "Real"), new Col("selisih", "Hilang"), new Col("nomihilang", "Nilai Hilang"),
        new Col("lebih", "Lebih"), new Col("nomilebih", "Nilai Lebih"), new Col("keterangan", "Keterangan"));
    private readonly TextBox _cariDaftar = Ui.Text("Cari...");
    private readonly PeriodPicker _period = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private string KodeLegacy => SimrsGramedika.Core.Auth.AppSession.CurrentUser?.KodeLegacy ?? "";

    public LogistikOpnameView(LogistikGudang gudang)
    {
        _svc = new LogistikOpnameService(DatabaseSettings.Load(), gudang);
        _grid.ItemsSource = _items;
        DataGridTextColumn Ro(string h, string path) => new() { Header = h, Binding = new Binding(path), IsReadOnly = true };
        _grid.Columns.Add(new DataGridTextColumn { Header = "Real (hitung fisik)", Binding = new Binding(nameof(Baris.Real)) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(130) });
        _grid.Columns.Add(Ro("Kode", "Item.Kode"));
        _grid.Columns.Add(Ro("Nama Barang", "Item.Nama"));
        _grid.Columns.Add(Ro("Jenis", "Item.Jenis"));
        _grid.Columns.Add(Ro("Satuan", "Item.Satuan"));
        _grid.Columns.Add(Ro("Harga", "Item.Harga"));
        _grid.Columns.Add(Ro("Stok Sistem", "Item.Stok"));
        _grid.Columns.Add(Ro("Hilang", nameof(Baris.Hilang)));
        _grid.Columns.Add(Ro("Lebih", nameof(Baris.Lebih)));
        _grid.CellEditEnded += (_, _) => UpdateTotal();
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await TampilAsync(); };
        _cariDaftar.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await DaftarAsync(); };

        var top = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("Tanggal Opname"), _tanggal, Ui.L("Keterangan"), _ket),
                Ui.Bar(_tampil, _cari, Ui.Btn("Tampilkan", async (_, _) => await TampilAsync()),
                    Ui.Btn("Simpan", async (_, _) => await SaveAsync()), _total),
                Ui.Hint("Isi kolom Real dengan hasil hitung fisik; baris yang Real-nya kosong tidak disimpan. Stok barang diganti dengan angka Real."),
            },
        };
        var input = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        input.Children.Add(top);
        input.Children.Add(_grid);

        var daftar = new DockPanel();
        var bar = Ui.Bar(_cariDaftar, _period, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()));
        DockPanel.SetDock(bar, Dock.Top);
        daftar.Children.Add(bar);
        daftar.Children.Add(_daftar);

        Build(gudang == LogistikGudang.Dapur ? "Stok Opname Barang Dapur" : "Stok Opname Barang Non Medis",
            new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            "Stok sistem diganti dengan hasil hitung fisik; selisih kurang/lebih dicatat di tabel opname dan riwayat barang.");
    }

    public override async Task ReloadAsync()
    {
        await TampilAsync();
        await DaftarAsync();
    }

    private async Task TampilAsync() => await RunAsync(async () =>
    {
        var list = await _svc.BarangAsync(_tanggal.Value, _cari.Text, _tampil.SelectedIndex == 0);
        _items.Clear();
        foreach (var b in list) _items.Add(new Baris(b));
        UpdateTotal();
        Ui.Info(StatusText, list.Count == 500 ? "500 barang pertama — persempit pencarian." : $"{list.Count} barang");
    });

    private void UpdateTotal()
    {
        var diisi = _items.Where(b => b.Angka is >= 0).ToList();
        var hilang = diisi.Sum(b => Math.Max(b.Item.Stok - b.Angka!.Value, 0) * b.Item.Harga);
        var lebih = diisi.Sum(b => Math.Max(b.Angka!.Value - b.Item.Stok, 0) * b.Item.Harga);
        _total.Text = $"{diisi.Count} diisi · Nilai hilang {Ui.Money(hilang)} · lebih {Ui.Money(lebih)}";
    }

    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(_ket.Text)) { Ui.Err(StatusText, "Keterangan wajib diisi."); return; }
        var salah = _items.FirstOrDefault(b => b.Real.Trim().Length > 0 && b.Angka is not >= 0);
        if (salah is not null) { Ui.Err(StatusText, $"Real {salah.Item.Nama} bukan angka yang valid."); return; }
        var baris = _items.Where(b => b.Angka is >= 0).Select(b => (b.Item.Kode, b.Angka!.Value)).ToList();
        if (baris.Count == 0) { Ui.Err(StatusText, "Belum ada barang yang diisi hasil hitungnya."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Simpan stok opname {baris.Count} barang?")) return;
        await RunAsync(async () =>
        {
            await _svc.SimpanAsync(_tanggal.Value, _ket.Text!, baris, KodeLegacy);
            await TampilAsync();
            await DaftarAsync();
            Ui.Ok(StatusText, $"Stok opname {baris.Count} barang tersimpan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
        Ui.Fill(_daftar, await _svc.DaftarAsync(_period.From, _period.To, _cariDaftar.Text)));
}
