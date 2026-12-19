using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Inventaris;

/// <summary>Stok keluar barang non medis / dapur (legacy IPSRSPengeluaran, DapurPengeluaran): pick barang, key in jumlah, save with journal.</summary>
public class LogistikStokKeluarView : PageView
{
    private sealed class Baris(LogistikOpnameBaris item) : INotifyPropertyChanged
    {
        private string _jumlah = "";
        public LogistikOpnameBaris Item { get; } = item;
        public event PropertyChangedEventHandler? PropertyChanged;
        public string Jumlah
        {
            get => _jumlah;
            set
            {
                _jumlah = value ?? "";
                PropertyChanged?.Invoke(this, new(nameof(Jumlah)));
                PropertyChanged?.Invoke(this, new(nameof(Total)));
            }
        }
        public double? Angka => double.TryParse(_jumlah.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
        public string Total => Angka is { } a && a > 0 ? Ui.Money(a * Item.Harga) : "";
    }

    private readonly LogistikStokKeluarService _svc;
    private readonly FarmasiStokRepository _farmasi;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false);
    private readonly TextBox _nomor = new() { IsReadOnly = true };
    private readonly LookupBox _petugas = new();
    private readonly TextBox _ket = Ui.Text(maxLen: 150);
    private readonly ComboBox _permintaan = new() { MinWidth = 260 };
    private List<(string No, string Label)> _permintaanList = [];
    private readonly TextBox _cari = Ui.Text("Cari kode / nama / jenis...");
    private readonly ObservableCollection<Baris> _items = [];
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly TextBlock _total = new() { FontWeight = FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly DataGrid _daftar = Ui.Grid(new Col("no_keluar", "No.Keluar"), new Col("tanggal", "Tanggal"), new Col("petugas", "Petugas"),
        new Col("keterangan", "Keterangan"), new Col("kode_brng", "Kode"), new Col("nama_brng", "Nama Barang"), new Col("jumlah", "Jumlah"),
        new Col("harga", "Harga"), new Col("total", "Total"));
    private readonly TextBox _cariDaftar = Ui.Text("Cari...");
    private readonly PeriodPicker _period = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private readonly LogistikGudang _gudang;
    private string KodeLegacy => SimrsGramedika.Core.Auth.AppSession.CurrentUser?.KodeLegacy ?? "";

    public LogistikStokKeluarView(LogistikGudang gudang)
    {
        _gudang = gudang;
        var settings = DatabaseSettings.Load();
        _svc = new LogistikStokKeluarService(settings, gudang);
        _farmasi = new FarmasiStokRepository(settings);
        _grid.ItemsSource = _items;
        DataGridTextColumn Ro(string h, string path) => new() { Header = h, Binding = new Binding(path), IsReadOnly = true };
        _grid.Columns.Add(new DataGridTextColumn { Header = "Jumlah Keluar", Binding = new Binding(nameof(Baris.Jumlah)) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(120) });
        _grid.Columns.Add(Ro("Kode", "Item.Kode"));
        _grid.Columns.Add(Ro("Nama Barang", "Item.Nama"));
        _grid.Columns.Add(Ro("Jenis", "Item.Jenis"));
        _grid.Columns.Add(Ro("Satuan", "Item.Satuan"));
        _grid.Columns.Add(Ro("Stok", "Item.Stok"));
        _grid.Columns.Add(Ro("Harga", "Item.Harga"));
        _grid.Columns.Add(Ro("Total", nameof(Baris.Total)));
        _grid.CellEditEnded += (_, _) => UpdateTotal();
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await TampilAsync(); };
        _cariDaftar.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await DaftarAsync(); };

