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

/// <summary>Retur piutang toko (legacy TokoReturPiutang): barang kembali ke stok dari nota piutang asal.</summary>
public class TokoReturPiutangView : PageView
{
    private static double Angka(string s) => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    private static string Fmt(double v) => v.ToString("0.##", Ui.Id);

    private sealed class Baris(TokoJualBarang item) : INotifyPropertyChanged
    {
        private string _jumlah = "", _nota = "", _harga = Fmt(item.Harga);
        public TokoJualBarang Item { get; } = item;
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Ubah() => PropertyChanged?.Invoke(this, new(nameof(Total)));
        public string Jumlah { get => _jumlah; set { _jumlah = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Jumlah))); Ubah(); } }
        public string Nota { get => _nota; set { _nota = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Nota))); } }
        public string Harga { get => _harga; set { _harga = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Harga))); Ubah(); } }
        public double JumlahAngka => Angka(_jumlah);
        public TokoReturPiutangBaris Data => new(Item.Kode, _nota.Trim(), JumlahAngka, Angka(_harga));
        public string Total => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga)) : "";
    }

    private readonly TokoReturPiutangService _svc;
    private readonly FarmasiStokRepository _farmasi;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false);
    private readonly TextBox _nomor = new() { IsReadOnly = true };
    private readonly LookupBox _member = new(), _petugas = new();
    private readonly TextBox _catatan = Ui.Text("Catatan"), _cari = Ui.Text("Cari kode / nama / jenis...");
    private readonly ObservableCollection<Baris> _items = [];
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly TextBlock _total = new() { FontWeight = FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly DataGrid _daftar = Ui.Grid(new Col("no_retur_piutang", "No.Retur"), new Col("tgl_retur", "Tanggal"), new Col("member", "Member"), new Col("petugas", "Petugas"), new Col("catatan", "Catatan"),
        new Col("nota_piutang", "Nota Piutang"), new Col("kode_brng", "Kode"), new Col("nama_brng", "Nama Barang"), new Col("jml_retur", "Jumlah"), new Col("h_retur", "Harga Retur"),
        new Col("total", "Total"), new Col("total_retur", "Total Retur"));
    private readonly TextBox _cariDaftar = Ui.Text("Cari...");
    private readonly PeriodPicker _period = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private string KodeLegacy => SimrsGramedika.Core.Auth.AppSession.CurrentUser?.KodeLegacy ?? "";

    public TokoReturPiutangView()
    {
        var settings = DatabaseSettings.Load();
        _svc = new TokoReturPiutangService(settings);
        _farmasi = new FarmasiStokRepository(settings);
        _grid.ItemsSource = _items;
        DataGridTextColumn Ro(string h, string path) => new() { Header = h, Binding = new Binding(path), IsReadOnly = true };
        DataGridTextColumn Rw(string h, string path, double w) => new() { Header = h, Binding = new Binding(path) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(w) };
        _grid.Columns.Add(Rw("Jumlah", nameof(Baris.Jumlah), 90));
        _grid.Columns.Add(Ro("Kode", "Item.Kode"));
        _grid.Columns.Add(Ro("Nama Barang", "Item.Nama"));
        _grid.Columns.Add(Ro("Satuan", "Item.Satuan"));
        _grid.Columns.Add(Rw("Harga Retur", nameof(Baris.Harga), 110));
        _grid.Columns.Add(Ro("Total", nameof(Baris.Total)));
        _grid.Columns.Add(Rw("No. Nota Piutang", nameof(Baris.Nota), 150));
        _grid.Columns.Add(Ro("Stok", "Item.Stok"));
        _grid.CellEditEnded += (_, _) => UpdateTotal();
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await TampilAsync(); };
        _cariDaftar.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await DaftarAsync(); };

        var top = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("No. Retur"), _nomor, Ui.L("Tanggal"), _tanggal, Ui.L("Member"), _member, Ui.L("Petugas"), _petugas),
                Ui.Bar(Ui.L("Catatan"), _catatan),
                Ui.Bar(_cari, Ui.Btn("Cari Barang", async (_, _) => await TampilAsync()), Ui.Btn("Simpan", async (_, _) => await SaveAsync()), _total),
                Ui.Hint("Isi Jumlah dan No. Nota Piutang (nota piutang asal) pada barang yang diretur. Harga retur awalnya harga dasar barang dan boleh diubah."),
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

        Build("Retur Piutang Toko",
            new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            "Retur piutang toko: stok barang bertambah, riwayat tercatat, dan dijurnal (Retur Piutang terhadap Kontra Retur Piutang).");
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
        var list = await _svc.BarangAsync(_cari.Text);
        var terisi = _items.Where(b => b.JumlahAngka > 0).ToDictionary(b => b.Item.Kode);
        _items.Clear();
        foreach (var b in list) _items.Add(terisi.GetValueOrDefault(b.Kode) ?? new Baris(b));
        UpdateTotal();
        Ui.Info(StatusText, list.Count == 500 ? "500 barang pertama — persempit pencarian." : $"{list.Count} barang");
    });

    private void UpdateTotal() => _total.Text = $"Total retur {Ui.Money(TokoReturPiutangService.Hitung(_items.Select(b => b.Data)))}";

    private async Task SaveAsync()
    {
        if (_member.Kode.Length == 0) { Ui.Err(StatusText, "Member wajib dipilih."); return; }
        if (_petugas.Kode.Length == 0) { Ui.Err(StatusText, "Petugas wajib dipilih."); return; }
        if ((_catatan.Text ?? "").Trim().Length == 0) { Ui.Err(StatusText, "Catatan wajib diisi."); return; }
        var salah = _items.FirstOrDefault(b => b.Jumlah.Trim().Length > 0 && b.JumlahAngka < 0);
        if (salah is not null) { Ui.Err(StatusText, $"Jumlah {salah.Item.Nama} tidak valid."); return; }
        var baris = _items.Where(b => b.JumlahAngka > 0).Select(b => b.Data).ToList();
        if (baris.Count == 0) { Ui.Err(StatusText, "Belum ada barang yang diretur."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Simpan retur {baris.Count} barang?")) return;
        await RunAsync(async () =>
        {
            var no = await _svc.SimpanAsync(new TokoReturPiutangHeader(_tanggal.Value, _petugas.Kode, _member.Kode, _catatan.Text ?? ""), baris, KodeLegacy);
            _items.Clear();
            await TampilAsync();
            await DaftarAsync();
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
            Ui.Ok(StatusText, $"Retur {no} tersimpan.");
        });
    }

    private async Task BatalAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih baris pada daftar terlebih dahulu."); return; }
        var no = r.S("no_retur_piutang");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Transaksi Terpilih", $"Batalkan transaksi {no} seluruhnya? Stok dikembalikan, jurnal balik dibuat, dan datanya DIHAPUS.")) return;
        await RunAsync(async () =>
        {
            await new TokoBatalService(DatabaseSettings.Load()).ReturPiutangAsync(no, KodeLegacy);
            await ReloadAsync();
            Ui.Ok(StatusText, $"{no} dibatalkan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
        Ui.Fill(_daftar, await _svc.DaftarAsync(_period.From, _period.To, _cariDaftar.Text)));
}
