using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Keuangan;

/// <summary>Piutang Peminjaman Uang: input pinjaman, pelunasan (satu/banyak nota), dan daftar pembayaran.</summary>
public sealed class PiutangUangView : PageView
{
    private static double Angka(string? s) => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;

    public sealed class Baris(Row asal) : INotifyPropertyChanged
    {
        private string _bayar = "";
        public event PropertyChangedEventHandler? PropertyChanged;
        public string Nota => asal.S("nota_piutang");
        public string Tanggal => asal.Dt("tgl_piutang")?.ToString("dd-MM-yyyy") ?? "";
        public string Tempo => asal.Dt("tgltempo")?.ToString("dd-MM-yyyy") ?? "";
        public string Peminjam => asal.S("nama_peminjam");
        public string Keterangan => asal.S("keterangan");
        public double Nominal => asal.D("nominal");
        public double Sisa => asal.D("sisapiutang");
        public string Bayar { get => _bayar; set { _bayar = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Bayar))); } }
    }

    private readonly PiutangUangService _svc;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false), _tempo = new(DateTime.Today.AddDays(30), withTime: false),
        _tglBayar = new(DateTime.Today, withTime: false);
    private readonly TextBox _nomor = new() { IsReadOnly = true };
    private readonly LookupBox _petugas = new(), _peminjam = new();
    private readonly ComboBox _akun = new() { MinWidth = 220 }, _akunBayar = new() { MinWidth = 220 };
    private readonly TextBox _nominal = Ui.Text("Nominal"), _keterangan = Ui.Text("Keterangan"), _ketBayar = Ui.Text("Keterangan pembayaran"),
        _cari = Ui.Text("Cari..."), _cariBelum = Ui.Text("Cari nota / peminjam..."), _cariBayar = Ui.Text("Cari...");
    private readonly PeriodPicker _periode = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day)), _periodeBayar = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private readonly DataGrid _daftar = Ui.Grid(new("nota_piutang", "Nota"), new("tgl_piutang", "Tanggal"), new("tgltempo", "Jatuh Tempo"), new("nama_peminjam", "Peminjam"),
        new("petugas", "Petugas"), new("nominal", "Nominal"), new("sisapiutang", "Sisa"), new("status", "Status"), new("nama_bayar", "Akun Bayar"), new("keterangan", "Keterangan"));
    private readonly DataGrid _bayar = Ui.Grid(new("tgl_bayar", "Tgl. Bayar"), new("nota_piutang", "Nota"), new("nama_peminjam", "Peminjam"), new("besar_cicilan", "Cicilan"),
        new("nama_bayar", "Akun Bayar"), new("kd_rek", "Rekening"), new("keterangan", "Keterangan"));
    private readonly ObservableCollection<Baris> _items = [];
    private readonly DataGrid _belum = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false,
    };
    private readonly TextBlock _total = new() { FontWeight = Avalonia.Media.FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };

    public PiutangUangView(AuthenticatedUser user, int tab = 0)
    {
        _svc = new PiutangUangService(DatabaseSettings.Load(), user);

        _belum.ItemsSource = _items;
        DataGridTextColumn Ro(string h, string path) => new() { Header = h, Binding = new Binding(path), IsReadOnly = true };
        foreach (var (h, p) in new[] { ("Nota", "Nota"), ("Tanggal", "Tanggal"), ("Jatuh Tempo", "Tempo"), ("Peminjam", "Peminjam"), ("Keterangan", "Keterangan"), ("Nominal", "Nominal"), ("Sisa", "Sisa") })
            _belum.Columns.Add(Ro(h, p));
        _belum.Columns.Add(new DataGridTextColumn { Header = "Bayar", Binding = new Binding(nameof(Baris.Bayar)) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(120) });
        _belum.CellEditEnded += (_, _) => Hitung();

        _cari.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await DaftarAsync(); };
        _cariBelum.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await BelumAsync(); };
        _cariBayar.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await DaftarBayarAsync(); };

        var pinjam = Atas(_daftar,
            Ui.Bar(Ui.L("Nomor"), _nomor, Ui.L("Tanggal"), _tanggal, Ui.L("Jatuh tempo"), _tempo),
            Ui.Bar(Ui.L("Petugas"), _petugas, Ui.L("Peminjam"), _peminjam),
            Ui.Bar(Ui.L("Akun bayar"), _akun, Ui.L("Nominal"), _nominal, Ui.L("Keterangan"), _keterangan, Ui.Btn("Simpan", async (_, _) => await SimpanAsync())),
            Ui.Bar(_cari, _periode, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()), Ui.Btn("Hapus Terpilih", async (_, _) => await HapusAsync())));
        var belum = Atas(_belum,
            Ui.Bar(_cariBelum, Ui.Btn("Tampilkan", async (_, _) => await BelumAsync())),
            Ui.Bar(Ui.L("Tgl. bayar"), _tglBayar, Ui.L("Akun bayar"), _akunBayar, Ui.L("Keterangan"), _ketBayar),
            Ui.Bar(Ui.Btn("Isi Bayar = Sisa (terpilih)", (_, _) => { if (_belum.SelectedItem is Baris b) b.Bayar = b.Sisa.ToString("0.####", CultureInfo.InvariantCulture); Hitung(); }),
                Ui.Btn("Simpan Pembayaran", async (_, _) => await BayarAsync()), _total));
        var bayar = Atas(_bayar, Ui.Bar(_cariBayar, _periodeBayar, Ui.Btn("Tampilkan", async (_, _) => await DaftarBayarAsync()),
            Ui.Btn("Batalkan Terpilih", async (_, _) => await BatalBayarAsync())));

        Build("Piutang Peminjaman Uang", new TabControl
        {
            SelectedIndex = tab,
            Items =
            {
                new TabItem { Header = "Pinjaman", Content = pinjam, IsEnabled = _svc.BolehPinjam },
                new TabItem { Header = "Belum Lunas", Content = belum },
                new TabItem { Header = "Pembayaran", Content = bayar, IsEnabled = _svc.BolehBayar },
            },
        }, "Pinjaman: debet rekening peminjam, kredit akun bayar. Pembayaran membalik arahnya. Banyak nota bisa dibayar sekaligus di tab Belum Lunas.");
    }

    private static DockPanel Atas(Control isi, params Control[] bar)
    {
        var panel = new StackPanel { Spacing = 6 };
        foreach (var b in bar) panel.Children.Add(b);
        var root = new DockPanel();
        DockPanel.SetDock(panel, Dock.Top);
        root.Children.Add(panel);
        root.Children.Add(isi);
        return root;
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            var r = await _svc.ReferensiAsync();
            _petugas.SetItems(r.Petugas);
            _peminjam.SetItems(r.Peminjam);
            _akun.ItemsSource = r.AkunBayar;
            _akunBayar.ItemsSource = r.AkunBayar.ToList();
            if (_akun.ItemCount > 0) { _akun.SelectedIndex = 0; _akunBayar.SelectedIndex = 0; }
            _petugas.Kode = AppSession.CurrentUser?.UserId ?? "";
        });
        if (_svc.BolehPinjam) { await NomorAsync(); await DaftarAsync(); }
        await BelumAsync();
        if (_svc.BolehBayar) await DaftarBayarAsync();
    }

    private async Task NomorAsync()
    {
        if (_svc.BolehPinjam) await RunAsync(async () => _nomor.Text = await _svc.NomorBerikutnyaAsync(_tanggal.Value) + " (otomatis)");
    }

    private async Task SimpanAsync()
    {
        var nominal = Angka(_nominal.Text);
        if (nominal <= 0) { Ui.Err(StatusText, "Nominal tidak valid."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Simpan pinjaman {Ui.Money(nominal)} untuk {_peminjam.Nama}?")) return;
        await RunAsync(async () =>
        {
            var no = await _svc.SimpanAsync(_tanggal.Value, _tempo.Value, _petugas.Kode, _peminjam.Kode, _akun.SelectedItem as string ?? "", nominal, _keterangan.Text ?? "");
            _nominal.Text = _keterangan.Text = "";
            await NomorAsync(); await DaftarAsync(); await BelumAsync();
            Ui.Ok(StatusText, $"{no} tersimpan.");
        });
    }

    private async Task HapusAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih baris pada daftar."); return; }
        var no = r.S("nota_piutang");
        if (!await Dialogs.ConfirmAsync(this, "Hapus", $"Hapus pinjaman {no}? Jurnalnya dibalik.")) return;
        await RunAsync(async () => { await _svc.HapusAsync(no); await DaftarAsync(); await BelumAsync(); await NomorAsync(); Ui.Ok(StatusText, $"{no} dihapus."); });
    }

    private async Task BayarAsync()
    {
        if (!_svc.BolehBayar) { Ui.Err(StatusText, $"Akun tidak memiliki hak {PiutangUangService.IzinBayar}."); return; }
        if (_akunBayar.SelectedItem is not string akun) { Ui.Err(StatusText, "Pilih akun bayar."); return; }
        var baris = _items.Where(b => b.Bayar.Trim().Length > 0).Select(b => new BayarPinjamanBaris(b.Nota, Angka(b.Bayar))).ToList();
        if (baris.Count == 0) { Ui.Err(StatusText, "Isi kolom Bayar dulu."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan Pembayaran", $"Bayar {baris.Count} nota senilai {Ui.Money(baris.Sum(b => b.Jumlah))}?")) return;
        await RunAsync(async () =>
        {
            var n = await _svc.BayarAsync(_tglBayar.Value, akun, _ketBayar.Text ?? "", baris);
            _ketBayar.Text = "";
            await BelumAsync(); await DaftarBayarAsync();
            if (_svc.BolehPinjam) await DaftarAsync();
            Ui.Ok(StatusText, $"{n} nota dibayar.");
        });
    }

    private async Task BatalBayarAsync()
    {
        if (Ui.Selected<Row>(_bayar) is not { } r || r.Dt("tgl_bayar") is not { } tgl) { Ui.Err(StatusText, "Pilih baris pembayaran."); return; }
        var no = r.S("nota_piutang");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan", $"Batalkan pembayaran {no} tanggal {tgl:dd-MM-yyyy}? Sisa piutang dikembalikan dan jurnal dibalik.")) return;
        await RunAsync(async () =>
        {
            await _svc.BatalBayarAsync(tgl, no, r.S("kd_rek"), r.S("nama_bayar"));
            await DaftarBayarAsync(); await BelumAsync();
            if (_svc.BolehPinjam) await DaftarAsync();
            Ui.Ok(StatusText, $"Pembayaran {no} dibatalkan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () => Ui.Fill(_daftar, await _svc.DaftarAsync(_periode.From, _periode.To, _cari.Text)));

    private async Task DaftarBayarAsync() => await RunAsync(async () => Ui.Fill(_bayar, await _svc.DaftarBayarAsync(_periodeBayar.From, _periodeBayar.To, _cariBayar.Text)));

    private async Task BelumAsync() => await RunAsync(async () =>
    {
        _items.Clear();
        foreach (var r in await _svc.BelumLunasAsync(_cariBelum.Text)) _items.Add(new Baris(r));
        Hitung();
    });

    private void Hitung() => _total.Text = $"Sisa {Ui.Money(_items.Sum(b => b.Sisa))} · akan dibayar {Ui.Money(_items.Sum(b => Angka(b.Bayar)))}";
}
