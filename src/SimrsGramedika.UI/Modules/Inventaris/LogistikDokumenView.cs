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

public enum LogistikDokumen { SuratPemesanan, Permintaan, Pengajuan }

/// <summary>
/// Surat pemesanan, permintaan, and pengajuan barang non medis / dapur (legacy IPSRSSuratPemesanan/IPSRSPermintaan/
/// IPSRSPengajuanBarangNonMedis and the Dapur twins): input tab, plus a list tab with the status and delete actions of
/// Khanza's Cari windows.
/// </summary>
public class LogistikDokumenView : PageView
{
    private static double Angka(string s) => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    private static string Fmt(double v) => v.ToString("0.##", Ui.Id);

    private sealed class Baris(LogistikOpnameBaris item) : INotifyPropertyChanged
    {
        private string _jumlah = "", _harga = Fmt(item.Harga), _dis = "0", _ket = "";
        public LogistikOpnameBaris Item { get; } = item;
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Ubah() { foreach (var n in new[] { nameof(Subtotal), nameof(Diskon), nameof(Total) }) PropertyChanged?.Invoke(this, new(n)); }
        public string Jumlah { get => _jumlah; set { _jumlah = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Jumlah))); Ubah(); } }
        public string Harga { get => _harga; set { _harga = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Harga))); Ubah(); } }
        public string Dis { get => _dis; set { _dis = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Dis))); Ubah(); } }
        public string Ket { get => _ket; set { _ket = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Ket))); } }
        public double JumlahAngka => Angka(_jumlah);
        public LogistikBeliBaris Surat => new(Item.Kode, JumlahAngka, Angka(_harga), Angka(_dis), false);
        public LogistikPermintaanBaris Minta => new(Item.Kode, JumlahAngka, _ket);
        public LogistikPengajuanBaris Ajuan => new(Item.Kode, JumlahAngka, Angka(_harga));
        public string Subtotal => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga)) : "";
        public string Diskon => JumlahAngka > 0 ? Fmt(Math.Round(JumlahAngka * Angka(_harga) * Angka(_dis) / 100, MidpointRounding.AwayFromZero)) : "";
        public string Total => JumlahAngka > 0 ? Fmt(JumlahAngka * Angka(_harga) - Angka(Diskon)) : "";
    }

    private readonly LogistikDokumen _jenis;
    private readonly LogistikSuratPemesananService? _surat;
    private readonly LogistikPermintaanService? _minta;
    private readonly LogistikPengajuanService? _ajuan;
    private readonly FarmasiStokRepository _farmasi;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false);
    private readonly TextBox _nomor = new() { IsReadOnly = true };
    private readonly LookupBox _suplier = new(), _petugas = new();
    private readonly TextBox _teks = Ui.Text(), _ppn = Ui.Text(value: "11"), _meterai = Ui.Text(value: "0");
    private readonly ComboBox _pengajuan = new() { MinWidth = 260 };
    private List<(string No, string Label)> _pengajuanList = [];
    private readonly TextBox _cari = Ui.Text("Cari kode / nama / jenis...");
    private readonly ObservableCollection<Baris> _items = [];
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly TextBlock _total = new() { FontWeight = FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly DataGrid _daftar;
    private readonly TextBox _cariDaftar = Ui.Text("Cari...");
    private readonly PeriodPicker _period = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private string NamaKunci => _jenis switch { LogistikDokumen.SuratPemesanan => "no_pemesanan", LogistikDokumen.Permintaan => "no_permintaan", _ => "no_pengajuan" };

    public LogistikDokumenView(LogistikDokumen jenis, LogistikGudang gudang)
    {
        _jenis = jenis;
        var settings = DatabaseSettings.Load();
        _farmasi = new FarmasiStokRepository(settings);
        switch (jenis)
        {
            case LogistikDokumen.SuratPemesanan: _surat = new(settings, gudang); break;
            case LogistikDokumen.Permintaan: _minta = new(settings, gudang); break;
            default: _ajuan = new(settings, gudang); break;
        }
        _daftar = jenis switch
        {
            LogistikDokumen.SuratPemesanan => Ui.Grid(new Col("no_pemesanan", "No.Pemesanan"), new Col("tanggal", "Tanggal"), new Col("nama_suplier", "Suplier"), new Col("petugas", "Petugas"),
                new Col("subtotal", "Subtotal"), new Col("potongan", "Potongan"), new Col("total", "Total"), new Col("ppn", "PPN"), new Col("meterai", "Meterai"), new Col("tagihan", "Tagihan"), new Col("status", "Status")),
            LogistikDokumen.Permintaan => Ui.Grid(new Col("no_permintaan", "No.Permintaan"), new Col("tanggal", "Tanggal"), new Col("ruang", "Ruangan"), new Col("petugas", "Petugas"),
                new Col("jumlah_barang", "Jml. Barang"), new Col("status", "Status")),
            _ => Ui.Grid(new Col("no_pengajuan", "No.Pengajuan"), new Col("tanggal", "Tanggal"), new Col("petugas", "Petugas"), new Col("keterangan", "Keterangan"),
                new Col("total", "Total"), new Col("status", "Status")),
        };
        _grid.ItemsSource = _items;
        DataGridTextColumn Ro(string h, string path) => new() { Header = h, Binding = new Binding(path), IsReadOnly = true };
        DataGridTextColumn Rw(string h, string path, double w) => new() { Header = h, Binding = new Binding(path) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(w) };
        _grid.Columns.Add(Rw("Jumlah", nameof(Baris.Jumlah), 90));
        _grid.Columns.Add(Ro("Kode", "Item.Kode"));
        _grid.Columns.Add(Ro("Nama Barang", "Item.Nama"));
        _grid.Columns.Add(Ro("Satuan", "Item.Satuan"));
        if (jenis == LogistikDokumen.Permintaan)
        {
            _grid.Columns.Add(Ro("Stok", "Item.Stok"));
            _grid.Columns.Add(Rw("Keterangan", nameof(Baris.Ket), 240));
        }
        else
        {
            _grid.Columns.Add(Rw(jenis == LogistikDokumen.Pengajuan ? "Harga Pengajuan" : "Harga Pesan", nameof(Baris.Harga), 120));
            _grid.Columns.Add(Ro("Subtotal", nameof(Baris.Subtotal)));
            if (jenis == LogistikDokumen.SuratPemesanan)
            {
                _grid.Columns.Add(Rw("Dis %", nameof(Baris.Dis), 70));
                _grid.Columns.Add(Ro("Diskon", nameof(Baris.Diskon)));
                _grid.Columns.Add(Ro("Total", nameof(Baris.Total)));
            }
        }
        _grid.CellEditEnded += (_, _) => UpdateTotal();
        _ppn.TextChanged += (_, _) => UpdateTotal();
        _meterai.TextChanged += (_, _) => UpdateTotal();
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await TampilAsync(); };
        _cariDaftar.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await DaftarAsync(); };

        var top = new StackPanel { Spacing = 6 };
        top.Children.Add(Ui.Bar(Ui.L("No."), _nomor, Ui.L("Tanggal"), _tanggal, Ui.L("Petugas"), _petugas));
        switch (jenis)
        {
            case LogistikDokumen.SuratPemesanan:
                top.Children.Add(Ui.Bar(Ui.L("Suplier"), _suplier, Ui.L("PPN %"), _ppn, Ui.L("Meterai"), _meterai));
                top.Children.Add(Ui.Bar(Ui.L("Pengajuan Disetujui"), _pengajuan, Ui.Btn("Isi dari Pengajuan", async (_, _) => await MuatPengajuanAsync())));
                break;
            case LogistikDokumen.Permintaan:
                _teks.Watermark = "Ruangan peminta (maks. 50 karakter)";
                top.Children.Add(Ui.Bar(Ui.L("Ruangan"), _teks));
                break;
            default:
                _teks.Watermark = "Keterangan pengajuan (maks. 150 karakter)";
                top.Children.Add(Ui.Bar(Ui.L("Keterangan"), _teks));
                break;
        }
        top.Children.Add(Ui.Bar(_cari, Ui.Btn("Cari Barang", async (_, _) => await TampilAsync()), Ui.Btn("Simpan", async (_, _) => await SaveAsync()), _total));
        top.Children.Add(Ui.Hint("Isi Jumlah pada barang yang dimaksud (baris kosong diabaikan)."));
        var input = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        input.Children.Add(top);
        input.Children.Add(_grid);

        var daftar = new DockPanel();
        var aksi = new List<Control> { _cariDaftar, _period, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()) };
        foreach (var s in Statuses) aksi.Add(Ui.Btn(s, async (_, _) => await StatusAsync(s)));
        aksi.Add(Ui.Btn("Hapus", async (_, _) => await HapusAsync()));
        var bar = Ui.Bar(aksi.ToArray());
        DockPanel.SetDock(bar, Dock.Top);
        daftar.Children.Add(bar);
        daftar.Children.Add(_daftar);

        var dapur = gudang == LogistikGudang.Dapur;
        var toko = gudang == LogistikGudang.Toko;
        var judul = jenis switch
        {
            LogistikDokumen.SuratPemesanan => dapur ? "Surat Pemesanan Barang Dapur" : "Surat Pemesanan Barang Non Medis",
            LogistikDokumen.Permintaan => dapur ? "Permintaan Barang Dapur" : "Permintaan Barang Non Medis",
            _ => dapur ? "Pengajuan Barang Dapur" : "Pengajuan Barang Non Medis",
        };
        if (toko) judul = judul.Replace("Non Medis", "Toko");
        if (gudang == LogistikGudang.Medis) judul = judul.Replace("Barang Non Medis", "Obat & BHP");
        Build(judul, new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            jenis switch
            {
                LogistikDokumen.SuratPemesanan => "Surat pesanan ke suplier (belum menambah stok). Tandai Sudah Datang bila barang tiba, lalu catat di menu Penerimaan.",
                LogistikDokumen.Permintaan => "Permintaan barang dari ruangan. Setujui atau tolak di tab Daftar; pengeluaran barangnya dicatat di menu Stok Keluar.",
                _ => "Pengajuan pembelian barang. Setelah Disetujui, bisa dijadikan Surat Pemesanan.",
            });
    }

    private string[] Statuses => _jenis switch
    {
        LogistikDokumen.SuratPemesanan => ["Sudah Datang", "Proses Pesan"],
        LogistikDokumen.Permintaan => ["Disetujui", "Tidak Disetujui"],
        _ => ["Proses Pengajuan", "Disetujui", "Ditolak"],
    };

    private Task<string> NomorAsync() => _jenis switch
    {
        LogistikDokumen.SuratPemesanan => _surat!.NomorBerikutnyaAsync(_tanggal.Value),
        LogistikDokumen.Permintaan => _minta!.NomorBerikutnyaAsync(_tanggal.Value),
        _ => _ajuan!.NomorBerikutnyaAsync(_tanggal.Value),
    };

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            _petugas.SetItems(await _farmasi.PetugasAsync());
            _petugas.Kode = SimrsGramedika.Core.Auth.AppSession.CurrentUser?.UserId ?? "";
            if (_surat is not null)
            {
                _suplier.SetItems(await _surat.SuplierAsync());
                _pengajuanList = await _surat.PengajuanDisetujuiAsync();
                _pengajuan.ItemsSource = _pengajuanList.Select(x => x.Label).ToList();
            }
            _nomor.Text = await NomorAsync() + " (otomatis)";
        });
        await TampilAsync();
        await DaftarAsync();
    }

    private async Task TampilAsync() => await RunAsync(async () =>
    {
        var list = _jenis switch
        {
            LogistikDokumen.SuratPemesanan => await _surat!.BarangAsync(_cari.Text),
            LogistikDokumen.Permintaan => await _minta!.BarangAsync(_cari.Text),
            _ => await _ajuan!.BarangAsync(_cari.Text),
        };
        var terisi = _items.Where(b => b.JumlahAngka > 0).ToList();
        _items.Clear();
        foreach (var b in terisi) _items.Add(b);
        foreach (var b in list.Where(b => terisi.All(t => t.Item.Kode != b.Kode))) _items.Add(new Baris(b));
        UpdateTotal();
        Ui.Info(StatusText, list.Count == 500 ? "500 barang pertama — persempit pencarian." : $"{list.Count} barang");
    });

    private void UpdateTotal()
    {
        switch (_jenis)
        {
            case LogistikDokumen.SuratPemesanan:
                var t = LogistikPengadaanService.Hitung(_items.Select(b => b.Surat), Angka(_ppn.Text ?? ""), Angka(_meterai.Text ?? ""));
                _total.Text = $"Subtotal {Ui.Money(t.Subtotal)} · Potongan {Ui.Money(t.Potongan)} · PPN {Ui.Money(t.Ppn)} · Tagihan {Ui.Money(t.Tagihan)}";
                break;
            case LogistikDokumen.Pengajuan:
                _total.Text = "Total pengajuan " + Ui.Money(LogistikPengajuanService.Total(_items.Select(b => b.Ajuan)));
                break;
            default:
                _total.Text = $"{_items.Count(b => b.JumlahAngka > 0)} barang diminta";
                break;
        }
    }

    private async Task MuatPengajuanAsync()
    {
        if (_pengajuan.SelectedIndex < 0 || _pengajuan.SelectedIndex >= _pengajuanList.Count) { Ui.Err(StatusText, "Pilih pengajuan dulu."); return; }
        var no = _pengajuanList[_pengajuan.SelectedIndex].No;
        await RunAsync(async () =>
        {
            var baris = await _surat!.BacaPengajuanAsync(no);
            _items.Clear();
            foreach (var l in baris) _items.Add(new Baris(l.Item) { Jumlah = Fmt(l.Jumlah), Harga = Fmt(l.Harga) });
            await TampilAsync();
            Ui.Info(StatusText, $"Pengajuan {no}: {baris.Count} barang dimuat.");
        });
    }

    private async Task SaveAsync()
    {
        if (_petugas.Kode.Length == 0) { Ui.Err(StatusText, "Petugas wajib dipilih."); return; }
        if (_jenis == LogistikDokumen.SuratPemesanan && _suplier.Kode.Length == 0) { Ui.Err(StatusText, "Suplier wajib dipilih."); return; }
        if (_jenis != LogistikDokumen.SuratPemesanan && (_teks.Text ?? "").Trim().Length == 0)
        { Ui.Err(StatusText, _jenis == LogistikDokumen.Permintaan ? "Ruangan wajib diisi." : "Keterangan wajib diisi."); return; }
        var salah = _items.FirstOrDefault(b => b.Jumlah.Trim().Length > 0 && b.JumlahAngka < 0);
        if (salah is not null) { Ui.Err(StatusText, $"Jumlah {salah.Item.Nama} tidak valid."); return; }
        var n = _items.Count(b => b.JumlahAngka > 0);
        if (n == 0) { Ui.Err(StatusText, "Belum ada barang yang diisi."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Simpan dokumen dengan {n} barang?")) return;
        await RunAsync(async () =>
        {
            var pakai = _items.Where(b => b.JumlahAngka > 0).ToList();
            string no;
            switch (_jenis)
            {
                case LogistikDokumen.SuratPemesanan:
                    no = await _surat!.SimpanAsync(new LogistikSuratHeader(_suplier.Kode, _petugas.Kode, _tanggal.Value, Angka(_ppn.Text ?? ""), Angka(_meterai.Text ?? "")), pakai.Select(b => b.Surat).ToList());
                    _meterai.Text = "0";
                    break;
                case LogistikDokumen.Permintaan:
                    no = await _minta!.SimpanAsync(_tanggal.Value, _teks.Text!, _petugas.Kode, pakai.Select(b => b.Minta).ToList());
                    break;
                default:
                    no = await _ajuan!.SimpanAsync(_tanggal.Value, _petugas.Kode, _teks.Text!, pakai.Select(b => b.Ajuan).ToList());
                    break;
            }
            _items.Clear();
            await TampilAsync();
            await DaftarAsync();
            _nomor.Text = await NomorAsync() + " (otomatis)";
            Ui.Ok(StatusText, $"{no} tersimpan.");
        });
    }

    private string? Terpilih => ((_daftar.SelectedItem as GridRow)?.Tag as Row)?.S(NamaKunci) is { Length: > 0 } s ? s : null;

    private async Task StatusAsync(string status)
    {
        if (Terpilih is not { } no) { Ui.Err(StatusText, "Pilih dokumen di daftar dulu."); return; }
        await RunAsync(async () =>
        {
            switch (_jenis)
            {
                case LogistikDokumen.SuratPemesanan: await _surat!.UbahStatusAsync(no, status); break;
                case LogistikDokumen.Permintaan: await _minta!.UbahStatusAsync(no, status); break;
                default: await _ajuan!.UbahStatusAsync(no, status); break;
            }
            await DaftarAsync();
            if (_surat is not null) { _pengajuanList = await _surat.PengajuanDisetujuiAsync(); _pengajuan.ItemsSource = _pengajuanList.Select(x => x.Label).ToList(); }
            Ui.Ok(StatusText, $"{no}: status {status}.");
        });
    }

    private async Task HapusAsync()
    {
        if (Terpilih is not { } no) { Ui.Err(StatusText, "Pilih dokumen di daftar dulu."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Hapus", $"Hapus {no} beserta rinciannya?")) return;
        await RunAsync(async () =>
        {
            switch (_jenis)
            {
                case LogistikDokumen.SuratPemesanan: await _surat!.HapusAsync(no); break;
                case LogistikDokumen.Permintaan: await _minta!.HapusAsync(no); break;
                default: await _ajuan!.HapusAsync(no); break;
            }
            await DaftarAsync();
            Ui.Ok(StatusText, $"{no} dihapus.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
    {
        var rows = _jenis switch
        {
            LogistikDokumen.SuratPemesanan => await _surat!.DaftarAsync(_period.From, _period.To, _cariDaftar.Text),
            LogistikDokumen.Permintaan => await _minta!.DaftarAsync(_period.From, _period.To, _cariDaftar.Text),
            _ => await _ajuan!.DaftarAsync(_period.From, _period.To, _cariDaftar.Text),
        };
        Ui.Fill(_daftar, rows);
    });
}
