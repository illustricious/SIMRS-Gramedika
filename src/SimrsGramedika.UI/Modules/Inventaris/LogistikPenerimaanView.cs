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

/// <summary>Penerimaan barang non medis / dapur (legacy IPSRSPemesanan, DapurPemesanan): faktur suplier, bisa diisi dari surat pemesanan.</summary>
public class LogistikPenerimaanView : PageView
{
    private static double Angka(string s) => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;

    private sealed class Baris(LogistikOpnameBaris item) : INotifyPropertyChanged
    {
        private string _jumlah = "", _harga = Fmt(item.Harga), _dis = "0";
        public LogistikOpnameBaris Item { get; } = item;
        public bool UbahHarga { get; set; }
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Ubah() { foreach (var n in new[] { nameof(Subtotal), nameof(Diskon), nameof(Total) }) PropertyChanged?.Invoke(this, new(n)); }
        public string Jumlah { get => _jumlah; set { _jumlah = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Jumlah))); Ubah(); } }
        public string Harga { get => _harga; set { _harga = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Harga))); Ubah(); } }
        public string Dis { get => _dis; set { _dis = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Dis))); Ubah(); } }
        public double JumlahAngka => Angka(_jumlah);
        public LogistikBeliBaris Data => new(Item.Kode, JumlahAngka, Angka(_harga), Angka(_dis), UbahHarga);
        public string Subtotal => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga)) : "";
        public string Diskon => JumlahAngka > 0 ? Fmt(Math.Round(JumlahAngka * Angka(_harga) * Angka(_dis) / 100, MidpointRounding.AwayFromZero)) : "";
        public string Total => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga) - Angka(Diskon)) : "";
    }

    private static string Fmt(double v) => v.ToString("0.##", Ui.Id);

    private readonly LogistikPenerimaanService _svc;
    private readonly FarmasiStokRepository _farmasi;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false);
    private readonly TextBox _nomor = new() { IsReadOnly = true };
    private readonly LookupBox _suplier = new(), _petugas = new();
    private readonly TextBox _noOrder = Ui.Text("No. order / surat pemesanan");
    private readonly ComboBox _surat = new() { MinWidth = 260 };
    private readonly DateTimeBox _tglFaktur = new(DateTime.Today, withTime: false), _tglTempo = new(DateTime.Today, withTime: false);
    private List<(string No, string Label)> _suratList = [];
    private readonly TextBox _ppn = Ui.Text(value: "11"), _meterai = Ui.Text(value: "0");
    private readonly TextBox _cari = Ui.Text("Cari kode / nama / jenis...");
    private readonly ObservableCollection<Baris> _items = [];
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly TextBlock _total = new() { FontWeight = FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly DataGrid _daftar = Ui.Grid(new Col("no_faktur", "No.Faktur"), new Col("no_order", "No.Order"), new Col("tgl_pesan", "Tgl. Terima"), new Col("nama_suplier", "Suplier"), new Col("petugas", "Petugas"),
        new Col("kode_brng", "Kode"), new Col("nama_brng", "Nama Barang"), new Col("jumlah", "Jumlah"), new Col("harga", "Harga"), new Col("dis", "Dis%"),
        new Col("total", "Total"), new Col("ppn", "PPN"), new Col("meterai", "Meterai"), new Col("tagihan", "Tagihan"), new Col("status", "Status"));
    private readonly TextBox _cariDaftar = Ui.Text("Cari...");
    private readonly PeriodPicker _period = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private readonly LogistikGudang _gudang;
    private string KodeLegacy => SimrsGramedika.Core.Auth.AppSession.CurrentUser?.KodeLegacy ?? "";

    public LogistikPenerimaanView(LogistikGudang gudang)
    {
        _gudang = gudang;
        var settings = DatabaseSettings.Load();
        _svc = new LogistikPenerimaanService(settings, gudang);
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
                Ui.Bar(Ui.L("No. Faktur"), _nomor, Ui.L("Tgl. Terima"), _tanggal, Ui.L("Tgl. Faktur"), _tglFaktur, Ui.L("Jatuh Tempo"), _tglTempo),
                Ui.Bar(Ui.L("Suplier"), _suplier, Ui.L("Petugas"), _petugas, Ui.L("No. Order"), _noOrder, Ui.L("PPN %"), _ppn, Ui.L("Meterai"), _meterai),
                Ui.Bar(Ui.L("Surat Pemesanan"), _surat, Ui.Btn("Isi dari Surat", async (_, _) => await MuatSuratAsync())),
                Ui.Bar(_cari, Ui.Btn("Cari Barang", async (_, _) => await TampilAsync()), Ui.Btn("Simpan", async (_, _) => await SaveAsync()), _total),
                Ui.Hint("Pilih surat pemesanan lalu Isi dari Surat, atau isi Jumlah manual pada barang yang diterima (baris kosong diabaikan). Centang Ubah Harga bila harga barang mau diganti dari harga setelah diskon dan PPN."),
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

        Build(gudang == LogistikGudang.Dapur ? "Penerimaan Barang Dapur" : "Penerimaan Barang Non Medis",
            new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            "Penerimaan dari suplier: stok barang bertambah, riwayat tercatat, faktur berstatus Belum Dibayar, dan dijurnal (Persediaan + PPN Masukan terhadap Hutang).");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            _suplier.SetItems(await _svc.SuplierAsync());
            _suratList = await _svc.SuratTerbukaAsync();
            _surat.ItemsSource = _suratList.Select(x => x.Label).ToList();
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

    private void UpdateTotal()
    {
        var t = LogistikPengadaanService.Hitung(_items.Select(b => b.Data), Angka(_ppn.Text ?? ""), Angka(_meterai.Text ?? ""));
        _total.Text = $"Subtotal {Ui.Money(t.Subtotal)} · Potongan {Ui.Money(t.Potongan)} · PPN {Ui.Money(t.Ppn)} · Tagihan {Ui.Money(t.Tagihan)}";
    }

    private async Task SaveAsync()
    {
        if (_suplier.Kode.Length == 0) { Ui.Err(StatusText, "Suplier wajib dipilih."); return; }
        if (_petugas.Kode.Length == 0) { Ui.Err(StatusText, "Petugas wajib dipilih."); return; }
        if (_noOrder.Text is null || _noOrder.Text.Trim().Length == 0) { Ui.Err(StatusText, "No. order wajib diisi."); return; }
        var salah = _items.FirstOrDefault(b => b.Jumlah.Trim().Length > 0 && b.JumlahAngka < 0);
        if (salah is not null) { Ui.Err(StatusText, $"Jumlah {salah.Item.Nama} tidak valid."); return; }
        var baris = _items.Where(b => b.JumlahAngka > 0).Select(b => b.Data).ToList();
        if (baris.Count == 0) { Ui.Err(StatusText, "Belum ada barang yang diterima."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Simpan penerimaan {baris.Count} barang?")) return;
        var hak = SimrsGramedika.Core.Auth.AppSession.CurrentUser?.HasPermission(_gudang == LogistikGudang.Dapur ? "dapur_barang" : "ipsrs_barang") ?? false;
        await RunAsync(async () =>
        {
            var no = await _svc.SimpanAsync(new LogistikTerimaHeader(_noOrder.Text!, _suplier.Kode, _petugas.Kode, _tanggal.Value, _tglFaktur.Value, _tglTempo.Value, Angka(_ppn.Text ?? ""), Angka(_meterai.Text ?? "")),
                baris, KodeLegacy, hak);
            _items.Clear();
            await TampilAsync();
            await DaftarAsync();
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
            _noOrder.Text = ""; _meterai.Text = "0";
            _suratList = await _svc.SuratTerbukaAsync();
            _surat.ItemsSource = _suratList.Select(x => x.Label).ToList();
            Ui.Ok(StatusText, $"Penerimaan {no} tersimpan.");
        });
    }

    private async Task MuatSuratAsync()
    {
        if (_surat.SelectedIndex < 0 || _surat.SelectedIndex >= _suratList.Count) { Ui.Err(StatusText, "Pilih surat pemesanan dulu."); return; }
        var no = _suratList[_surat.SelectedIndex].No;
        await RunAsync(async () =>
        {
            var isi = await _svc.BacaSuratAsync(no);
            _noOrder.Text = no;
            _suplier.Kode = isi.Suplier;
            _meterai.Text = Fmt(isi.Meterai);
            _ppn.Text = Fmt(isi.PpnPersen);
            _items.Clear();
            foreach (var l in isi.Baris)
                _items.Add(new Baris(l.Item) { Jumlah = Fmt(l.Jumlah), Harga = Fmt(l.Harga), Dis = Fmt(l.DiskonPersen), UbahHarga = true });
            await TampilAsync();
            Ui.Info(StatusText, $"Surat {no}: {isi.Baris.Count} barang dimuat.");
        });
    }

    private async Task BatalAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih baris pada daftar terlebih dahulu."); return; }
        var no = r.S("no_faktur");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Transaksi", $"Batalkan transaksi {no} seluruhnya? Stok dikembalikan, jurnal balik dibuat, dan datanya DIHAPUS.")) return;
        await RunAsync(async () =>
        {
            await new LogistikBatalService(DatabaseSettings.Load(), _gudang).PenerimaanAsync(no, KodeLegacy);
            await ReloadAsync();
            Ui.Ok(StatusText, $"{no} dibatalkan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
        Ui.Fill(_daftar, await _svc.DaftarAsync(_period.From, _period.To, _cariDaftar.Text)));
}
