using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Keuangan;

/// <summary>Menu K, Beban Hutang Lain: catat hutang dengan jurnal, dan batalkan bila belum ada pembayaran.</summary>
public sealed class BebanHutangLainView : PageView
{
    private readonly BebanHutangLainRepository _repo = new(DatabaseSettings.Load());
    private readonly CalendarDatePicker _tanggal = new() { SelectedDate = DateTime.Today };
    private readonly TextBlock _nomor = Ui.L("");
    private readonly LookupBox _petugas = new() { PlaceholderText = "Petugas", MinWidth = 220 };
    private readonly LookupBox _pemberi = new() { PlaceholderText = "Pemberi hutang", MinWidth = 220 };
    private readonly CalendarDatePicker _tempo = new() { SelectedDate = DateTime.Today.AddMonths(1) };
    private readonly TextBox _nominal = Ui.Number();
    private readonly TextBox _keterangan = Ui.Text("Keterangan", 100);
    private readonly CalendarDatePicker _dari = new() { SelectedDate = DateTime.Today.AddMonths(-1) };
    private readonly CalendarDatePicker _sampai = new() { SelectedDate = DateTime.Today };
    private readonly TextBox _cari = Ui.Text("Cari hutang", 50);
    private readonly CheckBox _belumLunas = new() { Content = "Belum lunas saja" };
    private readonly DataGrid _grid = Ui.Grid(
        new("no_hutang", "No. Hutang"), new("tgl_hutang", "Tanggal"), new("petugas", "Petugas"), new("nama_pemberi_hutang", "Pemberi Hutang"),
        new("keterangan", "Keterangan"), new("tgltempo", "Jatuh Tempo"), new("nominal", "Nominal", Money: true),
        new("sisahutang", "Sisa", Money: true), new("status", "Status"));
    private readonly Control _form;
    private bool _busy;

    public BebanHutangLainView()
    {
        _tanggal.SelectedDateChanged += async (_, _) => await JalankanAsync(TampilNomorAsync);
        _form = new StackPanel
        {
            Children =
            {
                Ui.Bar(Ui.L("Tanggal"), _tanggal, Ui.L("No. Hutang"), _nomor, Ui.L("Petugas"), _petugas, Ui.L("Pemberi"), _pemberi),
                Ui.Bar(Ui.L("Jatuh Tempo"), _tempo, Ui.L("Nominal"), _nominal, Ui.L("Keterangan"), _keterangan,
                    Ui.Btn("Simpan", async (_, _) => await JalankanAsync(SimpanAsync)),
                    Ui.Btn("Hapus", async (_, _) => await JalankanAsync(HapusAsync))),
                Ui.Bar(Ui.L("Daftar"), _dari, _sampai, _cari, _belumLunas, Ui.Btn("Tampilkan", async (_, _) => await JalankanAsync(MuatAsync))),
            },
        };
        var body = new DockPanel();
        DockPanel.SetDock(_form, Dock.Top);
        body.Children.Add(_form);
        body.Children.Add(_grid);
        Build("Beban Hutang Lain", body, "Jurnal: debit beban hutang lain, kredit rekening pemberi hutang. Hapus hanya bila belum ada pembayaran.");
    }

    public override async Task ReloadAsync()
    {
        if (_busy) return;
        await JalankanAsync(async () =>
        {
            var petugas = await _repo.PetugasAsync();
            _petugas.SetItems(petugas);
            _pemberi.SetItems(await _repo.PemberiAsync());
            var saya = AppSession.CurrentUser?.UserId;
            if (saya is not null && petugas.Any(p => p.Kode == saya)) _petugas.Text = $"{saya} - {petugas.First(p => p.Kode == saya).Nama}";
            await TampilNomorAsync();
            await MuatAsync();
        });
    }

    private AuthenticatedUser Pengguna => AppSession.CurrentUser ?? throw new InvalidOperationException("Masuk terlebih dahulu.");
    private async Task TampilNomorAsync() => _nomor.Text = await _repo.NomorBerikutnyaAsync(_tanggal.SelectedDate ?? DateTime.Today);

    private async Task MuatAsync() =>
        Ui.Fill(_grid, await _repo.DaftarHutangAsync(Pengguna, _dari.SelectedDate ?? DateTime.Today.AddMonths(-1), _sampai.SelectedDate ?? DateTime.Today, _cari.Text, _belumLunas.IsChecked == true));

