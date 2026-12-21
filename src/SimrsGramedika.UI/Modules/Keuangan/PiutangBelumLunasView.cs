using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Keuangan;

/// <summary>Piutang Belum Lunas (KeuanganPiutangBelumLunas): pilih akun piutang, lalu bayar banyak nota pasien sekaligus.</summary>
public sealed class PiutangBelumLunasView : PageView
{
    private static decimal Angka(string? s) => decimal.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;

    public sealed class Baris(PiutangPerAkun asal) : INotifyPropertyChanged
    {
        private string _cicilan = "", _diskon = "", _tak = "";
        public PiutangPerAkun Asal { get; } = asal;
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Ubah(string n) { PropertyChanged?.Invoke(this, new(n)); PropertyChanged?.Invoke(this, new(nameof(Jumlah))); }
        public string Cicilan { get => _cicilan; set { _cicilan = value ?? ""; Ubah(nameof(Cicilan)); } }
        public string Diskon { get => _diskon; set { _diskon = value ?? ""; Ubah(nameof(Diskon)); } }
        public string TidakTerbayar { get => _tak; set { _tak = value ?? ""; Ubah(nameof(TidakTerbayar)); } }
        public decimal Jumlah => Angka(_cicilan) + Angka(_diskon) + Angka(_tak);
        public BayarMasalBaris Data => new(Asal.NoRawat, Asal.Sisa, Angka(_cicilan), Angka(_diskon), Angka(_tak));
    }

    private readonly PiutangPasienService _svc;
    private readonly ComboBox _akun = new() { MinWidth = 240 }, _akunBayar = new() { MinWidth = 220 };
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false);
    private readonly TextBox _cari = Ui.Text("Cari rawat / RM / nama..."), _catatan = Ui.Text("Keterangan pembayaran");
    private readonly ObservableCollection<Baris> _items = [];
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly TextBlock _total = new() { FontWeight = Avalonia.Media.FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };

    public PiutangBelumLunasView(AuthenticatedUser user)
    {
        _svc = new PiutangPasienService(DatabaseSettings.Load(), user);
        _grid.ItemsSource = _items;
        DataGridTextColumn Ro(string h, string path) => new() { Header = h, Binding = new Binding(path), IsReadOnly = true };
        DataGridTextColumn Rw(string h, string path) => new() { Header = h, Binding = new Binding(path) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(110) };
        _grid.Columns.Add(Ro("No. Rawat", "Asal.NoRawat"));
        _grid.Columns.Add(Ro("Tgl. Piutang", "Asal.Tanggal"));
        _grid.Columns.Add(Ro("Pasien", "Asal.Pasien"));
        _grid.Columns.Add(Ro("Status", "Asal.Status"));
        _grid.Columns.Add(Ro("Total", "Asal.Total"));
        _grid.Columns.Add(Ro("Sisa", "Asal.Sisa"));
        _grid.Columns.Add(Ro("Jatuh Tempo", "Asal.JatuhTempo"));
        _grid.Columns.Add(Rw("Bayar", nameof(Baris.Cicilan)));
        _grid.Columns.Add(Rw("Diskon", nameof(Baris.Diskon)));
        _grid.Columns.Add(Rw("Tdk Terbayar", nameof(Baris.TidakTerbayar)));
        _grid.CellEditEnded += (_, _) => Hitung();
        _akun.SelectionChanged += async (_, _) => await MuatAsync();
        _cari.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await MuatAsync(); };

        var top = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("Akun piutang"), _akun, _cari, Ui.Btn("Tampilkan", async (_, _) => await MuatAsync())),
                Ui.Bar(Ui.L("Tgl. bayar"), _tanggal, Ui.L("Akun bayar"), _akunBayar, Ui.L("Keterangan"), _catatan),
                Ui.Bar(Ui.Btn("Isi Bayar = Sisa (semua)", (_, _) => { foreach (var b in _items) b.Cicilan = b.Asal.Sisa.ToString("0.####", CultureInfo.InvariantCulture); Hitung(); }),
                    Ui.Btn("Bersihkan", (_, _) => { foreach (var b in _items) { b.Cicilan = b.Diskon = b.TidakTerbayar = ""; } Hitung(); }),
                    Ui.Btn("Simpan Pembayaran", async (_, _) => await SimpanAsync()), _total),
            },
        };
        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);
        root.Children.Add(_grid);
        Build("Piutang Belum Lunas", root, "Pilih akun piutang (cara bayar), isi Bayar / Diskon / Tdk Terbayar pada nota yang dilunasi, lalu simpan. Semua nota disimpan dalam satu transaksi.");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            _akun.ItemsSource = (await _svc.DaftarAkunPiutangAsync()).Select(a => a.Nama).ToList();
            _akunBayar.ItemsSource = await _svc.AkunBayarAsync();
            if (_akun.SelectedIndex < 0 && _akun.ItemCount > 0) _akun.SelectedIndex = 0;
            if (_akunBayar.SelectedIndex < 0 && _akunBayar.ItemCount > 0) _akunBayar.SelectedIndex = 0;
        });
    }

    private async Task MuatAsync()
    {
        if (_akun.SelectedItem is not string nama) return;
        await RunAsync(async () =>
        {
            _items.Clear();
            foreach (var r in await _svc.BelumLunasPerAkunAsync(nama, _cari.Text ?? "")) _items.Add(new Baris(r));
            Hitung();
            Ui.Info(StatusText, $"{_items.Count} nota belum lunas");
        });
    }

    private void Hitung() => _total.Text = $"Sisa {Ui.Money((double)_items.Sum(b => b.Asal.Sisa))} · akan dibayar {Ui.Money((double)_items.Sum(b => b.Jumlah))}";

    private async Task SimpanAsync()
    {
        if (_akun.SelectedItem is not string nama || _akunBayar.SelectedItem is not string bayar) { Ui.Err(StatusText, "Pilih akun piutang dan akun bayar."); return; }
        var baris = _items.Where(b => b.Jumlah > 0).Select(b => b.Data).ToList();
        if (baris.Count == 0) { Ui.Err(StatusText, "Belum ada nota yang dibayar."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan Pembayaran", $"Bayar {baris.Count} nota senilai {Ui.Money((double)baris.Sum(b => b.Cicilan + b.Diskon + b.TidakTerbayar))}?")) return;
        await RunAsync(async () =>
        {
            var n = await _svc.BayarBanyakAsync(nama, bayar, _tanggal.Value, _catatan.Text ?? "", baris);
            await MuatAsync();
            Ui.Ok(StatusText, $"{n} nota dibayar.");
        });
    }
}
