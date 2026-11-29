using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Farmasi;

public sealed record PiutangPasien(string NoRm, string Nama);

/// <summary>Legacy inventory/DlgPiutang composer, using the Khanza compact input/table/footer layout.</summary>
public sealed class PiutangObatView : PageView
{
    private readonly DatabaseSettings _settings = DatabaseSettings.Load();
    private readonly PiutangObatRepository _repo;
    private readonly TextBox _nota = Ui.Text("No.Nota", 20), _catatan = Ui.Text("Catatan", 40), _cariPasien = Ui.Text("Cari No.RM / nama pasien"),
        _cariBarang = Ui.Text("Cari kode / nama obat atau BHP"), _jumlah = Ui.Number(1), _tambahHarga = Ui.Number(), _kurangHarga = Ui.Number(),
        _diskon = Ui.Number(), _aturan = Ui.Text("Aturan pakai", 150), _ppn = Ui.Number(), _ongkir = Ui.Number(), _uangMuka = Ui.Number();
    private readonly TextBlock _pasienTerpilih = new() { Text = "Belum dipilih", VerticalAlignment = VerticalAlignment.Center };
    private readonly LookupBox _petugas = new(), _lokasi = new();
    private readonly ComboBox _jenis = Ui.Choice(["Jual Bebas", "Karyawan", "Beli Luar", "Rawat Jalan", "Kelas 1", "Kelas 2", "Kelas 3", "Utama", "VIP", "VVIP"]);
    private readonly DateTimeBox _tanggal = new(DateTime.Today, false), _tempo = new(DateTime.Today.AddDays(30), false);
    private readonly DataGrid _pasienGrid = Ui.Grid(new Col("norm", "No.RM", 120), new Col("nama", "Nama Pasien", 250));
    private readonly DataGrid _barangGrid = Ui.Grid(new Col("kode", "Kode", 100), new Col("nama", "Nama Obat / BHP", 280), new Col("satuan", "Satuan", 90), new Col("harga", "Harga", 100));
    private readonly DataGrid _items = new() { AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false, FontSize = 12 };
    private readonly ObservableCollection<PiutangObatLine> _lines = [];
    private readonly ComboBox _stok = new() { MinWidth = 220 };
    private readonly TextBlock _summary = new() { FontWeight = Avalonia.Media.FontWeight.Bold, TextWrapping = Avalonia.Media.TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private List<PiutangPasien> _pasien = [];
    private List<PiutangBarang> _barang = [];
    private List<PiutangStok> _stokRows = [];
    private string _noRm = "", _namaPasien = "";

    public PiutangObatView()
    {
        _repo = new PiutangObatRepository(_settings);
        _items.ItemsSource = _lines;
        BuildColumns();
        _items.CellEditEnded += (_, _) => Hitung();
        _items.CurrentCellChanged += (_, _) => Hitung();
        foreach (var box in new[] { _ppn, _ongkir, _uangMuka }) box.TextChanged += (_, _) => Hitung();
        _jenis.SelectionChanged += async (_, _) => await CariBarangAsync();
        _cariPasien.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await CariPasienAsync(); };
        _cariBarang.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await CariBarangAsync(); };
        _pasienGrid.DoubleTapped += (_, _) => PilihPasien();
        _barangGrid.DoubleTapped += async (_, _) => await MuatStokAsync();
        _lokasi.SelectionChanged += (_, _) => { _cariBarang.Tag = null; _stok.ItemsSource = null; _stokRows.Clear(); };
        _barangGrid.Height = 125;
        _pasienGrid.Height = 95;

