using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Keuangan;

/// <summary>Menu K, Bayar JM Dokter: pilih jasa dokter yang belum dibayar (ralan, ranap, lab, radiologi, operasi), bayar, dan jurnalkan.</summary>
public sealed class BayarJMDokterView : PageView
{
    private readonly BayarJMDokterRepository _repo = new(DatabaseSettings.Load());
    private readonly CalendarDatePicker _tanggal = new() { SelectedDate = DateTime.Today };
    private readonly TextBlock _nomor = Ui.L("");
    private readonly LookupBox _dokter = new() { PlaceholderText = "Dokter", MinWidth = 260 };
    private readonly ComboBox _status = Ui.Choice(BayarJMDokterRepository.StatusDaftar, "Semua");
    private readonly ComboBox _caraBayar = new() { MinWidth = 180 };
    private readonly CheckBox _ralan = new() { Content = "Ralan", IsChecked = true };
    private readonly CheckBox _ranap = new() { Content = "Ranap", IsChecked = true };
    private readonly CheckBox _operasi = new() { Content = "Operasi", IsChecked = true };
    private readonly CheckBox _laborat = new() { Content = "Laborat", IsChecked = true };
    private readonly CheckBox _radiologi = new() { Content = "Radiologi", IsChecked = true };
    private readonly TextBox _cari = Ui.Text("Cari pasien/tindakan/no. rawat", 50);
    private readonly ComboBox _akun = new() { MinWidth = 200 };
    private readonly TextBox _keterangan = Ui.Text("Keterangan", 70);
    private readonly TextBlock _ringkas = Ui.L("");
    private readonly DataGrid _jasa = Ui.Grid(
        new("tgl", "Tanggal"), new("jam", "Jam"), new("no_rawat", "No. Rawat"), new("no_rkm_medis", "No. RM"), new("nm_pasien", "Pasien"),
        new("kd_pj", "Cara Bayar"), new("kode", "Kode"), new("nama", "Tindakan/Pemeriksaan"), new("jenis", "Jenis"), new("nominal", "Jasa", Money: true));
    private readonly CalendarDatePicker _dari = new() { SelectedDate = DateTime.Today.AddMonths(-1) };
    private readonly CalendarDatePicker _sampai = new() { SelectedDate = DateTime.Today };
    private readonly TextBox _cariRiwayat = Ui.Text("Cari no. bayar/dokter", 50);
    private readonly DataGrid _riwayat = Ui.Grid(
        new("no_bayar", "No. Bayar"), new("tanggal", "Tanggal"), new("nm_dokter", "Dokter"), new("rawatjalan", "Ralan", Money: true),
        new("rawatinap", "Ranap", Money: true), new("labrawatjalan", "Lab Ralan", Money: true), new("labrawatinap", "Lab Ranap", Money: true),
        new("radrawatjalan", "Rad Ralan", Money: true), new("radrawatinap", "Rad Ranap", Money: true), new("operasiralan", "Op Ralan", Money: true),
        new("operasiranap", "Op Ranap", Money: true), new("besar_bayar", "Dibayar", Money: true), new("nama_bayar", "Akun Bayar"), new("keterangan", "Keterangan"));
    private readonly Control _form;
    private bool _busy;

    public BayarJMDokterView()
    {
        _jasa.SelectionMode = DataGridSelectionMode.Extended;
        _jasa.SelectionChanged += (_, _) => Ringkas();
        _tanggal.SelectedDateChanged += async (_, _) => await JalankanAsync(TampilNomorAsync);
        _form = new StackPanel
        {
            Children =
            {
                Ui.Bar(Ui.L("Tanggal"), _tanggal, Ui.L("No. Bayar"), _nomor, Ui.L("Dokter"), _dokter, Ui.L("Status"), _status, Ui.L("Cara Bayar"), _caraBayar),
                Ui.Bar(_ralan, _ranap, _operasi, _laborat, _radiologi, _cari, Ui.Btn("Cari Jasa", async (_, _) => await JalankanAsync(MuatJasaAsync)),
                    Ui.Btn("Pilih Semua", (_, _) => _jasa.SelectAll())),
                Ui.Bar(Ui.L("Akun Bayar"), _akun, Ui.L("Keterangan"), _keterangan, Ui.Btn("Bayar JM Terpilih", async (_, _) => await JalankanAsync(SimpanAsync)), _ringkas),
            },
        };
        var daftar = new DockPanel();
        DockPanel.SetDock(_form, Dock.Top);
        daftar.Children.Add(_form);
        daftar.Children.Add(_jasa);
        var riwayat = new DockPanel();
        var barRiwayat = Ui.Bar(Ui.L("Tanggal"), _dari, Ui.L("s/d"), _sampai, _cariRiwayat, Ui.Btn("Tampilkan", async (_, _) => await JalankanAsync(MuatRiwayatAsync)),
            Ui.Btn("Batalkan Pembayaran", async (_, _) => await JalankanAsync(BatalAsync)));
        DockPanel.SetDock(barRiwayat, Dock.Top);
        riwayat.Children.Add(barRiwayat);
        riwayat.Children.Add(_riwayat);
        var tab = new TabControl
        {
            Items = { new TabItem { Header = "Bayar JM", Content = daftar }, new TabItem { Header = "Riwayat Pembayaran", Content = riwayat } },
        };
        Build("Bayar JM Dokter", tab,
            "Pilih dokter, tekan Cari Jasa, pilih jasa yang dibayar (Ctrl/Shift untuk banyak atau Pilih Semua), lalu Bayar JM Terpilih. Nominal dibaca ulang dari data saat disimpan.");
    }