        var top = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("No. Keluar"), _nomor, Ui.L("Tanggal"), _tanggal, Ui.L("Petugas"), _petugas),
                Ui.Bar(Ui.L("Keterangan"), _ket),
                Ui.Bar(Ui.L("Permintaan Disetujui"), _permintaan, Ui.Btn("Isi dari Permintaan", async (_, _) => await MuatPermintaanAsync())),
                Ui.Bar(_cari, Ui.Btn("Cari Barang", async (_, _) => await TampilAsync()),
                    Ui.Btn("Simpan", async (_, _) => await SaveAsync()), _total),
                Ui.Hint("Isi kolom Jumlah Keluar pada barang yang dikeluarkan; baris kosong diabaikan. Jumlah tidak boleh melebihi stok."),
            },
        };
        var input = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        input.Children.Add(top);
        input.Children.Add(_grid);

        var daftar = new DockPanel();
        var bar = Ui.Bar(_cariDaftar, _period, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()), Ui.Btn("Batalkan Transaksi Terpilih", async (_, _) => await BatalAsync()));
        DockPanel.SetDock(bar, Dock.Top);
        daftar.Children.Add(bar);
        daftar.Children.Add(_daftar);

        Build(gudang == LogistikGudang.Dapur ? "Stok Keluar Dapur" : "Stok Keluar Non Medis",
            new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            "Barang keluar: stok berkurang, riwayat barang tercatat, dan dijurnal ke akun Stok Keluar (Pengaturan Rekening).");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            _petugas.SetItems(await _farmasi.PetugasAsync());
            _petugas.Kode = SimrsGramedika.Core.Auth.AppSession.CurrentUser?.UserId ?? "";
            _permintaanList = await _svc.PermintaanDisetujuiAsync();
            _permintaan.ItemsSource = _permintaanList.Select(x => x.Label).ToList();
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
        });
        await TampilAsync();
        await DaftarAsync();
    }

    private async Task TampilAsync() => await RunAsync(async () =>
    {
        var list = await _svc.BarangAsync(_cari.Text);
        var terisi = _items.Where(b => b.Angka is > 0).ToList();
        _items.Clear();
        foreach (var b in terisi) _items.Add(b);
        foreach (var b in list.Where(b => terisi.All(t => t.Item.Kode != b.Kode))) _items.Add(new Baris(b));
        UpdateTotal();
        Ui.Info(StatusText, list.Count == 500 ? "500 barang pertama — persempit pencarian." : $"{list.Count} barang");
    });

    private async Task MuatPermintaanAsync()
    {
        if (_permintaan.SelectedIndex < 0 || _permintaan.SelectedIndex >= _permintaanList.Count) { Ui.Err(StatusText, "Pilih permintaan dulu."); return; }
        var no = _permintaanList[_permintaan.SelectedIndex].No;
        await RunAsync(async () =>
        {
            var isi = await _svc.BacaPermintaanAsync(no);
            _ket.Text = isi.Keterangan;
            _items.Clear();
            foreach (var l in isi.Baris) _items.Add(new Baris(l.Item) { Jumlah = l.Jumlah > 0 ? l.Jumlah.ToString("0.##", Ui.Id) : "" });
            await TampilAsync();
            if (isi.Kurang > 0) Ui.Err(StatusText, $"Permintaan {no}: {isi.Kurang} barang stoknya tidak mencukupi, jumlahnya dikosongkan.");
            else Ui.Info(StatusText, $"Permintaan {no}: {isi.Baris.Count} barang dimuat.");
        });
    }

    private void UpdateTotal()
    {
        var diisi = _items.Where(b => b.Angka is > 0).ToList();
        _total.Text = $"{diisi.Count} barang · Total {Ui.Money(diisi.Sum(b => b.Angka!.Value * b.Item.Harga))}";
    }

    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(_ket.Text)) { Ui.Err(StatusText, "Keterangan wajib diisi."); return; }
        if (_petugas.Kode.Length == 0) { Ui.Err(StatusText, "Petugas wajib dipilih."); return; }
        var salah = _items.FirstOrDefault(b => b.Jumlah.Trim().Length > 0 && b.Angka is not >= 0);
        if (salah is not null) { Ui.Err(StatusText, $"Jumlah {salah.Item.Nama} bukan angka yang valid."); return; }
        var lebih = _items.FirstOrDefault(b => b.Angka is { } a && a > b.Item.Stok);
        if (lebih is not null) { Ui.Err(StatusText, $"Stok {lebih.Item.Nama} tidak mencukupi (sisa {lebih.Item.Stok:0.##})."); return; }
        var baris = _items.Where(b => b.Angka is > 0).Select(b => new LogistikKeluarBaris(b.Item.Kode, b.Angka!.Value)).ToList();
        if (baris.Count == 0) { Ui.Err(StatusText, "Belum ada barang yang dikeluarkan."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Simpan stok keluar {baris.Count} barang?")) return;
        await RunAsync(async () =>
        {
            var no = await _svc.SimpanAsync(_tanggal.Value, _petugas.Kode, _ket.Text!, baris, KodeLegacy);
            _items.Clear();
            await TampilAsync();
            await DaftarAsync();
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
            Ui.Ok(StatusText, $"Stok keluar {no} tersimpan.");
        });
    }

    private async Task BatalAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih baris pada daftar terlebih dahulu."); return; }
        var no = r.S("no_keluar");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Transaksi", $"Batalkan transaksi {no} seluruhnya? Stok dikembalikan, jurnal balik dibuat, dan datanya DIHAPUS.")) return;
        await RunAsync(async () =>
        {
            await new LogistikBatalService(DatabaseSettings.Load(), _gudang).StokKeluarAsync(no, KodeLegacy);
            await ReloadAsync();
            Ui.Ok(StatusText, $"{no} dibatalkan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
        Ui.Fill(_daftar, await _svc.DaftarAsync(_period.From, _period.To, _cariDaftar.Text)));
}
