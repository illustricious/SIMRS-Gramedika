using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.Data.Utd;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Utd;

/// <summary>Donor Darah, Pencekalan Darah, dan Pemisahan Komponen dalam satu layar (tiga tab).</summary>
public sealed class UtdDonorView : PageView
{
    private static readonly string[] Dinas = ["Pagi", "Siang", "Sore", "Malam"], Uji = ["Negatif", "Positif"];

    private readonly UtdService _svc;
    private readonly int _tabAwal;
    private readonly TabControl _tab = new();

    private readonly LookupBox _pendonor = new(), _aftap = new(), _saring = new(), _petugasCekal = new(), _petugasPisah = new();
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false), _tglCekal = new(DateTime.Today, withTime: false), _tglPisah = new(DateTime.Today, withTime: false);
    private readonly ComboBox _dinas = Ui.Choice(Dinas), _jenisBag = Ui.Choice(["SB", "DB", "TB", "QB"]), _jenisDonor = Ui.Choice(["DB", "DP", "DS"]),
        _tempat = Ui.Choice(["Dalam Gedung", "Luar Gedung"]), _hbsag = Ui.Choice(Uji), _hcv = Ui.Choice(Uji), _hiv = Ui.Choice(Uji), _sifilis = Ui.Choice(Uji),
        _malaria = Ui.Choice(Uji), _dinasCekal = Ui.Choice(Dinas), _dinasPisah = Ui.Choice(Dinas);
    private readonly TextBox _tensi = Ui.Text("120/80"), _noBag = Ui.Text("No. bag"), _ketCekal = Ui.Text("Keterangan"), _cari = Ui.Text("Cari...");
    private readonly TextBlock _mode = new() { VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly BhpGrid _medis = new(), _penunjang = new(), _medisPisah = new(), _penunjangPisah = new();
    private readonly ListBox _komponen = new() { SelectionMode = SelectionMode.Multiple | SelectionMode.Toggle, MinWidth = 220 };
    private List<Row> _daftarKomponen = [];
    private readonly PeriodPicker _periode = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private readonly DataGrid _donor = Ui.Grid(new("no_donor", "No. Donor"), new("tanggal", "Tanggal"), new("pendonor", "Pendonor"), new("golongan", "Gol."),
        new("tensi", "Tensi"), new("jenis_bag", "Bag"), new("hbsag", "HBsAg"), new("hcv", "HCV"), new("hiv", "HIV"), new("spilis", "Sifilis"),
        new("malaria", "Malaria"), new("status", "Status"), new("dipisah", "Dipisah"));
    private readonly DataGrid _cekal = Ui.Grid(new("no_donor", "No. Donor"), new("tanggal", "Tanggal"), new("dinas", "Dinas"), new("pendonor", "Pendonor"),
        new("petugas", "Petugas"), new("keterangan", "Keterangan"));
    private readonly DataGrid _pisah = Ui.Grid(new("no_donor", "No. Donor"), new("tanggal", "Tanggal"), new("dinas", "Dinas"), new("petugas", "Petugas"),
        new("kantong", "Kantong (status)"));
    private string? _ubah;

    public UtdDonorView(AuthenticatedUser user, int tab)
    {
        _svc = new UtdService(DatabaseSettings.Load(), user);
        _tabAwal = tab;
        _cari.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await DaftarAsync(); };

        var form = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("Pendonor"), _pendonor, Ui.L("Tanggal"), _tanggal, Ui.L("Dinas"), _dinas, Ui.L("Tensi"), _tensi),
                Ui.Bar(Ui.L("No. bag"), _noBag, Ui.L("Jenis bag"), _jenisBag, Ui.L("Jenis donor"), _jenisDonor, Ui.L("Tempat"), _tempat),
                Ui.Bar(Ui.L("HBsAg"), _hbsag, Ui.L("HCV"), _hcv, Ui.L("HIV"), _hiv, Ui.L("Sifilis"), _sifilis, Ui.L("Malaria"), _malaria),
                Ui.Bar(Ui.L("Petugas aftap"), _aftap, Ui.L("Petugas uji saring"), _saring),
                Ui.Bar(Ui.Btn("Simpan", async (_, _) => await SimpanAsync()), Ui.Btn("Baru", async (_, _) => await RunAsync(BaruAsync)),
                    Ui.Btn("Ubah Terpilih", async (_, _) => await UbahAsync()), Ui.Btn("Hapus Terpilih", async (_, _) => await HapusAsync()), _mode),
            },
        };
        var bhp = new TabControl { Height = 190, Items = { new TabItem { Header = "BHP Medis", Content = _medis.Grid }, new TabItem { Header = "BHP Non Medis", Content = _penunjang.Grid } } };
        var donor = Susun(_donor, form, bhp);

        var cekalForm = Ui.Bar(Ui.L("Tanggal"), _tglCekal, Ui.L("Dinas"), _dinasCekal, Ui.L("Petugas"), _petugasCekal, Ui.L("Keterangan"), _ketCekal,
            Ui.Btn("Cekal Donor Terpilih", async (_, _) => await CekalAsync()), Ui.Btn("Batalkan Cekal", async (_, _) => await CekalHapusAsync()));
        var cekal = Susun(_cekal, cekalForm);

        var pisahForm = Ui.Bar(Ui.L("Tanggal"), _tglPisah, Ui.L("Dinas"), _dinasPisah, Ui.L("Petugas"), _petugasPisah,
            Ui.Btn("Pisahkan Donor Terpilih", async (_, _) => await PisahAsync()), Ui.Btn("Hapus Pemisahan", async (_, _) => await PisahHapusAsync()));
        var pilih = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Height = 190 };
        var bhpPisah = new TabControl { Items = { new TabItem { Header = "BHP Medis", Content = _medisPisah.Grid }, new TabItem { Header = "BHP Non Medis", Content = _penunjangPisah.Grid } } };
        Grid.SetColumn(bhpPisah, 1);
        pilih.Children.Add(_komponen);
        pilih.Children.Add(bhpPisah);
        var pisah = Susun(_pisah, pisahForm, pilih);

        _tab.Items.Add(new TabItem { Header = "Donor", Content = donor });
        _tab.Items.Add(new TabItem { Header = "Pencekalan", Content = cekal });
        _tab.Items.Add(new TabItem { Header = "Pemisahan Komponen", Content = pisah });
        _tab.SelectedIndex = tab;

        var root = new DockPanel();
        var bar = Ui.Bar(_cari, _periode, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()));
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(bar);
        root.Children.Add(_tab);
        Build(tab switch { 1 => "Pencekalan Darah", 2 => "Pemisahan Darah", _ => "Donor Darah" }, root,
            "Pencekalan dan pemisahan memakai baris donor yang dipilih di tab Donor. Komponen yang dipilih menjadi kantong di Stok Darah.");
    }

    private static DockPanel Susun(Control isi, params Control[] atas)
    {
        var p = new DockPanel();
        foreach (var c in atas) { DockPanel.SetDock(c, Dock.Top); p.Children.Add(c); }
        p.Children.Add(isi);
        return p;
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            var r = await _svc.ReferensiAsync();
            _pendonor.SetItems(r.Pendonor);
            foreach (var box in new[] { _aftap, _saring, _petugasCekal, _petugasPisah })
            {
                box.SetItems(r.Petugas);
                box.Kode = AppSession.CurrentUser?.UserId ?? "";
            }
            _daftarKomponen = await _svc.KomponenAsync();
            _komponen.ItemsSource = _daftarKomponen.Select(k => $"{k.S("kode")} - {k.S("nama")}").ToList();
            await BaruAsync();
            await StokPisahAsync();
        });
        await DaftarAsync();
    }

    private async Task StokPisahAsync()
    {
        _medisPisah.Isi(await _svc.StokBhpAsync(true));
        _penunjangPisah.Isi(await _svc.StokBhpAsync(false));
    }

    private async Task BaruAsync()
    {
        _ubah = null;
        _mode.Text = "Donasi baru";
        _pendonor.Kode = "";
        _tensi.Text = _noBag.Text = "";
        foreach (var c in new[] { _hbsag, _hcv, _hiv, _sifilis, _malaria }) c.SelectedIndex = 0;
        _medis.Isi(await _svc.StokBhpAsync(true));
        _penunjang.Isi(await _svc.StokBhpAsync(false));
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
    {
        Ui.Fill(_donor, await _svc.DonorAsync(_periode.From, _periode.To, _cari.Text));
        Ui.Fill(_cekal, await _svc.CekalAsync(_periode.From, _periode.To, _cari.Text));
        Ui.Fill(_pisah, await _svc.PemisahanAsync(_periode.From, _periode.To, _cari.Text));
    });

    private static string Isi(ComboBox c) => c.SelectedItem as string ?? "";

    private async Task SimpanAsync() => await RunAsync(async () =>
    {
        var d = new UtdDonorData(_pendonor.Kode, _tanggal.Value, Isi(_dinas), _tensi.Text ?? "", int.TryParse(_noBag.Text, out var bag) ? bag : 0,
            Isi(_jenisBag), Isi(_jenisDonor), Isi(_tempat), _aftap.Kode, Isi(_hbsag), Isi(_hcv), Isi(_hiv), Isi(_sifilis), Isi(_malaria), _saring.Kode);
        var no = await _svc.SimpanDonorAsync(_ubah, d, _medis.Terisi(), _penunjang.Terisi());
        await BaruAsync(); await StokPisahAsync(); await DaftarAsync();
        Ui.Ok(StatusText, d.Reaktif ? $"{no} tersimpan. Uji saring REAKTIF: catat di Pencekalan Darah." : $"{no} tersimpan.");
    });

    private async Task UbahAsync()
    {
        if (Ui.Selected<Row>(_donor) is not { } r) { Ui.Err(StatusText, "Pilih donor pada daftar."); return; }
        await RunAsync(async () =>
        {
            var no = r.S("no_donor");
            await BaruAsync();
            _ubah = no;
            _mode.Text = "Mengubah " + no;
            _pendonor.Kode = r.S("no_pendonor");
            _tanggal.Value = r.Dt("tanggal") ?? DateTime.Today;
            _tensi.Text = r.S("tensi");
            _noBag.Text = r.S("no_bag");
            foreach (var (c, k) in new[] { (_dinas, "dinas"), (_jenisBag, "jenis_bag"), (_jenisDonor, "jenis_donor"), (_tempat, "tempat_aftap"),
                         (_hbsag, "hbsag"), (_hcv, "hcv"), (_hiv, "hiv"), (_sifilis, "spilis"), (_malaria, "malaria") })
                c.SelectedItem = r.S(k);
            _aftap.Kode = r.S("petugas_aftap");
            _saring.Kode = r.S("petugas_u_saring");
            // Stok yang sudah terpakai donasi ini ikut bisa dipakai lagi saat disimpan.
            _medis.Isi(await _svc.StokBhpAsync(true), await _svc.BhpDonorAsync(no, true));
            _penunjang.Isi(await _svc.StokBhpAsync(false), await _svc.BhpDonorAsync(no, false));
        });
    }

    private async Task HapusAsync()
    {
        if (Ui.Selected<Row>(_donor) is not { } r) { Ui.Err(StatusText, "Pilih donor pada daftar."); return; }
        var no = r.S("no_donor");
        if (!await Dialogs.ConfirmAsync(this, "Hapus", $"Hapus donor {no}? Stok BHP dikembalikan.")) return;
        await RunAsync(async () => { await _svc.HapusDonorAsync(no); await BaruAsync(); await DaftarAsync(); Ui.Ok(StatusText, $"{no} dihapus."); });
    }

    private async Task CekalAsync()
    {
        if (Ui.Selected<Row>(_donor) is not { } r) { Ui.Err(StatusText, "Pilih donor di tab Donor dulu."); return; }
        var no = r.S("no_donor");
        if (!await Dialogs.ConfirmAsync(this, "Cekal", $"Cekal donor {no} ({r.S("pendonor")})?")) return;
        await RunAsync(async () =>
        {
            var sisa = await _svc.CekalSimpanAsync(no, _tglCekal.Value, Isi(_dinasCekal), _petugasCekal.Kode, _ketCekal.Text ?? "");
            _ketCekal.Text = "";
            await DaftarAsync();
            if (sisa > 0) Ui.Err(StatusText, $"{no} dicekal. MASIH ADA {sisa} kantong di stok: ubah statusnya di Stok Darah menjadi Dimusnahkan.");
            else Ui.Ok(StatusText, $"{no} dicekal.");
        });
    }

    private async Task CekalHapusAsync()
    {
        if (Ui.Selected<Row>(_cekal) is not { } r) { Ui.Err(StatusText, "Pilih data pencekalan."); return; }
        var no = r.S("no_donor");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Cekal", $"Batalkan pencekalan {no}? Status donor kembali Aman.")) return;
        await RunAsync(async () => { await _svc.CekalHapusAsync(no); await DaftarAsync(); Ui.Ok(StatusText, $"Cekal {no} dibatalkan."); });
    }

    private async Task PisahAsync()
    {
        if (Ui.Selected<Row>(_donor) is not { } r) { Ui.Err(StatusText, "Pilih donor di tab Donor dulu."); return; }
        var no = r.S("no_donor");
        var kode = (_komponen.Selection.SelectedIndexes).Select(i => _daftarKomponen[i].S("kode")).ToList();
        if (!await Dialogs.ConfirmAsync(this, "Pisahkan", $"Pisahkan donor {no} menjadi {kode.Count} komponen?")) return;
        await RunAsync(async () =>
        {
            await _svc.PisahAsync(no, _tglPisah.Value, Isi(_dinasPisah), _petugasPisah.Kode, kode, _medisPisah.Terisi(), _penunjangPisah.Terisi());
            _komponen.Selection.Clear();
            await StokPisahAsync(); await DaftarAsync();
            Ui.Ok(StatusText, $"{no} dipisah menjadi {kode.Count} kantong.");
        });
    }

    private async Task PisahHapusAsync()
    {
        if (Ui.Selected<Row>(_pisah) is not { } r) { Ui.Err(StatusText, "Pilih data pemisahan."); return; }
        var no = r.S("no_donor");
        if (!await Dialogs.ConfirmAsync(this, "Hapus", $"Hapus pemisahan {no} beserta kantongnya?")) return;
        await RunAsync(async () => { await _svc.PisahHapusAsync(no); await StokPisahAsync(); await DaftarAsync(); Ui.Ok(StatusText, $"Pemisahan {no} dihapus."); });
    }
}
