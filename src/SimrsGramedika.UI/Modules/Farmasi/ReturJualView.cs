using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Farmasi;

public sealed class ReturJualView : PageView
{
    private readonly ReturJualRepository _repo = new(DatabaseSettings.Load(), AppSession.CurrentUser ?? new AuthenticatedUser());
    private readonly TextBox _cariNota = Ui.Text("No. nota / RM / pasien..."), _noRetur = Ui.Text("Nomor retur", 20);
    private readonly DataGrid _notas = Ui.Grid(new Col("nota_jual", "Nota Asal"), new Col("tgl_jual", "Tanggal"),
        new Col("no_rkm_medis", "No. RM"), new Col("nm_pasien", "Pasien"), new Col("nm_bangsal", "Lokasi"), new Col("total", "Total"));
    private readonly DataGrid _sold = Ui.Grid(new Col("kode_brng", "Kode"), new Col("nama_brng", "Barang"),
        new Col("satuan", "Satuan"), new Col("no_batch", "Batch"), new Col("no_faktur", "Faktur"),
        new Col("jumlah", "Terjual"), new Col("sudah_retur", "Sudah retur"),
        new Col("sisa", "Sisa"), new Col("h_jual", "Harga", Money: true), new Col("stok", "Stok"));
    private readonly DataGrid _draft = new() { AutoGenerateColumns = false, IsReadOnly = false,
        GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, HeadersVisibility = DataGridHeadersVisibility.Column,
        CanUserSortColumns = false };
    private readonly ObservableCollection<ReturJualDraft> _items = [];
    private readonly TextBox _jumlah = Ui.Number(1);
    private readonly DateTimeBox _tanggal = new(DateTime.Today, false);
    private readonly TextBlock _total = new() { FontWeight = Avalonia.Media.FontWeight.Bold };
    private readonly PeriodPicker _period = new(false, new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1));
    private readonly TextBox _cariDaftar = Ui.Text("Cari no retur / RM / pasien...");
    private readonly DataGrid _daftar = Ui.Grid(new Col("no_retur_jual", "No. Retur"), new Col("tgl_retur", "Tanggal"),
        new Col("no_rkm_medis", "No. RM"), new Col("nm_pasien", "Pasien"), new Col("petugas", "Petugas"),
        new Col("nm_bangsal", "Lokasi"), new Col("jumlah_item", "Baris"), new Col("total", "Total", Money: true));
    private Row? _nota;
    private List<ReturJualLine> _available = [];
    private List<Row> _listed = [];
    private static readonly Col[] KolomCetak =
    [
        new("no_retur_jual", "No. Retur"), new("tgl_retur", "Tanggal"), new("no_rkm_medis", "No. RM"),
        new("nm_pasien", "Pasien"), new("petugas", "Petugas"), new("nm_bangsal", "Lokasi"),
        new("jumlah_item", "Baris"), new("total", "Total", Money: true),
    ];

    public ReturJualView()
    {
        _draft.ItemsSource = _items;
        _notas.Height = 150;
        _sold.Height = 150;
        _draft.Height = 180;
        _draft.Columns.Add(new DataGridTextColumn { Header = "Kode", Binding = new Binding(nameof(ReturJualDraft.Kode)), IsReadOnly = true });
        _draft.Columns.Add(new DataGridTextColumn { Header = "Barang", Binding = new Binding(nameof(ReturJualDraft.Nama)), IsReadOnly = true, Width = new DataGridLength(2, DataGridLengthUnitType.Star) });
        _draft.Columns.Add(new DataGridTextColumn { Header = "Batch", Binding = new Binding(nameof(ReturJualDraft.Batch)), IsReadOnly = true });
        _draft.Columns.Add(new DataGridTextColumn { Header = "Faktur", Binding = new Binding(nameof(ReturJualDraft.Faktur)), IsReadOnly = true });
        _draft.Columns.Add(new DataGridTextColumn { Header = "Jumlah retur", Binding = new Binding(nameof(ReturJualDraft.Jumlah)) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(120) });
        _draft.Columns.Add(new DataGridTextColumn { Header = "Harga", Binding = new Binding(nameof(ReturJualDraft.Harga)) { StringFormat = "N0" }, IsReadOnly = true });
        _draft.Columns.Add(new DataGridTextColumn { Header = "Subtotal", Binding = new Binding(nameof(ReturJualDraft.Subtotal)) { StringFormat = "N0" }, IsReadOnly = true });
        _draft.CellEditEnded += (_, _) => HitungTotal();
        _draft.CurrentCellChanged += (_, _) => HitungTotal();
        _items.CollectionChanged += (_, _) => HitungTotal();
        _notas.DoubleTapped += async (_, _) => await PilihNotaAsync();
        _cariNota.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await CariNotaAsync(); };
        _cariDaftar.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await DaftarAsync(); };

        var search = Ui.Bar(_cariNota, Ui.Btn("Cari Nota", async (_, _) => await CariNotaAsync()));
        var select = Ui.Bar(Ui.Btn("Muat Barang Nota Terpilih", async (_, _) => await PilihNotaAsync()));
        var qtyBar = Ui.Bar(Ui.L("Jumlah:"), _jumlah, Ui.Btn("Tambah Barang Terpilih", (_, _) => TambahBarang()));
        var head = new StackPanel { Spacing = 6, Children =
        {
            Ui.Form(("No.Retur :", _noRetur), ("Tanggal :", _tanggal)),
            search, _notas, select, Ui.Hint("Pilih nota Jual Bebas yang lunas. Retur dibatasi jumlah yang terjual dikurangi retur sebelumnya."),
            _sold, qtyBar, _draft, Ui.Bar(Ui.Btn("Hapus Barang Terpilih", (_, _) => HapusDraft(), AppSession.CurrentUser?.HasPermission(ReturJualRepository.Permission) == true)),
            Ui.Bar(Ui.Btn("Simpan Retur", async (_, _) => await SimpanAsync(), AppSession.CurrentUser?.HasPermission(ReturJualRepository.Permission) == true), _total),
        }};
        var input = new ScrollViewer { Content = head, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };

        var list = new DockPanel();
        var filters = Ui.Bar(_cariDaftar, _period, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()),
            Ui.Btn("Cetak PDF", async (_, _) => await CetakAsync(), AppSession.CurrentUser?.HasPermission(ReturJualRepository.Permission) == true),
            Ui.Btn("Batalkan Retur", async (_, _) => await BatalkanAsync(), AppSession.CurrentUser?.IsAdminUtama == true));
        DockPanel.SetDock(filters, Dock.Top); list.Children.Add(filters); list.Children.Add(_daftar);
        Build("Retur Dari Pembeli", new TabControl
        {
            Items = { new TabItem { Header = "Input Retur", Content = input }, new TabItem { Header = "Daftar Retur", Content = list } },
        }, "Retur Jual Bebas memakai batch dan faktur dari nota asal. Berlaku untuk nota lunas tanpa PPN, racikan, diskon, atau biaya tambahan.");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () => _noRetur.Text = await _repo.NomorBerikutnyaAsync(_tanggal.Value));
        await CariNotaAsync(); await DaftarAsync();
    }

    private async Task CariNotaAsync() => await RunAsync(async () =>
    {
        var rows = await _repo.CariNotaAsync(_cariNota.Text);
        Ui.FillRows(_notas, rows.Select(r => new GridRow([r.S("nota_jual"), Ui.Fmt(r, new Col("tgl_jual", "")), r.S("no_rkm_medis"),
            r.S("nm_pasien"), r.S("nm_bangsal"), Ui.Money(r.D("total"))], r)));
        Ui.Info(StatusText, $"{rows.Count:N0} nota ditemukan.");
    });

    private async Task PilihNotaAsync()
    {
        if (Ui.Selected<Row>(_notas) is not { } row) { Ui.Err(StatusText, "Pilih nota asal terlebih dahulu."); return; }
        await RunAsync(async () =>
        {
            _available = await _repo.BarangNotaAsync(row.S("nota_jual"));
            _nota = row; _items.Clear();
            Ui.FillRows(_sold, _available.Select(x => new GridRow([x.Kode, x.Nama, x.Satuan, x.Batch, x.Faktur, x.Terjual.ToString("N2", Ui.Id),
                x.SudahDiretur.ToString("N2", Ui.Id), x.Sisa.ToString("N2", Ui.Id), Ui.Money(x.Harga), x.Stok.ToString("N2", Ui.Id)], x)));
            Ui.Info(StatusText, $"{_available.Count:N0} item masih dapat diretur dari nota {row.S("nota_jual")}.");
        });
    }

    private void TambahBarang()
    {
        if (Ui.Selected<ReturJualLine>(_sold) is not { } line) { Ui.Err(StatusText, "Pilih barang dari daftar nota."); return; }
        try
        {
            var qty = Ui.ParseNumber(_jumlah.Text);
            if (qty <= 0 || qty > line.Sisa) throw new ArgumentException("Jumlah harus positif dan tidak melebihi sisa jumlah pada nota asal.");
            if (_items.Any(x => x.Kode == line.Kode && x.Batch == line.Batch && x.Faktur == line.Faktur))
                throw new ArgumentException("Barang dan batch dari faktur ini sudah ada di daftar retur.");
            _items.Add(new ReturJualDraft(line, qty)); HitungTotal(); Ui.Ok(StatusText, "Barang masuk ke daftar retur.");
        }
        catch (Exception ex) { Ui.Err(StatusText, ex.Message); }
    }

    private void HitungTotal() => _total.Text = $"Total retur: Rp {Ui.Money(_items.Sum(x => x.Subtotal))}";

    private void HapusDraft()
    {
        if (_draft.SelectedItem is not ReturJualDraft item) { Ui.Err(StatusText, "Pilih item yang akan dihapus dari draf."); return; }
        _items.Remove(item);
        HitungTotal();
        Ui.Ok(StatusText, "Item dihapus dari draf retur.");
    }

    private async Task SimpanAsync()
    {
        if (_nota is null) { Ui.Err(StatusText, "Pilih nota asal terlebih dahulu."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan Retur", $"Simpan retur {_noRetur.Text} sebesar Rp {Ui.Money(_items.Sum(x => x.Subtotal))}?")) return;
        await RunAsync(async () =>
        {
            await _repo.SimpanAsync(_noRetur.Text ?? "", _tanggal.Value, AppSession.CurrentUser?.KodeLegacy ?? "", _nota.S("nota_jual"),
                _items.Select(x => new ReturJualItem(x.Nota, x.Kode, x.KodeSat, x.Harga, x.Jumlah, x.Batch, x.Faktur)).ToList());
            _items.Clear(); _nota = null; _available.Clear(); _sold.ItemsSource = null;
            _noRetur.Text = await _repo.NomorBerikutnyaAsync(_tanggal.Value);
            await DaftarAsync();
        }, "Retur disimpan; stok, riwayat, dan jurnal sudah dicatat.");
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
    {
        var from = _period.From; var to = _period.To;
        _listed = await _repo.DaftarAsync(from, to, _cariDaftar.Text);
        Ui.Fill(_daftar, _listed);
    });

    private async Task CetakAsync() => await RunAsync(async () =>
    {
        var total = _listed.Sum(r => r.D("total"));
        var path = ReportPdf.GeneratePdf("Retur Dari Pembeli", $"Periode {_period.From:dd/MM/yyyy} s.d. {_period.To:dd/MM/yyyy}",
            KolomCetak, _listed, [$"Total retur: Rp {Ui.Money(total)}"], await KopInstansi.MuatAsync(DatabaseSettings.Load()));
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
    }, "PDF retur dibuat.");

    private async Task BatalkanAsync()
    {
        if (AppSession.CurrentUser?.IsAdminUtama != true) { Ui.Err(StatusText, "Pembatalan retur hanya boleh dilakukan Admin Utama."); return; }
        if (Ui.Selected<Row>(_daftar) is not { } selected) { Ui.Err(StatusText, "Pilih dokumen retur yang akan dibatalkan."); return; }
        var no = selected.S("no_retur_jual");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Retur", $"Batalkan retur {no}? Stok dan jurnal akan dibalik.")) return;
        await RunAsync(async () =>
        {
            await _repo.HapusAsync(no, AppSession.CurrentUser?.KodeLegacy ?? "");
            await DaftarAsync();
        }, "Retur dibatalkan; stok dikurangi dan jurnal pembalik dicatat.");
    }

    private sealed class ReturJualDraft : INotifyPropertyChanged
    {
        private double _jumlah;
        public string Nota { get; } public string Kode { get; } public string Nama { get; } public string KodeSat { get; }
        public string Batch { get; }
        public string Faktur { get; }
        public double Harga { get; }
        public double Jumlah { get => _jumlah; set { _jumlah = value; PropertyChanged?.Invoke(this, new(nameof(Jumlah))); PropertyChanged?.Invoke(this, new(nameof(Subtotal))); } }
        public double Subtotal => Harga * Jumlah;
        public event PropertyChangedEventHandler? PropertyChanged;
        public ReturJualDraft(ReturJualLine line, double jumlah)
        {
            Nota = line.Nota; Kode = line.Kode; Nama = line.Nama; KodeSat = line.KodeSat;
            Batch = line.Batch; Faktur = line.Faktur; Harga = line.Harga; _jumlah = jumlah;
        }
    }
}
