using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Inventaris;

/// <summary>Pengadaan barang toko (legacy TokoPembelian): faktur, barang, diskon, PPN, meterai, akun bayar, dan harga pokok/jual opsional.</summary>
public class TokoPengadaanView : PageView
{
    private static double Angka(string s) => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;

    private sealed class Baris(TokoBarangBeli item) : INotifyPropertyChanged
    {
        private string _jumlah = "", _harga = Fmt(item.HBeli), _dis = "0", _dasar = Fmt(item.Dasar), _dist = Fmt(item.Distributor), _gros = Fmt(item.Grosir), _ret = Fmt(item.Retail);
        public TokoBarangBeli Item { get; } = item;
        public bool UbahHarga { get; set; }
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Ubah() { foreach (var n in new[] { nameof(Subtotal), nameof(Diskon), nameof(Total) }) PropertyChanged?.Invoke(this, new(n)); }
        public string Jumlah { get => _jumlah; set { _jumlah = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Jumlah))); Ubah(); } }
        public string Harga { get => _harga; set { _harga = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Harga))); Ubah(); } }
        public string Dis { get => _dis; set { _dis = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Dis))); Ubah(); } }
        public string Dasar { get => _dasar; set { _dasar = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Dasar))); } }
        public string Distributor { get => _dist; set { _dist = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Distributor))); } }
        public string Grosir { get => _gros; set { _gros = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Grosir))); } }
        public string Retail { get => _ret; set { _ret = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Retail))); } }
        public double JumlahAngka => Angka(_jumlah);
        public TokoBeliBaris Data => new(Item.Kode, JumlahAngka, Angka(_harga), Angka(_dis), UbahHarga, Angka(_dasar), Angka(_dist), Angka(_gros), Angka(_ret));
        public string Subtotal => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga)) : "";
        public string Diskon => JumlahAngka > 0 ? Fmt(Math.Round(JumlahAngka * Angka(_harga) * Angka(_dis) / 100, MidpointRounding.AwayFromZero)) : "";
        public string Total => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga) - Angka(Diskon)) : "";
    }

    private static string Fmt(double v) => v.ToString("0.##", Ui.Id);

    private readonly TokoPengadaanService _svc;
    private readonly FarmasiStokRepository _farmasi;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false);
    private readonly TextBox _nomor = new() { IsReadOnly = true };
    private readonly LookupBox _suplier = new(), _petugas = new();
    private readonly ComboBox _akun = new() { MinWidth = 180 };
    private readonly TextBox _ppn = Ui.Text(value: "0"), _meterai = Ui.Text(value: "0");
    private readonly TextBox _cari = Ui.Text("Cari kode / nama / jenis...");
    private readonly ObservableCollection<Baris> _items = [];
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly TextBlock _total = new() { FontWeight = FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly DataGrid _daftar = Ui.Grid(new Col("no_faktur", "No.Faktur"), new Col("tgl_beli", "Tanggal"), new Col("nama_suplier", "Suplier"), new Col("petugas", "Petugas"),
        new Col("kode_brng", "Kode"), new Col("nama_brng", "Nama Barang"), new Col("jumlah", "Jumlah"), new Col("harga", "Harga"), new Col("dis", "Dis%"),
        new Col("total", "Total"), new Col("ppn", "PPN"), new Col("meterai", "Meterai"), new Col("tagihan", "Tagihan"));
    private readonly TextBox _cariDaftar = Ui.Text("Cari...");
    private readonly PeriodPicker _period = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private string KodeLegacy => SimrsGramedika.Core.Auth.AppSession.CurrentUser?.KodeLegacy ?? "";

    public TokoPengadaanView()
    {
        var settings = DatabaseSettings.Load();
        _svc = new TokoPengadaanService(settings);
        _farmasi = new FarmasiStokRepository(settings);
        _grid.ItemsSource = _items;
        DataGridTextColumn Ro(string h, string path) => new() { Header = h, Binding = new Binding(path), IsReadOnly = true };
        DataGridTextColumn Rw(string h, string path, double w) => new() { Header = h, Binding = new Binding(path) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(w) };
        _grid.Columns.Add(Rw("Jumlah", nameof(Baris.Jumlah), 90));
        _grid.Columns.Add(Ro("Kode", "Item.Kode"));
        _grid.Columns.Add(Ro("Nama Barang", "Item.Nama"));
        _grid.Columns.Add(Ro("Satuan", "Item.Satuan"));
        _grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Ubah Harga", Binding = new Binding(nameof(Baris.UbahHarga)) { Mode = BindingMode.TwoWay } });
        _grid.Columns.Add(Rw("Harga Beli", nameof(Baris.Harga), 110));
        _grid.Columns.Add(Ro("Subtotal", nameof(Baris.Subtotal)));
        _grid.Columns.Add(Rw("Dis %", nameof(Baris.Dis), 70));
        _grid.Columns.Add(Ro("Diskon", nameof(Baris.Diskon)));
        _grid.Columns.Add(Ro("Total", nameof(Baris.Total)));
        _grid.Columns.Add(Rw("Harga Pokok", nameof(Baris.Dasar), 100));
        _grid.Columns.Add(Rw("Distributor", nameof(Baris.Distributor), 100));
        _grid.Columns.Add(Rw("Grosir", nameof(Baris.Grosir), 100));
        _grid.Columns.Add(Rw("Retail", nameof(Baris.Retail), 100));
        _grid.CellEditEnded += (_, _) => UpdateTotal();
        _ppn.TextChanged += (_, _) => UpdateTotal();
        _meterai.TextChanged += (_, _) => UpdateTotal();
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await TampilAsync(); };
        _cariDaftar.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await DaftarAsync(); };

        var top = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("No. Faktur"), _nomor, Ui.L("Tanggal"), _tanggal, Ui.L("Suplier"), _suplier, Ui.L("Petugas"), _petugas),
                Ui.Bar(Ui.L("Akun Bayar"), _akun, Ui.L("PPN %"), _ppn, Ui.L("Meterai"), _meterai),
                Ui.Bar(_cari, Ui.Btn("Cari Barang", async (_, _) => await TampilAsync()), Ui.Btn("Simpan", async (_, _) => await SaveAsync()), _total),
                Ui.Hint("Isi Jumlah pada barang yang dibeli (baris kosong diabaikan). Centang Ubah Harga bila harga pokok dan harga jual barang mau diganti dengan kolom Harga Pokok, Distributor, Grosir, dan Retail (awalnya terisi harga sekarang)."),
            },
        };
        var input = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        input.Children.Add(top);
        input.Children.Add(_grid);

        var daftar = new DockPanel();
        var bar = Ui.Bar(_cariDaftar, _period, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()),
            Ui.Btn("Batalkan Transaksi Terpilih", async (_, _) => await BatalAsync()));
        DockPanel.SetDock(bar, Dock.Top);
        daftar.Children.Add(bar);
        daftar.Children.Add(_daftar);

        Build("Pengadaan Barang Toko",
            new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            "Pembelian barang toko dari suplier: stok bertambah, riwayat tercatat, dan dijurnal (Pengadaan Toko + PPN Masukan terhadap akun bayar).");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            var (sup, akun) = await _svc.ReferensiAsync();
            _suplier.SetItems(sup);
            _akun.ItemsSource = akun;
            if (_akun.SelectedIndex < 0 && akun.Count > 0) _akun.SelectedIndex = 0;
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
        var terisi = _items.Where(b => b.JumlahAngka > 0).ToDictionary(b => b.Item.Kode);
        _items.Clear();
        foreach (var b in list) _items.Add(terisi.GetValueOrDefault(b.Kode) ?? new Baris(b));
        UpdateTotal();
        Ui.Info(StatusText, list.Count == 500 ? "500 barang pertama — persempit pencarian." : $"{list.Count} barang");
    });

    private void UpdateTotal()
    {
        var t = TokoPengadaanService.Hitung(_items.Select(b => b.Data), Angka(_ppn.Text ?? ""), Angka(_meterai.Text ?? ""));
        _total.Text = $"Subtotal {Ui.Money(t.Subtotal)} · Potongan {Ui.Money(t.Potongan)} · PPN {Ui.Money(t.Ppn)} · Tagihan {Ui.Money(t.Tagihan)}";
    }

    private async Task SaveAsync()
    {
        if (_suplier.Kode.Length == 0) { Ui.Err(StatusText, "Suplier wajib dipilih."); return; }
        if (_petugas.Kode.Length == 0) { Ui.Err(StatusText, "Petugas wajib dipilih."); return; }
        if (_akun.SelectedItem is not string akun) { Ui.Err(StatusText, "Akun bayar wajib dipilih."); return; }
        var salah = _items.FirstOrDefault(b => b.Jumlah.Trim().Length > 0 && b.JumlahAngka < 0);
        if (salah is not null) { Ui.Err(StatusText, $"Jumlah {salah.Item.Nama} tidak valid."); return; }
        var baris = _items.Where(b => b.JumlahAngka > 0).Select(b => b.Data).ToList();
        if (baris.Count == 0) { Ui.Err(StatusText, "Belum ada barang yang dibeli."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Simpan pengadaan {baris.Count} barang?")) return;
        var hak = SimrsGramedika.Core.Auth.AppSession.CurrentUser?.HasPermission("toko_barang") ?? false;
        await RunAsync(async () =>
        {
            var no = await _svc.SimpanAsync(new TokoBeliHeader(_suplier.Kode, _petugas.Kode, _tanggal.Value, akun, Angka(_ppn.Text ?? ""), Angka(_meterai.Text ?? "")),
                baris, KodeLegacy, hak);
            _items.Clear();
            await TampilAsync();
            await DaftarAsync();
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
            Ui.Ok(StatusText, $"Pengadaan {no} tersimpan.");
        });
    }

    private async Task BatalAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih baris pada daftar terlebih dahulu."); return; }
        var no = r.S("no_faktur");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Transaksi Terpilih", $"Batalkan transaksi {no} seluruhnya? Stok dikembalikan, jurnal balik dibuat, dan datanya DIHAPUS.")) return;
        await RunAsync(async () =>
        {
            await new TokoBatalService(DatabaseSettings.Load()).PengadaanAsync(no, KodeLegacy);
            await ReloadAsync();
            Ui.Ok(StatusText, $"{no} dibatalkan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
        Ui.Fill(_daftar, await _svc.DaftarAsync(_period.From, _period.To, _cariDaftar.Text)));
}
