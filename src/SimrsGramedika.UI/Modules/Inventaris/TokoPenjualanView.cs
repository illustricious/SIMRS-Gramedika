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

/// <summary>Penjualan toko / minimarket / koperasi (legacy TokoPenjualan): member, jenis jual, barang, diskon, PPN, ongkir, akun bayar.</summary>
public class TokoPenjualanView : PageView
{
    private static double Angka(string s) => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    private static string Fmt(double v) => v.ToString("0.##", Ui.Id);

    private sealed class Baris(TokoJualBarang item) : INotifyPropertyChanged
    {
        private string _jumlah = "", _harga = Fmt(item.Harga), _dis = "0", _tambahan = "0";
        public TokoJualBarang Item { get; } = item;
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Ubah() { foreach (var n in new[] { nameof(Subtotal), nameof(Diskon), nameof(Total) }) PropertyChanged?.Invoke(this, new(n)); }
        public string Jumlah { get => _jumlah; set { _jumlah = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Jumlah))); Ubah(); } }
        public string Harga { get => _harga; set { _harga = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Harga))); Ubah(); } }
        public string Dis { get => _dis; set { _dis = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Dis))); Ubah(); } }
        public string Tambahan { get => _tambahan; set { _tambahan = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Tambahan))); Ubah(); } }
        public double JumlahAngka => Angka(_jumlah);
        public TokoJualBaris Data => new(Item.Kode, JumlahAngka, Angka(_harga), Angka(_dis), Angka(_tambahan));
        public string Subtotal => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga)) : "";
        public string Diskon => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga) * Angka(_dis) / 100) : "";
        public string Total => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga) * (1 - Angka(_dis) / 100) + Angka(_tambahan)) : "";
    }

    private readonly TokoPenjualanService _svc;
    private readonly FarmasiStokRepository _farmasi;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false);
    private readonly TextBox _nomor = new() { IsReadOnly = true };
    private readonly LookupBox _member = new(), _petugas = new();
    private readonly ComboBox _jenis = new() { MinWidth = 130, ItemsSource = TokoPenjualanService.JenisJual, SelectedIndex = 2 };
    private readonly ComboBox _akun = new() { MinWidth = 180 };
    private readonly TextBox _catatan = Ui.Text("Catatan"), _ppn = Ui.Text(value: "0"), _ongkir = Ui.Text(value: "0"), _bayar = Ui.Text(value: "0");
    private readonly TextBox _cari = Ui.Text("Cari kode / nama / jenis...");
    private readonly ObservableCollection<Baris> _items = [];
    private List<(string Nama, double Ppn)> _akunPpn = [];
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly TextBlock _total = new() { FontWeight = FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly DataGrid _daftar = Ui.Grid(new Col("nota_jual", "No.Nota"), new Col("tgl_jual", "Tanggal"), new Col("nm_member", "Member"), new Col("petugas", "Petugas"), new Col("jns_jual", "Jenis"),
        new Col("kode_brng", "Kode"), new Col("nama_brng", "Nama Barang"), new Col("jumlah", "Jumlah"), new Col("h_jual", "Harga"), new Col("dis", "Dis%"),
        new Col("total", "Total"), new Col("ongkir", "Ongkir"), new Col("ppn", "PPN"), new Col("tagihan", "Tagihan"), new Col("nama_bayar", "Akun Bayar"));
    private readonly TextBox _cariDaftar = Ui.Text("Cari...");
    private readonly PeriodPicker _period = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private string KodeLegacy => SimrsGramedika.Core.Auth.AppSession.CurrentUser?.KodeLegacy ?? "";

    public TokoPenjualanView()
    {
        var settings = DatabaseSettings.Load();
        _svc = new TokoPenjualanService(settings);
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
        _grid.Columns.Add(Rw("Tambahan", nameof(Baris.Tambahan), 90));
        _grid.Columns.Add(Ro("Total", nameof(Baris.Total)));
        _grid.Columns.Add(Ro("Stok", "Item.Stok"));
        _grid.CellEditEnded += (_, _) => UpdateTotal();
        foreach (var t in new[] { _ppn, _ongkir, _bayar }) t.TextChanged += (_, _) => UpdateTotal();
        _jenis.SelectionChanged += async (_, _) => { if (IsLoaded) { _items.Clear(); await TampilAsync(); } };
        _akun.SelectionChanged += (_, _) =>
        {
            // Khanza cariPPN: PPN awal diambil dari akun bayar yang dipilih.
            if (_akun.SelectedItem is string n && _akunPpn.FirstOrDefault(a => a.Nama == n) is { Nama: not null } a) _ppn.Text = Fmt(a.Ppn);
        };
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await TampilAsync(); };
        _cariDaftar.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await DaftarAsync(); };

        var top = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("No. Nota"), _nomor, Ui.L("Tanggal"), _tanggal, Ui.L("Member"), _member, Ui.L("Petugas"), _petugas),
                Ui.Bar(Ui.L("Jenis Jual"), _jenis, Ui.L("Catatan"), _catatan, Ui.L("Akun Bayar"), _akun),
                Ui.Bar(Ui.L("PPN %"), _ppn, Ui.L("Ongkir"), _ongkir, Ui.L("Bayar"), _bayar),
                Ui.Bar(_cari, Ui.Btn("Cari Barang", async (_, _) => await TampilAsync()), Ui.Btn("Simpan", async (_, _) => await SaveAsync()), _total),
                Ui.Hint("Isi Jumlah pada barang yang dijual (baris kosong diabaikan). Harga, Dis %, dan Tambahan boleh diubah per baris; ganti Jenis Jual untuk memakai harga distributor, grosir, atau retail."),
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

        Build("Penjualan Toko",
            new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            "Penjualan toko / minimarket / koperasi: stok keluar, riwayat tercatat, dan dijurnal (Penjualan + HPP terhadap Persediaan).");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            var (mem, akun) = await _svc.ReferensiAsync();
            _member.SetItems(mem);
            _akunPpn = akun;
            _akun.ItemsSource = akun.Select(a => a.Nama).ToList();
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
        var list = await _svc.BarangAsync(_cari.Text, _jenis.SelectedItem as string ?? "Retail");
        var terisi = _items.Where(b => b.JumlahAngka > 0).ToDictionary(b => b.Item.Kode);
        _items.Clear();
        foreach (var b in list) _items.Add(terisi.GetValueOrDefault(b.Kode) ?? new Baris(b));
        UpdateTotal();
        Ui.Info(StatusText, list.Count == 500 ? "500 barang pertama — persempit pencarian." : $"{list.Count} barang");
    });

    private (double Total, double Tagihan, double Ppn) Hitung()
    {
        var t = TokoPenjualanService.Hitung(_items.Select(b => b.Data), null, Angka(_ppn.Text ?? ""), Angka(_ongkir.Text ?? ""));
        return (t.Total, t.Tagihan, t.Ppn);
    }

    private void UpdateTotal()
    {
        var (total, tagihan, ppn) = Hitung();
        _total.Text = $"Total {Ui.Money(total)} · PPN {Ui.Money(ppn)} · Tagihan {Ui.Money(tagihan)} · Kembali {Ui.Money(Angka(_bayar.Text ?? "") - tagihan)}";
    }

    private async Task SaveAsync()
    {
        if (_member.Kode.Length == 0) { Ui.Err(StatusText, "Member wajib dipilih."); return; }
        if (_petugas.Kode.Length == 0) { Ui.Err(StatusText, "Petugas wajib dipilih."); return; }
        if (_akun.SelectedItem is not string akun) { Ui.Err(StatusText, "Akun bayar wajib dipilih."); return; }
        var salah = _items.FirstOrDefault(b => b.Jumlah.Trim().Length > 0 && b.JumlahAngka < 0);
        if (salah is not null) { Ui.Err(StatusText, $"Jumlah {salah.Item.Nama} tidak valid."); return; }
        var lebih = _items.FirstOrDefault(b => b.JumlahAngka > b.Item.Stok);
        if (lebih is not null) { Ui.Err(StatusText, $"Stok {lebih.Item.Nama} tidak mencukupi (sisa {Fmt(lebih.Item.Stok)})."); return; }
        var baris = _items.Where(b => b.JumlahAngka > 0).Select(b => b.Data).ToList();
        if (baris.Count == 0) { Ui.Err(StatusText, "Belum ada barang yang dijual."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Simpan penjualan {baris.Count} barang?")) return;
        await RunAsync(async () =>
        {
            var no = await _svc.SimpanAsync(new TokoJualHeader(_tanggal.Value, _petugas.Kode, _member.Kode, _catatan.Text ?? "", _jenis.SelectedItem as string ?? "Retail",
                Angka(_ongkir.Text ?? ""), Angka(_ppn.Text ?? ""), akun), baris, KodeLegacy);
            _items.Clear();
            _ongkir.Text = "0";
            _bayar.Text = "0";
            await TampilAsync();
            await DaftarAsync();
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
            Ui.Ok(StatusText, $"Penjualan {no} tersimpan.");
        });
    }

    private async Task BatalAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih baris pada daftar terlebih dahulu."); return; }
        var no = r.S("nota_jual");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Transaksi Terpilih", $"Batalkan transaksi {no} seluruhnya? Stok dikembalikan, jurnal balik dibuat, dan datanya DIHAPUS.")) return;
        await RunAsync(async () =>
        {
            await new TokoBatalService(DatabaseSettings.Load()).PenjualanAsync(no, KodeLegacy);
            await ReloadAsync();
            Ui.Ok(StatusText, $"{no} dibatalkan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
        Ui.Fill(_daftar, await _svc.DaftarAsync(_period.From, _period.To, _cariDaftar.Text)));
}
