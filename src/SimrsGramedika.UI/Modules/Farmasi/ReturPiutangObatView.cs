using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Farmasi;

/// <summary>Retur Piutang Obat &amp; BHP (DlgReturPiutang dan DlgCariReturPiutang): pilih nota piutang pasien, isi jumlah retur, stok kembali ke depo.</summary>
public sealed class ReturPiutangObatView : PageView
{
    private static double Angka(string? s) => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    private static string Fmt(double v) => v.ToString("0.##", Ui.Id);

    public sealed class Baris(ReturPiutangRincian rincian) : INotifyPropertyChanged
    {
        private string _jumlah = "", _harga = Fmt(rincian.HargaPiutang);
        public ReturPiutangRincian Asal { get; } = rincian;
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Ubah(string n) { PropertyChanged?.Invoke(this, new(n)); PropertyChanged?.Invoke(this, new(nameof(Total))); }
        public string Jumlah { get => _jumlah; set { _jumlah = value ?? ""; Ubah(nameof(Jumlah)); } }
        public string Harga { get => _harga; set { _harga = value ?? ""; Ubah(nameof(Harga)); } }
        public double JumlahAngka => Angka(_jumlah);
        public string Total => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga)) : "";
        public string Sisa => Fmt(Asal.Sisa);
        public ReturPiutangBaris Data => new(Asal.Nota, Asal.Kode, Asal.NoBatch, Asal.NoFaktur, JumlahAngka, Angka(_harga));
    }

    private readonly ReturPiutangObatService _svc;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false);
    private readonly TextBox _nomor = new() { IsReadOnly = true };
    private readonly TextBox _noRm = Ui.Text("No. RM pasien");
    private readonly LookupBox _petugas = new(), _lokasi = new();
    private readonly ComboBox _nota = new() { MinWidth = 260 };
    private readonly ObservableCollection<Baris> _items = [];
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly TextBlock _total = new() { FontWeight = FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly DataGrid _daftar = Ui.Grid(new Col("no_retur_piutang", "No.Retur"), new Col("tgl_retur", "Tanggal"), new Col("no_rkm_medis", "No.RM"),
        new Col("nm_pasien", "Pasien"), new Col("petugas", "Petugas"), new Col("nm_bangsal", "Lokasi"), new Col("nota_piutang", "Nota Piutang"),
        new Col("kode_brng", "Kode"), new Col("nama_brng", "Nama Barang"), new Col("no_batch", "No.Batch"), new Col("jml_retur", "Jumlah"),
        new Col("h_retur", "Harga Retur"), new Col("subtotal", "Subtotal"));
    private readonly TextBox _cariDaftar = Ui.Text("Cari...");
    private readonly PeriodPicker _period = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private List<Row> _notaRows = [];

    public ReturPiutangObatView(AuthenticatedUser user)
    {
        _svc = new ReturPiutangObatService(DatabaseSettings.Load(), user);
        _grid.ItemsSource = _items;
        DataGridTextColumn Ro(string h, string path) => new() { Header = h, Binding = new Binding(path), IsReadOnly = true };
        DataGridTextColumn Rw(string h, string path, double w) => new() { Header = h, Binding = new Binding(path) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(w) };
        _grid.Columns.Add(Rw("Jml.Retur", nameof(Baris.Jumlah), 90));
        _grid.Columns.Add(Ro("Nota", "Asal.Nota"));
        _grid.Columns.Add(Ro("Kode", "Asal.Kode"));
        _grid.Columns.Add(Ro("Nama Barang", "Asal.Nama"));
        _grid.Columns.Add(Ro("Satuan", "Asal.Satuan"));
        _grid.Columns.Add(Ro("Jml.Nota", "Asal.JumlahPiutang"));
        _grid.Columns.Add(Ro("Sudah Retur", "Asal.SudahRetur"));
        _grid.Columns.Add(Ro("Sisa", nameof(Baris.Sisa)));
        _grid.Columns.Add(Rw("Harga Retur", nameof(Baris.Harga), 110));
        _grid.Columns.Add(Ro("Subtotal", nameof(Baris.Total)));
        _grid.Columns.Add(Ro("No.Batch", "Asal.NoBatch"));
        _grid.Columns.Add(Ro("No.Faktur", "Asal.NoFaktur"));
        _grid.CellEditEnded += (_, _) => UpdateTotal();
        _cariDaftar.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await DaftarAsync(); };

        var top = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("No. Retur"), _nomor, Ui.L("Tanggal"), _tanggal, Ui.L("Petugas"), _petugas, Ui.L("Lokasi"), _lokasi),
                Ui.Bar(Ui.L("No. RM"), _noRm, Ui.Btn("Cari Nota", async (_, _) => await CariNotaAsync()), Ui.L("Nota piutang"), _nota,
                    Ui.Btn("Tambah Rincian Nota", async (_, _) => await TambahRincianAsync())),
                Ui.Bar(Ui.Btn("Simpan", async (_, _) => await SimpanAsync()), Ui.Btn("Kosongkan", (_, _) => { _items.Clear(); UpdateTotal(); }), _total),
                Ui.Hint("Cari nota piutang pasien, tambahkan rinciannya, lalu isi Jml.Retur (tidak boleh melebihi Sisa). Harga retur awalnya harga jual bersih nota."),
            },
        };
        var input = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        input.Children.Add(top);
        input.Children.Add(_grid);

        var daftar = new DockPanel();
        var bar = Ui.Bar(_cariDaftar, _period, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()),
            Ui.Btn("Batalkan Retur Terpilih", async (_, _) => await BatalAsync()));
        DockPanel.SetDock(bar, Dock.Top);
        daftar.Children.Add(bar);
        daftar.Children.Add(_daftar);

        Build("Retur Piutang Obat & BHP",
            new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            "Retur obat dari nota piutang pasien: stok depo bertambah, riwayat dan batch tercatat, dan dijurnal (Retur Piutang Obat terhadap Kontra Retur Piutang Obat).");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            var refs = await _svc.ReferensiAsync();
            _petugas.SetItems(refs.Petugas);
            _lokasi.SetItems(refs.Lokasi);
            _petugas.Kode = AppSession.CurrentUser?.UserId ?? "";
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
        });
        await DaftarAsync();
    }

    private async Task CariNotaAsync() => await RunAsync(async () =>
    {
        var rm = (_noRm.Text ?? "").Trim();
        if (rm.Length == 0) { Ui.Err(StatusText, "Isi No. RM pasien."); return; }
        _notaRows = await _svc.NotaPasienAsync(rm);
        _nota.ItemsSource = _notaRows.Select(r => $"{r.S("nota_piutang")}  {Ui.Money(r.D("sisapiutang"))}").ToList();
        _nota.SelectedIndex = _notaRows.Count > 0 ? 0 : -1;
        Ui.Info(StatusText, _notaRows.Count == 0 ? "Pasien ini tidak punya nota piutang." : $"{_notaRows.Count} nota piutang");
    });

    private async Task TambahRincianAsync() => await RunAsync(async () =>
    {
        if (_nota.SelectedIndex < 0) { Ui.Err(StatusText, "Pilih nota piutang."); return; }
        var nota = _notaRows[_nota.SelectedIndex].S("nota_piutang");
        if (_lokasi.Kode.Length == 0 && _notaRows[_nota.SelectedIndex].S("kd_bangsal") is { Length: > 0 } lok) _lokasi.Kode = lok;
        foreach (var r in await _svc.RincianAsync(nota))
            if (!_items.Any(b => b.Asal.Nota == r.Nota && b.Asal.Kode == r.Kode && b.Asal.NoBatch == r.NoBatch && b.Asal.NoFaktur == r.NoFaktur))
                _items.Add(new Baris(r));
        UpdateTotal();
    });

    private void UpdateTotal() => _total.Text = $"Total retur {Ui.Money(ReturPiutangObatService.Total(_items.Select(b => b.Data)))}";

    private async Task SimpanAsync()
    {
        if (_petugas.Kode.Length == 0 || _lokasi.Kode.Length == 0 || (_noRm.Text ?? "").Trim().Length == 0)
        { Ui.Err(StatusText, "Pasien, petugas, dan lokasi wajib diisi."); return; }
        var baris = _items.Where(b => b.JumlahAngka > 0).Select(b => b.Data).ToList();
        if (baris.Count == 0) { Ui.Err(StatusText, "Belum ada obat yang diretur."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan Retur", $"Simpan retur {baris.Count} obat senilai {Ui.Money(ReturPiutangObatService.Total(baris))}?")) return;
        await RunAsync(async () =>
        {
            var no = await _svc.SimpanAsync(new ReturPiutangHeader(_tanggal.Value, _petugas.Kode, (_noRm.Text ?? "").Trim(), _lokasi.Kode), baris);
            _items.Clear();
            UpdateTotal();
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)";
            await DaftarAsync();
            Ui.Ok(StatusText, $"Retur {no} tersimpan.");
        });
    }

    private async Task BatalAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih baris pada daftar terlebih dahulu."); return; }
        var no = r.S("no_retur_piutang");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Retur", $"Batalkan retur {no} seluruhnya? Stok dikurangi kembali, jurnal dibalik, dan datanya dihapus.")) return;
        await RunAsync(async () =>
        {
            await _svc.HapusAsync(no);
            await DaftarAsync();
            Ui.Ok(StatusText, $"{no} dibatalkan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
        Ui.Fill(_daftar, await _svc.DaftarAsync(_period.From, _period.To, _cariDaftar.Text)));
}
