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

/// <summary>Retur ke suplier barang non medis / dapur (legacy IPSRSReturBeli, DapurReturBeli).</summary>
public class LogistikReturBeliView : PageView
{
    private static double Angka(string s) => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    private static string Fmt(double v) => v.ToString("0.##", Ui.Id);

    private sealed class Baris(LogistikOpnameBaris item) : INotifyPropertyChanged
    {
        private string _jumlah = "", _harga = Fmt(item.Harga);
        public LogistikOpnameBaris Item { get; } = item;
        public string NoFaktur { get; set; } = "";
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Ubah() => PropertyChanged?.Invoke(this, new(nameof(Total)));
        public string Jumlah { get => _jumlah; set { _jumlah = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Jumlah))); Ubah(); } }
        public string Harga { get => _harga; set { _harga = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Harga))); Ubah(); } }
        public double JumlahAngka => Angka(_jumlah);
        public LogistikReturBaris Data => new(Item.Kode, JumlahAngka, Angka(_harga), NoFaktur ?? "");
        public string Total => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga)) : "";
    }

    private readonly LogistikReturBeliService _svc;
    private readonly FarmasiStokRepository _farmasi;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false);
    private readonly TextBox _nomor = new() { IsReadOnly = true };
    private readonly TextBox _catatan = Ui.Text("Catatan (maks. 40 karakter)");
    private readonly LookupBox _suplier = new(), _petugas = new();
    private readonly TextBox _cari = Ui.Text("Cari kode / nama / jenis...");
    private readonly ObservableCollection<Baris> _items = [];
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly TextBlock _total = new() { FontWeight = FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly DataGrid _daftar = Ui.Grid(new Col("no_retur_beli", "No.Retur"), new Col("tgl_retur", "Tanggal"), new Col("nama_suplier", "Suplier"), new Col("petugas", "Petugas"),
        new Col("catatan", "Catatan"), new Col("no_faktur", "No.Faktur"), new Col("kode_brng", "Kode"), new Col("nama_brng", "Nama Barang"),
        new Col("jml_retur", "Jumlah"), new Col("h_retur", "Harga Retur"), new Col("total", "Total"), new Col("total_retur", "Total Retur"));
    private readonly TextBox _cariDaftar = Ui.Text("Cari...");
    private readonly PeriodPicker _period = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private readonly LogistikGudang _gudang;
    private string KodeLegacy => SimrsGramedika.Core.Auth.AppSession.CurrentUser?.KodeLegacy ?? "";

    public LogistikReturBeliView(LogistikGudang gudang)
    {
        _gudang = gudang;
        var settings = DatabaseSettings.Load();
        _svc = new LogistikReturBeliService(settings, gudang);
        _farmasi = new FarmasiStokRepository(settings);
        _grid.ItemsSource = _items;
        DataGridTextColumn Ro(string h, string path) => new() { Header = h, Binding = new Binding(path), IsReadOnly = true };
        DataGridTextColumn Rw(string h, string path, double w) => new() { Header = h, Binding = new Binding(path) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(w) };
        _grid.Columns.Add(Rw("Jumlah Retur", nameof(Baris.Jumlah), 100));
        _grid.Columns.Add(Ro("Kode", "Item.Kode"));
        _grid.Columns.Add(Ro("Nama Barang", "Item.Nama"));
        _grid.Columns.Add(Ro("Satuan", "Item.Satuan"));
        _grid.Columns.Add(Ro("Stok", "Item.Stok"));
        _grid.Columns.Add(Rw("Harga Retur", nameof(Baris.Harga), 110));
        _grid.Columns.Add(Rw("No.Faktur", nameof(Baris.NoFaktur), 140));
        _grid.Columns.Add(Ro("Total", nameof(Baris.Total)));
        _grid.CellEditEnded += (_, _) => UpdateTotal();
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await TampilAsync(); };
        _cariDaftar.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await DaftarAsync(); };

        var top = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("No. Retur"), _nomor, Ui.L("Tanggal"), _tanggal, Ui.L("Suplier"), _suplier, Ui.L("Petugas"), _petugas),
                Ui.Bar(Ui.L("Catatan"), _catatan),
                Ui.Bar(_cari, Ui.Btn("Cari Barang", async (_, _) => await TampilAsync()), Ui.Btn("Simpan", async (_, _) => await SaveAsync()), _total),
                Ui.Hint("Isi Jumlah Retur pada barang yang dikembalikan ke suplier (tidak boleh melebihi stok). Harga Retur dan No.Faktur boleh diubah."),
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

        Build(gudang == LogistikGudang.Dapur ? "Retur Ke Suplier Dapur" : "Retur Ke Suplier Non Medis",
            new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            "Retur ke suplier: stok barang berkurang, riwayat tercatat, dan dijurnal (Kontra Retur Beli terhadap Retur Beli).");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            _suplier.SetItems(await _svc.SuplierAsync());
            _petugas.SetItems(await _farmasi.PetugasAsync());
            _petugas.Kode = SimrsGramedika.Core.Auth.AppSession.CurrentUser?.UserId ?? "";
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
        });
        await TampilAsync();
        await DaftarAsync();
    }

    private async Task TampilAsync() => await RunAsync(async () =>
    {
        var list = await _svc.BarangAsync(_cari.Text);
        var terisi = _items.Where(b => b.JumlahAngka > 0).ToList();
        _items.Clear();
        foreach (var b in terisi) _items.Add(b);
        foreach (var b in list.Where(b => terisi.All(t => t.Item.Kode != b.Kode))) _items.Add(new Baris(b));
        UpdateTotal();
        Ui.Info(StatusText, list.Count == 500 ? "500 barang pertama — persempit pencarian." : $"{list.Count} barang");
    });

    private void UpdateTotal() => _total.Text = "Total retur " + Ui.Money(LogistikReturBeliService.Total(_items.Select(b => b.Data)));

    private async Task SaveAsync()
    {
        if (_suplier.Kode.Length == 0) { Ui.Err(StatusText, "Suplier wajib dipilih."); return; }
        if (_petugas.Kode.Length == 0) { Ui.Err(StatusText, "Petugas wajib dipilih."); return; }
        if ((_catatan.Text ?? "").Trim().Length == 0) { Ui.Err(StatusText, "Catatan wajib diisi."); return; }
        var salah = _items.FirstOrDefault(b => b.Jumlah.Trim().Length > 0 && b.JumlahAngka < 0);
        if (salah is not null) { Ui.Err(StatusText, $"Jumlah {salah.Item.Nama} tidak valid."); return; }
        var lebih = _items.FirstOrDefault(b => b.JumlahAngka > b.Item.Stok);
        if (lebih is not null) { Ui.Err(StatusText, $"Stok {lebih.Item.Nama} tidak mencukupi."); return; }
        var baris = _items.Where(b => b.JumlahAngka > 0).Select(b => b.Data).ToList();
        if (baris.Count == 0) { Ui.Err(StatusText, "Belum ada barang yang diretur."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Simpan retur {baris.Count} barang?")) return;
        await RunAsync(async () =>
        {
            var no = await _svc.SimpanAsync(_tanggal.Value, _suplier.Kode, _petugas.Kode, _catatan.Text!, baris, KodeLegacy);
            _items.Clear();
            _catatan.Text = "";
            await TampilAsync();
            await DaftarAsync();
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
            Ui.Ok(StatusText, $"Retur {no} tersimpan.");
        });
    }

    private async Task BatalAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih baris pada daftar terlebih dahulu."); return; }
        var no = r.S("no_retur_beli");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Transaksi", $"Batalkan transaksi {no} seluruhnya? Stok dikembalikan, jurnal balik dibuat, dan datanya DIHAPUS.")) return;
        await RunAsync(async () =>
        {
            await new LogistikBatalService(DatabaseSettings.Load(), _gudang).ReturBeliAsync(no, KodeLegacy);
            await ReloadAsync();
            Ui.Ok(StatusText, $"{no} dibatalkan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
        Ui.Fill(_daftar, await _svc.DaftarAsync(_period.From, _period.To, _cariDaftar.Text)));
}