        var form = Ui.FormColumns([
            ("No.Nota :", new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Children = { _nota, Ui.Btn("Nomor otomatis", async (_, _) => await NomorAsync()) } }),
            ("Tgl.Piutang :", _tanggal), ("Jatuh Tempo :", _tempo), ("Pembeli :", new StackPanel { Spacing = 3, Children = { Ui.Bar(_cariPasien, Ui.Btn("Cari Pasien", async (_, _) => await CariPasienAsync()), Ui.Btn("Pilih Pasien", (_, _) => PilihPasien())), _pasienGrid, _pasienTerpilih } }),
            ("Petugas :", _petugas), ("Lokasi :", _lokasi), ("Jenis Jual :", _jenis), ("Catatan :", _catatan),
        ], 2);
        var itemInput = Ui.FormColumns([
            ("Barang :", new StackPanel { Spacing = 3, Children = { Ui.Bar(_cariBarang, Ui.Btn("Cari Barang", async (_, _) => await CariBarangAsync()), Ui.Btn("Pilih Barang", async (_, _) => await MuatStokAsync())), _barangGrid } }),
            ("Batch / Stok :", _stok), ("Jumlah :", _jumlah), ("Harga + / - :", new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Children = { _tambahHarga, _kurangHarga } }),
            ("Diskon (%) :", _diskon), ("Aturan :", _aturan),
        ], 2);
        var entry = Ui.Panel(new StackPanel { Spacing = 4, Children = { form, Ui.Section("Pilih Barang"), itemInput, Ui.Bar(Ui.Btn("Tambah ke Daftar", async (_, _) => await TambahAsync()), Ui.Btn("Hapus Baris", (_, _) => { if (_items.SelectedItem is PiutangObatLine l) _lines.Remove(l); Hitung(); }), Ui.Btn("Kosongkan", (_, _) => Kosongkan())) } }, new Thickness(8, 5));
        var footer = new StackPanel { Spacing = 5, Children = {
            Ui.FormColumns([("PPN Obat (%) :", _ppn), ("Ongkir :", _ongkir), ("Uang Muka :", _uangMuka)], 3),
            Ui.Bar(_summary, Ui.Btn("Simpan Piutang", async (_, _) => await SimpanAsync())),
        } };
        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(entry, Dock.Top); body.Children.Add(entry); DockPanel.SetDock(footer, Dock.Bottom); body.Children.Add(footer); body.Children.Add(_items);
        Build("Piutang Obat & BHP", body, "Input piutang obat dan BHP mengikuti DlgPiutang Khanza: pilih pasien, petugas, lokasi, barang, stok/batch, lalu simpan stok, riwayat, dan jurnal dalam satu transaksi.");
    }

    private void BuildColumns()
    {
        DataGridTextColumn Col(string title, string path, bool edit = false, double width = 0) => new() { Header = title, Binding = new Binding(path) { Mode = edit ? BindingMode.TwoWay : BindingMode.OneWay, StringFormat = path is nameof(PiutangObatLine.Subtotal) or nameof(PiutangObatLine.BesarDiskon) or nameof(PiutangObatLine.Total) ? "N0" : null }, IsReadOnly = !edit, Width = width > 0 ? new DataGridLength(width) : DataGridLength.Auto };
        _items.Columns.Add(Col("Kode", nameof(PiutangObatLine.Kode)));
        _items.Columns.Add(Col("Nama Barang", nameof(PiutangObatLine.Nama)));
        _items.Columns.Add(Col("Satuan", nameof(PiutangObatLine.Satuan)));
        _items.Columns.Add(Col("Jumlah", nameof(PiutangObatLine.Jumlah), true, 75));
        _items.Columns.Add(Col("Harga", nameof(PiutangObatLine.HargaJual), false, 90));
        _items.Columns.Add(Col("+", nameof(PiutangObatLine.Tambah), true, 65));
        _items.Columns.Add(Col("-", nameof(PiutangObatLine.Kurang), true, 65));
        _items.Columns.Add(Col("Subtotal", nameof(PiutangObatLine.Subtotal)));
        _items.Columns.Add(Col("Diskon %", nameof(PiutangObatLine.DiskonPersen), true, 75));
        _items.Columns.Add(Col("Nilai Diskon", nameof(PiutangObatLine.BesarDiskon)));
        _items.Columns.Add(Col("Total", nameof(PiutangObatLine.Total)));
        _items.Columns.Add(Col("Batch", nameof(PiutangObatLine.Batch)));
        _items.Columns.Add(Col("Faktur", nameof(PiutangObatLine.Faktur)));
        _items.Columns.Add(Col("Aturan Pakai", nameof(PiutangObatLine.Aturan), true, 160));
    }

    public override async Task ReloadAsync() => await RunAsync(async () =>
    {
        var refs = await _repo.ReferensiAsync(); _petugas.SetItems(refs.Petugas); _lokasi.SetItems(refs.Lokasi);
        _petugas.Kode = AppSession.CurrentUser?.KodeLegacy ?? "";
        var config = await ConfigPpnAsync(); _ppn.Text = config ? "11" : "0";
        _nota.Text = await _repo.NomorBerikutnyaAsync(_tanggal.Value);
        Hitung();
    });

    private async Task<bool> ConfigPpnAsync()
    {
        await using var db = await Db.OpenAsync(_settings);
        return (await db.StrAsync("SELECT tampilkan_ppnobat_ralan FROM set_nota LIMIT 1")) == "Yes";
    }

    private async Task NomorAsync() => await RunAsync(async () => _nota.Text = await _repo.NomorBerikutnyaAsync(_tanggal.Value));
    private async Task CariPasienAsync() => await RunAsync(async () =>
    {
        _pasien = (await _repo.CariPasienAsync(_cariPasien.Text)).Select(p => new PiutangPasien(p.NoRm, p.Nama)).ToList();
        Ui.FillRows(_pasienGrid, _pasien.Select(p => new GridRow([p.NoRm, p.Nama], p)));
        Ui.Info(StatusText, $"{_pasien.Count} pasien ditemukan; pilih barisnya.");
    });
    private void PilihPasien()
    {
        if (Ui.Selected<PiutangPasien>(_pasienGrid) is not { } p) return;
        _noRm = p.NoRm; _namaPasien = p.Nama; _pasienTerpilih.Text = $"{p.NoRm} - {p.Nama}"; _pasienGrid.ItemsSource = null;
    }
    private async Task CariBarangAsync() => await RunAsync(async () =>
    {
        _cariBarang.Tag = null;
        _barang = await _repo.CariBarangAsync(_cariBarang.Text, _jenis.SelectedItem?.ToString() ?? "Jual Bebas");
        Ui.FillRows(_barangGrid, _barang.Select(b => new GridRow([b.Kode, b.Nama, b.Satuan, Ui.Money(b.HargaJual)], b)));
        _stok.ItemsSource = null; _stokRows.Clear();
        Ui.Info(StatusText, $"{_barang.Count} barang ditemukan; pilih barang untuk memuat stok lokasi.");
    });
    private async Task MuatStokAsync()
    {
        var barang = Ui.Selected<PiutangBarang>(_barangGrid); if (barang is null) return;
        await RunAsync(async () =>
        {
            if (_lokasi.Kode.Length == 0) throw new InvalidOperationException("Pilih lokasi sebelum memilih barang.");
            _stokRows = await _repo.StokAsync(barang.Kode, _lokasi.Kode, _jenis.SelectedItem?.ToString() ?? "Jual Bebas");
            _stok.ItemsSource = _stokRows.Select(s => $"{(s.Batch.Length > 0 ? $"Batch {s.Batch} / Faktur {s.Faktur} / " : "")}Stok {s.Stok:N2}{(s.Kadaluarsa.Length > 0 ? $" / ED {s.Kadaluarsa}" : "")}").ToList();
            _stok.SelectedIndex = _stokRows.Count > 0 ? 0 : -1;
            _cariBarang.Tag = barang;
            if (_stokRows.Count == 0) throw new InvalidOperationException($"Stok {barang.Nama} tidak tersedia di lokasi terpilih.");
        });
    }
    private async Task TambahAsync() => await RunAsync(async () =>
    {
        if (_cariBarang.Tag is not PiutangBarang b) throw new InvalidOperationException("Pilih barang dari hasil pencarian terlebih dahulu.");
        if (_stok.SelectedIndex < 0 || _stok.SelectedIndex >= _stokRows.Count) throw new InvalidOperationException("Pilih batch/stok yang tersedia.");
        var stock = _stokRows[_stok.SelectedIndex];
        _lines.Add(new PiutangObatLine { Kode = b.Kode, Nama = b.Nama, KodeSatuan = b.KodeSat, Satuan = b.Satuan,
            HargaJual = stock.HargaJual, HargaBeli = stock.HargaBeli, Stok = stock.Stok, Batch = stock.Batch, Faktur = stock.Faktur,
            Jumlah = Ui.ParseNumber(_jumlah.Text), Tambah = Ui.ParseNumber(_tambahHarga.Text), Kurang = Ui.ParseNumber(_kurangHarga.Text),
            DiskonPersen = Ui.ParseNumber(_diskon.Text), Aturan = _aturan.Text ?? "" });
        _jumlah.Text = "1"; _tambahHarga.Text = "0"; _kurangHarga.Text = "0"; _diskon.Text = "0"; _aturan.Text = ""; Hitung();
    });
    private (double Items, double Ppn, double Tagihan, double Sisa) Total()
    {
        var items = _lines.Sum(x => x.Total); var ppn = items * Ui.ParseNumber(_ppn.Text) / 100;
        var tagihan = items + ppn + Ui.ParseNumber(_ongkir.Text); return (items, ppn, tagihan, tagihan - Ui.ParseNumber(_uangMuka.Text));
    }
    private void Hitung()
    {
        try { var t = Total(); _summary.Text = $"Grand Total: {Ui.Money(t.Items)}    PPN: {Ui.Money(t.Ppn)}    Tagihan + PPN + Ongkir: {Ui.Money(t.Tagihan)}    Sisa Piutang: {Ui.Money(t.Sisa)}"; }
        catch { _summary.Text = "Masukkan nilai PPN, ongkir, dan uang muka yang valid."; }
    }
    private async Task SimpanAsync() => await RunAsync(async () =>
    {
        var h = new PiutangHeader(_nota.Text ?? "", _tanggal.Value, _tempo.Value, _petugas.Kode, _noRm, _namaPasien,
            _catatan.Text ?? "", _jenis.SelectedItem?.ToString() ?? "Jual Bebas", _lokasi.Kode, _lokasi.Nama,
            Ui.ParseNumber(_ppn.Text), Ui.ParseNumber(_ongkir.Text), Ui.ParseNumber(_uangMuka.Text));
        await _repo.SimpanAsync(h, _lines.ToList(), AppSession.CurrentUser?.KodeLegacy ?? "-");
        _lines.Clear(); _nota.Text = await _repo.NomorBerikutnyaAsync(_tanggal.Value); _uangMuka.Text = "0"; _ongkir.Text = "0"; Hitung();
    }, "Piutang obat/BHP berhasil disimpan.");
    private void Kosongkan() { _lines.Clear(); _ongkir.Text = "0"; _uangMuka.Text = "0"; _cariBarang.Tag = null; Hitung(); }
}
