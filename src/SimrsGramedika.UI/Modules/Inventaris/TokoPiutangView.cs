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

/// <summary>Piutang (penjualan kredit) toko (legacy TokoPiutang): member, jenis jual, barang, diskon, ongkir, uang muka, jatuh tempo.</summary>
public class TokoPiutangView : PageView
{
    private static double Angka(string s) => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    private static string Fmt(double v) => v.ToString("0.##", Ui.Id);

    private sealed class Baris(TokoJualBarang item) : INotifyPropertyChanged
    {
        private string _jumlah = "", _harga = Fmt(item.Harga), _dis = "0";
        public TokoJualBarang Item { get; } = item;
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Ubah() { foreach (var n in new[] { nameof(Subtotal), nameof(Diskon), nameof(Total) }) PropertyChanged?.Invoke(this, new(n)); }
        public string Jumlah { get => _jumlah; set { _jumlah = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Jumlah))); Ubah(); } }
        public string Harga { get => _harga; set { _harga = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Harga))); Ubah(); } }
        public string Dis { get => _dis; set { _dis = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Dis))); Ubah(); } }
        public double JumlahAngka => Angka(_jumlah);
        public TokoPiutangBaris Data => new(Item.Kode, JumlahAngka, Angka(_harga), Angka(_dis));
        public string Subtotal => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga)) : "";
        public string Diskon => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga) * Angka(_dis) / 100) : "";
        public string Total => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga) * (1 - Angka(_dis) / 100)) : "";
    }

    private readonly TokoPiutangService _svc;
    private readonly FarmasiStokRepository _farmasi;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false);
    private readonly DateTimeBox _tempo = new(DateTime.Today.AddDays(30), withTime: false);
    private readonly TextBox _nomor = new() { IsReadOnly = true };
    private readonly LookupBox _member = new(), _petugas = new();
    private readonly ComboBox _jenis = new() { MinWidth = 130, ItemsSource = TokoPenjualanService.JenisJual, SelectedIndex = 2 };
    private readonly TextBox _catatan = Ui.Text("Catatan"), _ongkir = Ui.Text(value: "0"), _muka = Ui.Text(value: "0");
    private readonly TextBox _cari = Ui.Text("Cari kode / nama / jenis...");
    private readonly ObservableCollection<Baris> _items = [];
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly TextBlock _total = new() { FontWeight = FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly DataGrid _daftar = Ui.Grid(new Col("nota_piutang", "No.Nota"), new Col("tgl_piutang", "Tanggal"), new Col("nm_member", "Member"), new Col("petugas", "Petugas"), new Col("jns_jual", "Jenis"),
        new Col("kode_brng", "Kode"), new Col("nama_brng", "Nama Barang"), new Col("jumlah", "Jumlah"), new Col("h_jual", "Harga"), new Col("dis", "Dis%"),
        new Col("total", "Total"), new Col("ongkir", "Ongkir"), new Col("uangmuka", "Uang Muka"), new Col("sisapiutang", "Sisa Piutang"), new Col("tgltempo", "Jatuh Tempo"));
    private readonly TextBox _cariDaftar = Ui.Text("Cari...");
    private readonly PeriodPicker _period = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private string KodeLegacy => SimrsGramedika.Core.Auth.AppSession.CurrentUser?.KodeLegacy ?? "";

    public TokoPiutangView()
    {
        var settings = DatabaseSettings.Load();
        _svc = new TokoPiutangService(settings);
        _farmasi = new FarmasiStokRepository(settings);
        _grid.ItemsSource = _items;
        DataGridTextColumn Ro(string h, string path) => new() { Header = h, Binding = new Binding(path), IsReadOnly = true };
        DataGridTextColumn Rw(string h, string path, double w) => new() { Header = h, Binding = new Binding(path) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(w) };
        _grid.Columns.Add(Rw("Jumlah", nameof(Baris.Jumlah), 90));
        _grid.Columns.Add(Ro("Kode", "Item.Kode"));
        _grid.Columns.Add(Ro("Nama Barang", "Item.Nama"));
        _grid.Columns.Add(Ro("Jenis", "Item.Jenis"));
        _grid.Columns.Add(Ro("Satuan", "Item.Satuan"));
        _grid.Columns.Add(Rw("Harga", nameof(Baris.Harga), 100));
        _grid.Columns.Add(Ro("Subtotal", nameof(Baris.Subtotal)));
        _grid.Columns.Add(Rw("Dis %", nameof(Baris.Dis), 70));
        _grid.Columns.Add(Ro("Diskon", nameof(Baris.Diskon)));
        _grid.Columns.Add(Ro("Total", nameof(Baris.Total)));
        _grid.Columns.Add(Ro("Stok", "Item.Stok"));
        _grid.CellEditEnded += (_, _) => UpdateTotal();
        foreach (var t in new[] { _ongkir, _muka }) t.TextChanged += (_, _) => UpdateTotal();
        _jenis.SelectionChanged += async (_, _) => { if (IsLoaded) { _items.Clear(); await TampilAsync(); } };
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await TampilAsync(); };
        _cariDaftar.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await DaftarAsync(); };

        var top = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("No. Nota"), _nomor, Ui.L("Tanggal"), _tanggal, Ui.L("Member"), _member, Ui.L("Petugas"), _petugas),
                Ui.Bar(Ui.L("Jenis Jual"), _jenis, Ui.L("Catatan"), _catatan, Ui.L("Jatuh Tempo"), _tempo),
                Ui.Bar(Ui.L("Ongkir"), _ongkir, Ui.L("Uang Muka"), _muka),
                Ui.Bar(_cari, Ui.Btn("Cari Barang", async (_, _) => await TampilAsync()), Ui.Btn("Simpan", async (_, _) => await SaveAsync()), _total),
                Ui.Hint("Isi Jumlah pada barang yang dijual kredit (baris kosong diabaikan). Sisa piutang = total + ongkir - uang muka; yang dijurnal hanya sisa piutangnya."),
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

        Build("Piutang Toko",
            new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            "Penjualan kredit toko: stok keluar, riwayat tercatat, dan dijurnal (Piutang Toko terhadap Kontra Piutang) sebesar sisa setelah uang muka.");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            _member.SetItems(await _svc.MemberAsync());
            _petugas.SetItems(await _farmasi.PetugasAsync());
            _petugas.Kode = SimrsGramedika.Core.Auth.AppSession.CurrentUser?.UserId ?? "";
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
        });
        await TampilAsync();
        await DaftarAsync();
    }

    private async Task TampilAsync() => await RunAsync(async () =>
    {
        var list = await _svc.BarangAsync(_cari.Text, _jenis.SelectedItem as string ?? "Retail");
        var terisi = _items.Where(b => b.JumlahAngka > 0).ToDictionary(b => b.Item.Kode);
        _items.Clear();
        foreach (var b in list) _items.Add(terisi.GetValueOrDefault(b.Kode) ?? new Baris(b));
        UpdateTotal();
        Ui.Info(StatusText, list.Count == 500 ? "500 barang pertama — persempit pencarian." : $"{list.Count} barang");
    });

    private void UpdateTotal()
    {
        var t = TokoPiutangService.Hitung(_items.Select(b => b.Data), Angka(_ongkir.Text ?? ""), Angka(_muka.Text ?? ""));
        _total.Text = $"Total {Ui.Money(t.Total)} · Tagihan {Ui.Money(t.Tagihan)} · Sisa piutang {Ui.Money(t.Sisa)}";
    }

    private async Task SaveAsync()
    {
        if (_member.Kode.Length == 0) { Ui.Err(StatusText, "Member wajib dipilih."); return; }
        if (_petugas.Kode.Length == 0) { Ui.Err(StatusText, "Petugas wajib dipilih."); return; }
        var salah = _items.FirstOrDefault(b => b.Jumlah.Trim().Length > 0 && b.JumlahAngka < 0);
        if (salah is not null) { Ui.Err(StatusText, $"Jumlah {salah.Item.Nama} tidak valid."); return; }
        var lebih = _items.FirstOrDefault(b => b.JumlahAngka > b.Item.Stok);
        if (lebih is not null) { Ui.Err(StatusText, $"Stok {lebih.Item.Nama} tidak mencukupi (sisa {Fmt(lebih.Item.Stok)})."); return; }
        var baris = _items.Where(b => b.JumlahAngka > 0).Select(b => b.Data).ToList();
        if (baris.Count == 0) { Ui.Err(StatusText, "Belum ada barang yang dijual."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Simpan piutang {baris.Count} barang?")) return;
        await RunAsync(async () =>
        {
            var no = await _svc.SimpanAsync(new TokoPiutangHeader(_tanggal.Value, _petugas.Kode, _member.Kode, _catatan.Text ?? "", _jenis.SelectedItem as string ?? "Retail",
                Angka(_ongkir.Text ?? ""), Angka(_muka.Text ?? ""), _tempo.Value), baris, KodeLegacy);
            _items.Clear();
            _ongkir.Text = "0";
            _muka.Text = "0";
            await TampilAsync();
            await DaftarAsync();
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
            Ui.Ok(StatusText, $"Piutang {no} tersimpan.");
        });
    }

    private async Task BatalAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih baris pada daftar terlebih dahulu."); return; }
        var no = r.S("nota_piutang");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Transaksi Terpilih", $"Batalkan transaksi {no} seluruhnya? Stok dikembalikan, jurnal balik dibuat, dan datanya DIHAPUS.")) return;
        await RunAsync(async () =>
        {
            await new TokoBatalService(DatabaseSettings.Load()).PiutangAsync(no, KodeLegacy);
            await ReloadAsync();
            Ui.Ok(StatusText, $"{no} dibatalkan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
        Ui.Fill(_daftar, await _svc.DaftarAsync(_period.From, _period.To, _cariDaftar.Text)));
}