    private async Task SimpanAsync()
    {
        var nomor = await _repo.SimpanHutangAsync(Pengguna, _tanggal.SelectedDate ?? DateTime.Today, _petugas.Kode, _pemberi.Kode,
            _keterangan.Text ?? "", _tempo.SelectedDate ?? DateTime.Today, Ui.ParseNumber(_nominal.Text));
        _nominal.Text = "0"; _keterangan.Text = "";
        await TampilNomorAsync();
        await MuatAsync();
        Ui.Ok(StatusText, $"Hutang {nomor} tersimpan.");
    }

    private async Task HapusAsync()
    {
        var row = Ui.Selected<Row>(_grid) ?? throw new InvalidOperationException("Pilih hutang yang akan dihapus.");
        if (!await Dialogs.ConfirmAsync(this, "Hapus hutang", $"Hapus hutang {row.S("no_hutang")} senilai {Ui.Money(row.D("nominal"))}? Jurnal balik akan dibuat.")) return;
        await _repo.HapusHutangAsync(Pengguna, row.S("no_hutang"));
        await MuatAsync();
        Ui.Ok(StatusText, "Hutang dihapus dan jurnal dibalik.");
    }

    private async Task JalankanAsync(Func<Task> aksi)
    {
        if (_busy) return;
        _busy = true; _form.IsEnabled = false;
        try { await RunAsync(aksi); }
        finally { _form.IsEnabled = true; _busy = false; }
    }
}

/// <summary>Menu K, Bayar Beban Hutang Lain: cicil atau lunasi hutang dengan jurnal, dan batalkan cicilan.</summary>
public sealed class BayarBebanHutangLainView : PageView
{
    private readonly BebanHutangLainRepository _repo = new(DatabaseSettings.Load());
    private readonly TextBox _cariHutang = Ui.Text("Cari hutang", 50);
    private readonly DataGrid _hutang = Ui.Grid(
        new("no_hutang", "No. Hutang"), new("tgl_hutang", "Tanggal"), new("nama_pemberi_hutang", "Pemberi Hutang"), new("keterangan", "Keterangan"),
        new("tgltempo", "Jatuh Tempo"), new("nominal", "Nominal", Money: true), new("sisahutang", "Sisa", Money: true));
    private readonly TextBlock _terpilih = Ui.L("Belum ada hutang dipilih");
    private readonly CalendarDatePicker _tanggal = new() { SelectedDate = DateTime.Today };
    private readonly ComboBox _akun = new() { MinWidth = 200 };
    private readonly TextBox _noBukti = Ui.Text("No. bukti", 30);
    private readonly TextBox _cicilan = Ui.Number();
    private readonly TextBox _keterangan = Ui.Text("Keterangan", 100);
    private readonly CalendarDatePicker _dari = new() { SelectedDate = DateTime.Today.AddMonths(-1) };
    private readonly CalendarDatePicker _sampai = new() { SelectedDate = DateTime.Today };
    private readonly TextBox _cariBayar = Ui.Text("Cari pembayaran", 50);
    private readonly DataGrid _riwayat = Ui.Grid(
        new("tgl_bayar", "Tgl. Bayar"), new("no_hutang", "No. Hutang"), new("nama_pemberi_hutang", "Pemberi Hutang"), new("besar_cicilan", "Cicilan", Money: true),
        new("nama_bayar", "Akun Bayar"), new("no_bukti", "No. Bukti"), new("keterangan", "Keterangan"));
    private readonly Control _form;
    private bool _busy;

    public BayarBebanHutangLainView()
    {
        _hutang.SelectionChanged += (_, _) => Pilih();
        _form = new StackPanel
        {
            Children =
            {
                Ui.Bar(_cariHutang, Ui.Btn("Muat Hutang", async (_, _) => await JalankanAsync(MuatHutangAsync))),
                Ui.Bar(_terpilih),
                Ui.Bar(Ui.L("Tgl. Bayar"), _tanggal, Ui.L("Akun Bayar"), _akun, Ui.L("No. Bukti"), _noBukti, Ui.L("Cicilan"), _cicilan),
                Ui.Bar(Ui.L("Keterangan"), _keterangan, Ui.Btn("Bayar", async (_, _) => await JalankanAsync(BayarAsync))),
                Ui.Bar(Ui.L("Riwayat"), _dari, _sampai, _cariBayar, Ui.Btn("Tampilkan", async (_, _) => await JalankanAsync(MuatRiwayatAsync)),
                    Ui.Btn("Batalkan Pembayaran", async (_, _) => await JalankanAsync(BatalAsync))),
            },
        };
        var tabel = new Grid { RowDefinitions = new RowDefinitions("*,*"), RowSpacing = 6 };
        Grid.SetRow(_hutang, 0); Grid.SetRow(_riwayat, 1);
        tabel.Children.Add(_hutang); tabel.Children.Add(_riwayat);
        var body = new DockPanel();
        DockPanel.SetDock(_form, Dock.Top);
        body.Children.Add(_form);
        body.Children.Add(tabel);
        Build("Bayar Beban Hutang Lain", body, "Pilih hutang, isi cicilan dan akun bayar, lalu Bayar. Jurnal: debit rekening pemberi hutang, kredit akun bayar.");
    }

