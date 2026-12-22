using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.Data.Utd;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Utd;

/// <summary>Penyerahan Darah: pilih kantong dan BHP, simpan; daftar dengan verifikasi bayar dan batal.</summary>
public sealed class UtdPenyerahanView : PageView
{
    private readonly UtdPenyerahanService _svc;
    private readonly UtdService _utd;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false);
    private readonly ComboBox _dinas = Ui.Choice(["Pagi", "Siang", "Sore", "Malam"]), _akunBayar = new() { MinWidth = 200 };
    private readonly LookupBox _cross = new(), _pj = new();
    private readonly TextBox _pengambil = Ui.Text("Nama pengambil"), _alamat = Ui.Text("Alamat pengambil"), _keterangan = Ui.Text("Keterangan"),
        _ppn = Ui.Text("PPN %"), _cari = Ui.Text("Cari...");
    private readonly TextBlock _total = new() { FontWeight = Avalonia.Media.FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly BhpGrid _medis = new(), _penunjang = new();
    private readonly DataGrid _kantong = Ui.Grid(new("no_kantong", "No. Kantong"), new("komponen", "Komponen"), new("golongan", "Gol."),
        new("tanggal_kadaluarsa", "Kadaluarsa"), new("harga", "Harga"));
    private readonly DataGrid _daftar = Ui.Grid(new("no_penyerahan", "No. Penyerahan"), new("tanggal", "Tanggal"), new("pengambil_darah", "Pengambil"),
        new("petugas", "Petugas Cross"), new("kantong", "Kantong"), new("total", "Total"), new("besarppn", "PPN"), new("status", "Status"), new("keterangan", "Keterangan"));
    private readonly PeriodPicker _periode = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));

    public UtdPenyerahanView(AuthenticatedUser user)
    {
        var settings = DatabaseSettings.Load();
        _svc = new UtdPenyerahanService(settings, user);
        _utd = new UtdService(settings, user);
        _kantong.SelectionMode = DataGridSelectionMode.Extended;
        _kantong.SelectionChanged += (_, _) => Hitung();
        _ppn.TextChanged += (_, _) => Hitung();
        _cari.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await DaftarAsync(); };

        var form = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("Tanggal"), _tanggal, Ui.L("Dinas"), _dinas, Ui.L("Cross match"), _cross, Ui.L("P.J."), _pj),
                Ui.Bar(Ui.L("Pengambil"), _pengambil, Ui.L("Alamat"), _alamat, Ui.L("Keterangan"), _keterangan),
                Ui.Bar(Ui.L("Akun bayar"), _akunBayar, Ui.L("PPN %"), _ppn, Ui.Btn("Simpan", async (_, _) => await SimpanAsync()), _total),
            },
        };
        var bhp = new TabControl { Height = 200, Items = { new TabItem { Header = "BHP Medis", Content = _medis.Grid }, new TabItem { Header = "BHP Non Medis", Content = _penunjang.Grid } } };
        var input = new DockPanel();
        DockPanel.SetDock(form, Dock.Top);
        DockPanel.SetDock(bhp, Dock.Bottom);
        input.Children.Add(form);
        input.Children.Add(bhp);
        input.Children.Add(_kantong);

        var daftar = new DockPanel();
        var bar = Ui.Bar(_cari, _periode, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()),
            Ui.Btn("Verifikasi Bayar", async (_, _) => await AksiAsync("Verifikasi pembayaran", _svc.VerifikasiAsync)),
            Ui.Btn("Batalkan Terpilih", async (_, _) => await AksiAsync("Batalkan", _svc.BatalAsync)));
        DockPanel.SetDock(bar, Dock.Top);
        daftar.Children.Add(bar);
        daftar.Children.Add(_daftar);

        Build("Penyerahan Darah", new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            "Pilih kantong (Ctrl+klik untuk lebih dari satu). Kantong kadaluarsa dan donor yang dicekal tidak ditampilkan.");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            var r = await _svc.ReferensiAsync();
            _cross.SetItems(r.Petugas);
            _pj.SetItems(r.Petugas);
            _cross.Kode = AppSession.CurrentUser?.UserId ?? "";
            _akunBayar.ItemsSource = r.AkunBayar;
            if (_akunBayar.ItemCount > 0) _akunBayar.SelectedIndex = 0;
            await StokAsync();
        });
        await DaftarAsync();
    }

    private async Task StokAsync()
    {
        Ui.Fill(_kantong, await _svc.KantongAsync(_tanggal.Value));
        _medis.Isi(await _utd.StokBhpAsync(true));
        _penunjang.Isi(await _utd.StokBhpAsync(false));
        Hitung();
    }

    private List<Row> Terpilih() => _kantong.SelectedItems.OfType<Row>().ToList();

    private double Persen() => double.TryParse((_ppn.Text ?? "").Replace(',', '.'), System.Globalization.NumberStyles.Float,
        System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;

    private void Hitung()
    {
        var total = Terpilih().Sum(r => r.D("harga"));
        _total.Text = $"{Terpilih().Count} kantong · tagihan {Ui.Money(total * (1 + Persen() / 100))}";
    }

    private async Task SimpanAsync()
    {
        var kantong = Terpilih().Select(r => r.S("no_kantong")).ToList();
        if (kantong.Count == 0) { Ui.Err(StatusText, "Pilih kantong darah."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Serahkan", $"Serahkan {kantong.Count} kantong kepada {_pengambil.Text}?")) return;
        await RunAsync(async () =>
        {
            var no = await _svc.SimpanAsync(new UtdPenyerahan(_tanggal.Value, _dinas.SelectedItem as string ?? "", _cross.Kode, _pj.Kode, _keterangan.Text ?? "",
                _akunBayar.SelectedItem as string ?? "", _pengambil.Text ?? "", _alamat.Text ?? "", Persen(), kantong, _medis.Terisi(), _penunjang.Terisi()));
            _pengambil.Text = _alamat.Text = _keterangan.Text = _ppn.Text = "";
            await StokAsync(); await DaftarAsync();
            Ui.Ok(StatusText, $"{no} tersimpan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () => Ui.Fill(_daftar, await _svc.DaftarAsync(_periode.From, _periode.To, _cari.Text)));

    private async Task AksiAsync(string nama, Func<string, Task> aksi)
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih penyerahan pada daftar."); return; }
        var no = r.S("no_penyerahan");
        if (!await Dialogs.ConfirmAsync(this, nama, $"{nama} {no}?")) return;
        await RunAsync(async () => { await aksi(no); await StokAsync(); await DaftarAsync(); Ui.Ok(StatusText, $"{no}: selesai."); });
    }
}
