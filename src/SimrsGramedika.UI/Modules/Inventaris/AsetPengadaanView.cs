using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Inventaris;

/// <summary>Pengadaan, Penerimaan, dan Hibah Aset: isi jumlah/harga per barang, simpan faktur berjurnal, daftar dan batal.</summary>
public sealed class AsetPengadaanView : PageView
{
    private static double Angka(string? s) => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;

    public sealed class Baris(Row asal) : INotifyPropertyChanged
    {
        private string _jumlah = "", _harga = "", _diskon = "";
        public event PropertyChangedEventHandler? PropertyChanged;
        public string Kode => asal.S("kode_barang");
        public string Nama => asal.S("nama_barang");
        public string Merk => asal.S("nama_merk");
        public string Jenis => asal.S("nama_jenis");
        public string Jumlah { get => _jumlah; set { _jumlah = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Jumlah))); } }
        public string Harga { get => _harga; set { _harga = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Harga))); } }
        public string Diskon { get => _diskon; set { _diskon = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Diskon))); } }
        public bool Diisi => _jumlah.Trim().Length > 0;
        public double Nilai => Angka(_jumlah) * Angka(_harga) * (1 - Angka(_diskon) / 100);
    }

    private readonly AsetPengadaanService _svc;
    private readonly JenisPengadaanAset _jenis;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false), _tglFaktur = new(DateTime.Today, withTime: false),
        _tempo = new(DateTime.Today.AddDays(30), withTime: false);
    private readonly TextBox _nomor = new() { IsReadOnly = true };
    private readonly LookupBox _pemasok = new(), _petugas = new(), _akunAset = new();
    private readonly ComboBox _akunBayar = new() { MinWidth = 200 };
    private readonly TextBox _order = Ui.Text("No. order"), _ppn = Ui.Text("PPN %"), _meterai = Ui.Text("Meterai"), _cariBarang = Ui.Text("Cari barang..."), _cari = Ui.Text("Cari...");
    private readonly PeriodPicker _periode = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private readonly Dictionary<string, Baris> _isi = [];
    private readonly ObservableCollection<Baris> _items = [];
    private readonly DataGrid _barang = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly DataGrid _daftar = Ui.Grid(new("no", "No. Faktur"), new("tanggal", "Tanggal"), new("pemasok", "Sumber"), new("petugas", "Petugas"),
        new("nilai", "Nilai"), new("status", "Status"), new("barang", "Barang"));
    private readonly TextBlock _total = new() { FontWeight = Avalonia.Media.FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private string _akunDimuat = "";

    public AsetPengadaanView(AuthenticatedUser user, JenisPengadaanAset jenis)
    {
        _jenis = jenis;
        _svc = new AsetPengadaanService(DatabaseSettings.Load(), user, jenis);
        var hibah = jenis == JenisPengadaanAset.Hibah;

        _barang.ItemsSource = _items;
        foreach (var (h, p) in new[] { ("Kode", "Kode"), ("Nama Barang", "Nama"), ("Merk", "Merk"), ("Jenis", "Jenis") })
            _barang.Columns.Add(new DataGridTextColumn { Header = h, Binding = new Binding(p), IsReadOnly = true });
        foreach (var (h, p) in hibah ? new[] { ("Jumlah", "Jumlah"), ("Nilai Satuan", "Harga") } : [("Jumlah", "Jumlah"), ("Harga", "Harga"), ("Diskon %", "Diskon")])
            _barang.Columns.Add(new DataGridTextColumn { Header = h, Binding = new Binding(p) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(110) });
        _barang.CellEditEnded += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(Hitung);
        _cariBarang.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await MuatAsync(); };
        _cari.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await DaftarAsync(); };
        _ppn.TextChanged += (_, _) => Hitung();
        _meterai.TextChanged += (_, _) => Hitung();

        var form = new StackPanel { Spacing = 6 };
        form.Children.Add(Ui.Bar(Ui.L("Nomor"), _nomor, Ui.L("Tanggal"), _tanggal, Ui.L(hibah ? "Pemberi" : "Suplier"), _pemasok, Ui.L("Petugas"), _petugas));
        if (jenis == JenisPengadaanAset.Penerimaan) form.Children.Add(Ui.Bar(Ui.L("No. order"), _order, Ui.L("Tgl. faktur"), _tglFaktur, Ui.L("Jatuh tempo"), _tempo));
        if (jenis == JenisPengadaanAset.Pembelian) form.Children.Add(Ui.Bar(Ui.L("Akun bayar"), _akunBayar));
        form.Children.Add(Ui.Bar(Ui.L("Akun aset"), _akunAset, _cariBarang, Ui.Btn("Tampilkan", async (_, _) => await MuatAsync())));
        var aksi = Ui.Bar(Ui.Btn("Simpan", async (_, _) => await SimpanAsync()), _total);
        form.Children.Add(hibah ? aksi : Ui.Bar(Ui.L("PPN %"), _ppn, Ui.L("Meterai"), _meterai, aksi));
        var input = new DockPanel();
        DockPanel.SetDock(form, Dock.Top);
        input.Children.Add(form);
        input.Children.Add(_barang);

        var daftar = new DockPanel();
        var bar = Ui.Bar(_cari, _periode, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()), Ui.Btn("Batalkan Terpilih", async (_, _) => await BatalAsync()));
        DockPanel.SetDock(bar, Dock.Top);
        daftar.Children.Add(bar);
        daftar.Children.Add(_daftar);

        Build(jenis switch { JenisPengadaanAset.Pembelian => "Pengadaan Aset/Inventaris", JenisPengadaanAset.Penerimaan => "Penerimaan Aset/Inventaris", _ => "Hibah Aset/Inventaris" },
            new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            "Pilih akun aset, tekan Tampilkan, lalu isi jumlah dan harga pada barang yang masuk. Jurnal dibuat otomatis; tidak menambah unit di Data Inventaris.");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            var r = await _svc.ReferensiAsync();
            _pemasok.SetItems(r.Pemasok);
            _petugas.SetItems(r.Petugas);
            _akunAset.SetItems(r.AkunAset);
            _akunBayar.ItemsSource = r.AkunBayar;
            if (_akunBayar.ItemCount > 0) _akunBayar.SelectedIndex = 0;
            _petugas.Kode = AppSession.CurrentUser?.UserId ?? "";
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
        });
        await DaftarAsync();
    }

    private async Task MuatAsync() => await RunAsync(async () =>
    {
        var akun = _akunAset.Kode;
        if (akun != _akunDimuat) { _isi.Clear(); _akunDimuat = akun; }
        foreach (var b in _items.Where(b => b.Diisi)) _isi[b.Kode] = b;
        _items.Clear();
        if (akun.Length == 0) { Ui.Info(StatusText, "Pilih akun aset, lalu tekan Tampilkan."); Hitung(); return; }
        foreach (var r in await _svc.BarangAsync(akun, _cariBarang.Text))
            _items.Add(_isi.TryGetValue(r.S("kode_barang"), out var lama) ? lama : new Baris(r));
        Hitung();
        Ui.Info(StatusText, $"{_items.Count} barang");
    });

    // Baris yang sudah diisi tetap ikut walau sedang tersembunyi oleh pencarian.
    private List<Baris> Terisi() => _items.Concat(_isi.Values).Where(b => b.Diisi).DistinctBy(b => b.Kode).ToList();

    private void Hitung()
    {
        var total = Terisi().Sum(b => b.Nilai);
        var ppn = Math.Round(Angka(_ppn.Text) / 100 * total, MidpointRounding.AwayFromZero);
        _total.Text = $"{Terisi().Count} barang · tagihan {Ui.Money(total + ppn + Angka(_meterai.Text))}";
    }

    private async Task SimpanAsync()
    {
        if (_akunAset.Kode != _akunDimuat) { Ui.Err(StatusText, "Akun aset berubah; tekan Tampilkan lagi."); return; }
        var baris = Terisi();
        if (baris.Count == 0) { Ui.Err(StatusText, "Isi jumlah pada barang yang masuk."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Simpan faktur berisi {baris.Count} barang?")) return;
        await RunAsync(async () =>
        {
            var no = await _svc.SimpanAsync(new AsetFaktur(_tanggal.Value, _pemasok.Kode, _petugas.Kode, _akunDimuat,
                baris.Select(b => new AsetBaris(b.Kode, Angka(b.Jumlah), Angka(b.Harga), Angka(b.Diskon))).ToList(),
                Angka(_ppn.Text), Angka(_meterai.Text), _akunBayar.SelectedItem as string ?? "", _order.Text ?? "", _tglFaktur.Value, _tempo.Value));
            foreach (var b in baris) b.Jumlah = b.Harga = b.Diskon = "";
            _isi.Clear();
            _order.Text = _ppn.Text = _meterai.Text = "";
            Hitung();
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
            await DaftarAsync();
            Ui.Ok(StatusText, $"{no} tersimpan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () => Ui.Fill(_daftar, await _svc.DaftarAsync(_periode.From, _periode.To, _cari.Text)));

    private async Task BatalAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih faktur pada daftar."); return; }
        var no = r.S("no");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan", $"Batalkan {no}? Datanya dihapus dan jurnal dibalik.")) return;
        await RunAsync(async () => { await _svc.BatalAsync(no); await DaftarAsync(); Ui.Ok(StatusText, $"{no} dibatalkan."); });
    }
}