    public override async Task ReloadAsync()
    {
        if (_busy) return;
        await JalankanAsync(async () =>
        {
            _dokter.SetItems(await _repo.DokterAsync());
            var cara = new List<string> { "Semua" };
            cara.AddRange((await _repo.CaraBayarAsync()).Select(c => $"{c.Kode} {c.Nama}"));
            _caraBayar.ItemsSource = cara;
            _caraBayar.SelectedIndex = 0;
            _akun.ItemsSource = await _repo.AkunBayarAsync();
            await TampilNomorAsync();
            await MuatRiwayatAsync();
        });
    }

    private AuthenticatedUser Pengguna => AppSession.CurrentUser ?? throw new InvalidOperationException("Masuk terlebih dahulu.");

    private async Task TampilNomorAsync() => _nomor.Text = await _repo.NomorBerikutnyaAsync(_tanggal.SelectedDate ?? DateTime.Today);

    private string? KdPj => _caraBayar.SelectedItem is string s && s != "Semua" ? s.Split(' ')[0] : null;

    private async Task MuatJasaAsync()
    {
        var komponen = new JmKomponen(_ralan.IsChecked == true, _ranap.IsChecked == true, _operasi.IsChecked == true, _laborat.IsChecked == true, _radiologi.IsChecked == true);
        var rows = await _repo.BelumDibayarAsync(Pengguna, _dokter.Kode, _status.SelectedItem as string ?? "Semua", komponen, KdPj, _cari.Text);
        Ui.Fill(_jasa, rows);
        Ringkas();
        Ui.Info(StatusText, $"{rows.Count} jasa belum dibayar, total {Ui.Money(rows.Sum(r => r.D("nominal")))}.");
    }

    private List<Row> Terpilih() => _jasa.SelectedItems.OfType<GridRow>().Select(r => r.Tag).OfType<Row>().ToList();

    private void Ringkas()
    {
        var t = Terpilih();
        _ringkas.Text = t.Count == 0 ? "" : $"Terpilih {t.Count} jasa = {Ui.Money(t.Sum(r => r.D("nominal")))}";
    }

    private async Task SimpanAsync()
    {
        var t = Terpilih();
        if (t.Count == 0) throw new InvalidOperationException("Pilih jasa yang dibayar.");
        if (_akun.SelectedItem is not string akun) throw new ArgumentException("Pilih akun bayar.");
        var kunci = t.Select(r => new JmKunci(r.S("kind"), r.S("no_rawat"), r.S("kode"), r.S("tgl"), r.S("jam"), (int)r.D("idt"))).ToList();
        var total = t.Sum(r => r.D("nominal"));
        if (!await Dialogs.ConfirmAsync(this, "Bayar JM Dokter", $"Bayar {t.Count} jasa senilai {Ui.Money(total)} dari akun {akun}?")) return;
        var no = await _repo.SimpanAsync(Pengguna, _tanggal.SelectedDate ?? DateTime.Today, _dokter.Kode, akun, _keterangan.Text ?? "", kunci);
        _keterangan.Text = "";
        await MuatJasaAsync();
        await TampilNomorAsync();
        await MuatRiwayatAsync();
        Ui.Ok(StatusText, $"Pembayaran JM {no} tersimpan.");
    }

    private async Task BatalAsync()
    {
        if (Ui.Selected<Row>(_riwayat) is not { } r) throw new InvalidOperationException("Pilih pembayaran di riwayat.");
        var no = r.S("no_bayar");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Pembayaran", $"Batalkan pembayaran JM {no} senilai {Ui.Money(r.D("besar_bayar"))}? Jurnal akan dibalik.")) return;
        await _repo.BatalAsync(Pengguna, no);
        await MuatRiwayatAsync();
        await TampilNomorAsync();
        Ui.Ok(StatusText, $"Pembayaran {no} dibatalkan.");
    }

    private async Task MuatRiwayatAsync() =>
        Ui.Fill(_riwayat, await _repo.RiwayatAsync(Pengguna, _dari.SelectedDate ?? DateTime.Today.AddMonths(-1), _sampai.SelectedDate ?? DateTime.Today, _cariRiwayat.Text));

    private async Task JalankanAsync(Func<Task> aksi)
    {
        if (_busy) return;
        _busy = true;
        _form.IsEnabled = false;
        try { await RunAsync(aksi); }
        finally { _form.IsEnabled = true; _busy = false; }
    }
}
