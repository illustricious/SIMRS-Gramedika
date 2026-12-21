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

/// <summary>Hibah Obat &amp; BHP (InventoryHibahObatBHP dan InventoryCariHibahObatBHP): input hibah, stok, batch, jurnal, dan pembatalan.</summary>
public sealed class HibahObatView : PageView
{
    public const string Izin = "hibah_obat_bhp";

    private readonly DatabaseSettings _settings = DatabaseSettings.Load();
    private readonly HibahObatRepository _repo;
    private readonly TextBox _noHibah = Ui.Text("Nomor hibah", 20), _cari = Ui.Text("Cari kode / nama barang...");
    private readonly LookupBox _pemberi = new(), _petugas = new(), _lokasi = new();
    private readonly DateTimeBox _tanggal = new(DateTime.Today, false);
    private readonly DataGrid _hasil = Ui.Grid(new Col("kode", "Kode"), new Col("nama", "Nama Barang"), new Col("satuan", "Satuan"), new Col("besar", "Satuan Besar"), new Col("isi", "Isi"));
    private readonly DataGrid _items = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false, FontSize = 12,
    };
    private readonly ObservableCollection<HibahObatLine> _lines = [];
    private readonly DataGrid _daftar = Ui.Grid(new Col("no_hibah", "No.Hibah"), new Col("tgl_hibah", "Tanggal"), new Col("nama_pemberi", "Asal Hibah"),
        new Col("petugas", "Petugas"), new Col("nm_bangsal", "Lokasi"), new Col("totalhibah", "Total Hibah"), new Col("totalnilai", "Total Diakui"));
    private readonly TextBox _cariDaftar = Ui.Text("Cari no. hibah / asal / lokasi...");
    private readonly PeriodPicker _period = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private readonly TextBlock _total = new() { FontWeight = Avalonia.Media.FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center, TextWrapping = Avalonia.Media.TextWrapping.Wrap };

    public HibahObatView()
    {
        _repo = new HibahObatRepository(_settings);
        _items.ItemsSource = _lines;
        BuildColumns();
        _items.CellEditEnded += (_, _) => HitungTotal();
        _items.CurrentCellChanged += (_, _) => HitungTotal();
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await CariAsync(); };
        _cariDaftar.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await DaftarAsync(); };
        _hasil.DoubleTapped += (_, _) => TambahTerpilih();
        _hasil.Height = 170;

        var nomor = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children =
            { _noHibah, Ui.Btn("Nomor otomatis", async (_, _) => await NomorOtomatisAsync()) } };
        var kiri = Ui.Form(("No.Hibah :", nomor), ("Asal Hibah :", _pemberi), ("Petugas :", _petugas));
        var kanan = Ui.Form(("Tanggal :", _tanggal), ("Lokasi :", _lokasi));
        var kepala = new Avalonia.Controls.Grid { ColumnDefinitions = new ColumnDefinitions("*,24,*"), MaxWidth = 1150, HorizontalAlignment = HorizontalAlignment.Left };
        kepala.Children.Add(kiri);
        Avalonia.Controls.Grid.SetColumn(kanan, 2);
        kepala.Children.Add(kanan);

        var inputAtas = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                kepala,
                Ui.Bar(_cari, Ui.Btn("Cari Barang", async (_, _) => await CariAsync()), Ui.Btn("Tambah", (_, _) => TambahTerpilih())),
                Ui.Hint(_settings.AktifkanBatchObat ? "Batch aktif: nomor batch dan tanggal kadaluarsa wajib." : "Nilai hibah per satuan hibah; nilai diakui menjadi dasar jurnal persediaan."),
                _hasil,
                Ui.Bar(Ui.Btn("Hapus Baris", (_, _) => { if (_items.SelectedItem is HibahObatLine l) _lines.Remove(l); HitungTotal(); }),
                    Ui.Btn("Kosongkan", (_, _) => { _lines.Clear(); HitungTotal(); }), Ui.Btn("Simpan Hibah", async (_, _) => await SimpanAsync()), _total),
            },
        };
        var input = new DockPanel();
        DockPanel.SetDock(inputAtas, Dock.Top);
        input.Children.Add(inputAtas);
        input.Children.Add(_items);

        var daftar = new DockPanel();
        var bar = Ui.Bar(_cariDaftar, _period, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()),
            Ui.Btn("Batalkan Hibah Terpilih", async (_, _) => await BatalkanAsync()));
        DockPanel.SetDock(bar, Dock.Top);
        daftar.Children.Add(bar);
        daftar.Children.Add(_daftar);
        Build("Hibah Obat & BHP", new TabControl
        {
            Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } },
        }, "Hibah obat dan BHP: tambah stok gudang, catat batch bila aktif, dan jurnal Hibah Obat / Kontra Hibah Obat sebesar nilai diakui.");
    }

    private void BuildColumns()
    {
        DataGridTextColumn Read(string title, string path) => new() { Header = title, Binding = new Binding(path), IsReadOnly = true };
        DataGridTextColumn Edit(string title, string path, double width) => new() { Header = title, Binding = new Binding(path) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(width) };
        DataGridTextColumn Money(string title, string path) => new() { Header = title, Binding = new Binding(path) { StringFormat = "N0" }, IsReadOnly = true };
        _items.Columns.Add(Read("Kode", nameof(HibahObatLine.Kode)));
        _items.Columns.Add(Read("Nama Barang", nameof(HibahObatLine.Nama)));
        _items.Columns.Add(Edit("Jumlah", nameof(HibahObatLine.Jumlah), 80));
        _items.Columns.Add(new DataGridCheckBoxColumn { Header = "Sat.Besar", Binding = new Binding(nameof(HibahObatLine.PakaiSatuanBesar)) { Mode = BindingMode.TwoWay } });
        _items.Columns.Add(Read("Satuan Hibah", nameof(HibahObatLine.SatuanHibah)));
        _items.Columns.Add(Read("Jumlah Kecil", nameof(HibahObatLine.JumlahKecil)));
        _items.Columns.Add(Edit("Nilai Hibah", nameof(HibahObatLine.NilaiHibah), 110));
        _items.Columns.Add(Money("Subtotal Hibah", nameof(HibahObatLine.SubtotalHibah)));
        _items.Columns.Add(Edit("Nilai Diakui", nameof(HibahObatLine.NilaiDiakui), 110));
        _items.Columns.Add(Money("Subtotal Diakui", nameof(HibahObatLine.SubtotalDiakui)));
        _items.Columns.Add(Edit("No.Batch", nameof(HibahObatLine.NoBatch), 110));
        _items.Columns.Add(Edit("Kadaluarsa (dd/MM/yyyy)", nameof(HibahObatLine.Kadaluarsa), 150));
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            var refs = await _repo.ReferensiAsync();
            _pemberi.SetItems(refs.Pemberi);
            _petugas.SetItems(refs.Petugas);
            _lokasi.SetItems(refs.Lokasi);
            _petugas.Kode = AppSession.CurrentUser?.KodeLegacy ?? "";
            _noHibah.Text = await _repo.NomorBerikutnyaAsync(_tanggal.Value);
        });
        await DaftarAsync();
    }

    private async Task CariAsync() => await RunAsync(async () =>
    {
        var list = await _repo.CariBarangAsync(_cari.Text);
        Ui.FillRows(_hasil, list.Select(l => new GridRow([l.Kode, l.Nama, l.NamaSatKecil, l.NamaSatBesar, l.Isi.ToString("0.##")], l)));
        Ui.Info(StatusText, $"{list.Count} barang ditemukan");
    });

    private async Task NomorOtomatisAsync() => await RunAsync(async () =>
        _noHibah.Text = await _repo.NomorBerikutnyaAsync(_tanggal.Value));

    private void TambahTerpilih()
    {
        if ((_hasil.SelectedItem as GridRow)?.Tag is not HibahObatLine b) return;
        var line = new HibahObatLine
        {
            Kode = b.Kode, Nama = b.Nama, KdJns = b.KdJns, SatKecil = b.SatKecil, NamaSatKecil = b.NamaSatKecil,
            SatBesar = b.SatBesar, NamaSatBesar = b.NamaSatBesar, Isi = b.Isi,
            PakaiSatuanBesar = b.PakaiSatuanBesar, NilaiHibah = b.NilaiHibah, NilaiDiakui = b.NilaiDiakui, Jumlah = 1,
        };
        line.PropertyChanged += (_, _) => HitungTotal();
        _lines.Add(line);
        _items.SelectedItem = line;
        HitungTotal();
    }

    private void HitungTotal()
    {
        var t = HibahObatRepository.Totals(_lines);
        _total.Text = $"Total hibah {Ui.Money(t.Hibah)}  •  Total diakui {Ui.Money(t.Diakui)}";
    }

    private async Task SimpanAsync()
    {
        var active = _lines.Where(l => l.Jumlah > 0).ToList();
        if (active.Count == 0) { Ui.Err(StatusText, "Belum ada barang dengan jumlah positif."); return; }
        if (AppSession.CurrentUser?.HasPermission(Izin) != true) { Ui.Err(StatusText, "Akun tidak memiliki hak Hibah Obat & BHP."); return; }
        var t = HibahObatRepository.Totals(active);
        if (!await Dialogs.ConfirmAsync(this, "Simpan Hibah", $"Simpan hibah {_noHibah.Text} ({active.Count} baris), nilai diakui {Ui.Money(t.Diakui)}?")) return;
        await RunAsync(async () =>
        {
            var header = new HibahObatHeader((_noHibah.Text ?? "").Trim(), _pemberi.Kode, _petugas.Kode, _tanggal.Value, _lokasi.Kode);
            await _repo.SimpanAsync(header, active, AppSession.CurrentUser?.KodeLegacy ?? "");
            _lines.Clear();
            _noHibah.Text = await _repo.NomorBerikutnyaAsync(_tanggal.Value);
            HitungTotal();
            await DaftarAsync();
            Ui.Ok(StatusText, $"Hibah {header.NoHibah} tersimpan.");
        });
    }

    private async Task BatalkanAsync()
    {
        var no = Ui.Selected<Row>(_daftar)?.S("no_hibah") ?? "";
        if (no.Length == 0) { Ui.Err(StatusText, "Pilih hibah yang akan dibatalkan."); return; }
        if (AppSession.CurrentUser?.HasPermission(Izin) != true) { Ui.Err(StatusText, "Akun tidak memiliki hak Hibah Obat & BHP."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Hibah", $"Batalkan hibah {no}? Stok dikurangi kembali dan jurnal dibalik. Tidak bisa diurungkan.")) return;
        await RunAsync(async () =>
        {
            await _repo.HapusAsync(no, AppSession.CurrentUser?.KodeLegacy ?? "");
            await DaftarAsync();
            Ui.Ok(StatusText, $"Hibah {no} dibatalkan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () => Ui.Fill(_daftar,
        await _repo.DaftarAsync(_period.From, _period.To, _cariDaftar.Text)));
}