    public override async Task ReloadAsync()
    {
        if (_busy) return;
        await JalankanAsync(async () =>
        {
            _akun.ItemsSource = await _repo.AkunBayarAsync();
            await MuatHutangAsync();
            await MuatRiwayatAsync();
        });
    }

    private AuthenticatedUser Pengguna => AppSession.CurrentUser ?? throw new InvalidOperationException("Masuk terlebih dahulu.");

    private async Task MuatHutangAsync() =>
        Ui.Fill(_hutang, await _repo.DaftarHutangAsync(Pengguna, new DateTime(2000, 1, 1), DateTime.Today.AddYears(10), _cariHutang.Text, true));

    private async Task MuatRiwayatAsync() =>
        Ui.Fill(_riwayat, await _repo.DaftarBayarAsync(Pengguna, _dari.SelectedDate ?? DateTime.Today.AddMonths(-1), _sampai.SelectedDate ?? DateTime.Today, _cariBayar.Text));

    private void Pilih()
    {
        if (Ui.Selected<Row>(_hutang) is not { } row) return;
        _terpilih.Text = $"Hutang {row.S("no_hutang")} · {row.S("nama_pemberi_hutang")} · sisa {Ui.Money(row.D("sisahutang"))}";
        _cicilan.Text = row.D("sisahutang").ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task BayarAsync()
    {
        var row = Ui.Selected<Row>(_hutang) ?? throw new InvalidOperationException("Pilih hutang yang akan dibayar.");
        if (_akun.SelectedItem is not string akun) throw new ArgumentException("Pilih akun bayar.");
        var cicilan = Ui.ParseNumber(_cicilan.Text);
        if (!await Dialogs.ConfirmAsync(this, "Bayar hutang", $"Bayar {Ui.Money(cicilan)} untuk hutang {row.S("no_hutang")} dari akun {akun}?")) return;
        await _repo.BayarAsync(Pengguna, _tanggal.SelectedDate ?? DateTime.Today, row.S("no_hutang"), cicilan, _keterangan.Text ?? "", akun, _noBukti.Text ?? "");
        _noBukti.Text = ""; _keterangan.Text = ""; _cicilan.Text = "0"; _terpilih.Text = "Belum ada hutang dipilih";
        await MuatHutangAsync();
        await MuatRiwayatAsync();
        Ui.Ok(StatusText, "Pembayaran tersimpan.");
    }

    private async Task BatalAsync()
    {
        var row = Ui.Selected<Row>(_riwayat) ?? throw new InvalidOperationException("Pilih pembayaran yang akan dibatalkan.");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan pembayaran", $"Batalkan cicilan {Ui.Money(row.D("besar_cicilan"))} hutang {row.S("no_hutang")} (bukti {row.S("no_bukti")})?")) return;
        await _repo.BatalBayarAsync(Pengguna, new BayarBebanBaris(row.Dt("tgl_bayar") ?? throw new InvalidOperationException("Tanggal bayar tidak valid."),
            row.S("kode_pemberi_hutang"), row.S("no_hutang"), row.S("kd_rek"), row.S("nama_bayar"), row.S("no_bukti"), row.D("besar_cicilan")));
        await MuatHutangAsync();
        await MuatRiwayatAsync();
        Ui.Ok(StatusText, "Pembayaran dibatalkan dan jurnal dibalik.");
    }

    private async Task JalankanAsync(Func<Task> aksi)
    {
        if (_busy) return;
        _busy = true; _form.IsEnabled = false;
        try { await RunAsync(aksi); }
        finally { _form.IsEnabled = true; _busy = false; }
    }
}
