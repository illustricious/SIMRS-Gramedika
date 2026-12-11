using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Keuangan;

/// <summary>Menu K, Validasi Titip Faktur/Tagihan: bayar faktur dalam tagihan lalu tutup tagihannya.</summary>
public sealed class ValidasiTagihanView : PageView
{
    private readonly ValidasiTagihanJenis _jenis;
    private readonly ValidasiTagihanRepository _repo = new(DatabaseSettings.Load());
    private readonly TextBox _cari = Ui.Text("Cari tagihan", 50);
    private readonly DataGrid _tagihan = Ui.Grid(
        new("no_tagihan", "No. Tagihan"), new("tanggal", "Tanggal"), new("petugas", "Petugas"), new("keterangan", "Keterangan"),
        new("jumlah_faktur", "Faktur"), new("tagihan", "Total Tagihan", Money: true));
    private readonly DataGrid _faktur = Ui.Grid(
        new("no_faktur", "No. Faktur"), new("nama_suplier", "Suplier"), new("tgl_faktur", "Tgl. Faktur"), new("tgl_tempo", "Jatuh Tempo"),
        new("status", "Status"), new("tagihan", "Tagihan", Money: true), new("dibayar", "Dibayar", Money: true), new("sisa", "Sisa", Money: true));
    private readonly CalendarDatePicker _tglBayar = new() { SelectedDate = DateTime.Today };
    private readonly ComboBox _akun = new() { MinWidth = 200 };
    private readonly TextBox _noBukti = Ui.Text("No. bukti", 30);
    private readonly TextBox _keterangan = Ui.Text("Keterangan", 100);
    private readonly LookupBox _petugas = new() { PlaceholderText = "Petugas", MinWidth = 220 };
    private readonly Control _form;
    private bool _busy;

    public ValidasiTagihanView(ValidasiTagihanJenis jenis)
    {
        _jenis = jenis;
        _faktur.SelectionMode = DataGridSelectionMode.Extended;
        _tagihan.SelectionChanged += async (_, _) => await JalankanAsync(MuatFakturAsync);
        _form = new StackPanel
        {
            Children =
            {
                Ui.Bar(_cari, Ui.Btn("Muat Tagihan", async (_, _) => await JalankanAsync(MuatTagihanAsync))),
                Ui.Bar(Ui.L("Tgl. Bayar"), _tglBayar, Ui.L("Akun Bayar"), _akun, Ui.L("No. Bukti"), _noBukti),
                Ui.Bar(Ui.L("Keterangan"), _keterangan, Ui.L("Petugas"), _petugas,
                    Ui.Btn("Validasi dan Bayar", async (_, _) => await JalankanAsync(ValidasiAsync))),
            },
        };
        var tabel = new Grid { RowDefinitions = new RowDefinitions("*,*"), RowSpacing = 6 };
        Grid.SetRow(_tagihan, 0);
        Grid.SetRow(_faktur, 1);
        tabel.Children.Add(_tagihan);
        tabel.Children.Add(_faktur);
        var body = new DockPanel();
        DockPanel.SetDock(_form, Dock.Top);
        body.Children.Add(_form);
        body.Children.Add(tabel);
        Build($"Validasi Titip Faktur/Tagihan {jenis.Label}", body,
            "Pilih tagihan, pilih faktur yang dibayar penuh (Ctrl/Shift untuk banyak), lalu Validasi dan Bayar. Faktur yang tidak dipilih kembali Belum Lunas.");
    }

    public override async Task ReloadAsync()
    {
        if (_busy) return;
        await JalankanAsync(async () =>
        {
            _akun.ItemsSource = await _repo.AkunBayarAsync();
            var petugas = await _repo.PetugasAsync();
            _petugas.SetItems(petugas);
            var saya = AppSession.CurrentUser?.UserId;
            if (saya is not null && petugas.Any(p => p.Kode == saya)) _petugas.Text = $"{saya} - {petugas.First(p => p.Kode == saya).Nama}";
            await MuatTagihanAsync();
        });
    }

    private AuthenticatedUser Pengguna => AppSession.CurrentUser ?? throw new InvalidOperationException("Masuk terlebih dahulu.");

    private async Task MuatTagihanAsync()
    {
        Ui.Fill(_tagihan, await _repo.TagihanAsync(_jenis, Pengguna, _cari.Text));
        Ui.Fill(_faktur, []);
    }

    private async Task MuatFakturAsync()
    {
        if (Ui.Selected<Row>(_tagihan) is not { } row) return;
        Ui.Fill(_faktur, await _repo.FakturTagihanAsync(_jenis, Pengguna, row.S("no_tagihan")));
        _faktur.SelectAll();
    }

    private async Task ValidasiAsync()
    {
        var tagihan = Ui.Selected<Row>(_tagihan) ?? throw new InvalidOperationException("Pilih tagihan yang divalidasi.");
        if (_akun.SelectedItem is not string akun) throw new ArgumentException("Pilih akun bayar.");
        var terpilih = _faktur.SelectedItems.OfType<GridRow>().Select(r => r.Tag).OfType<Row>().ToList();
        if (terpilih.Count == 0) throw new InvalidOperationException("Pilih faktur yang dibayar.");
        var bayar = terpilih.Select(r => new ValidasiTagihanBayar(r.S("no_faktur"), r.D("sisa"))).ToList();
        if (!await Dialogs.ConfirmAsync(this, "Validasi tagihan",
                $"Bayar {bayar.Count} faktur senilai {Ui.Money(bayar.Sum(b => b.Besar))} dari akun {akun}, lalu tutup tagihan {tagihan.S("no_tagihan")}?")) return;
        var n = await _repo.ValidasiAsync(_jenis, Pengguna, tagihan.S("no_tagihan"), _tglBayar.SelectedDate ?? DateTime.Today,
            _petugas.Kode, akun, _noBukti.Text ?? "", _keterangan.Text ?? "", bayar);
        _noBukti.Text = ""; _keterangan.Text = "";
        await MuatTagihanAsync();
        Ui.Ok(StatusText, $"Tagihan divalidasi, {n} faktur dibayar.");
    }

    private async Task JalankanAsync(Func<Task> aksi)
    {
        if (_busy) return;
        _busy = true;
        _form.IsEnabled = false;
        try { await RunAsync(aksi); }
        finally { _form.IsEnabled = true; _busy = false; }
    }
}
