using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Keuangan;

/// <summary>Menu K, Bayar Pesan: pelunasan hutang faktur pesanan dengan jurnal, dan pembatalannya.</summary>
public sealed class BayarPemesananView : PageView
{
    private readonly BayarPemesananJenis _jenis;
    private readonly BayarPemesananRepository _repo = new(DatabaseSettings.Load());
    private readonly TextBox _cariFaktur = Ui.Text("Cari faktur/suplier", 50);
    private readonly DataGrid _faktur = Ui.Grid(
        new("no_faktur", "No. Faktur"), new("nama_suplier", "Suplier"), new("tgl_faktur", "Tgl. Faktur"), new("tgl_tempo", "Jatuh Tempo"),
        new("status", "Status"), new("tagihan", "Tagihan", Money: true), new("dibayar", "Dibayar", Money: true), new("sisa", "Sisa", Money: true));
    private readonly TextBlock _terpilih = Ui.L("Belum ada faktur dipilih");
    private readonly CalendarDatePicker _tglBayar = new() { SelectedDate = DateTime.Today };
    private readonly ComboBox _akun = new() { MinWidth = 200 };
    private readonly TextBox _noBukti = Ui.Text("No. bukti", 30);
    private readonly TextBox _jumlah = Ui.Number();
    private readonly TextBox _keterangan = Ui.Text("Keterangan", 100);
    private readonly LookupBox _petugas = new() { PlaceholderText = "Petugas", MinWidth = 220 };
    private readonly CalendarDatePicker _dari = new() { SelectedDate = DateTime.Today.AddMonths(-1) };
    private readonly CalendarDatePicker _sampai = new() { SelectedDate = DateTime.Today };
    private readonly TextBox _cariBayar = Ui.Text("Cari pembayaran", 50);
    private readonly DataGrid _riwayat = Ui.Grid(
        new("tgl_bayar", "Tgl. Bayar"), new("no_faktur", "No. Faktur"), new("nama_suplier", "Suplier"), new("besar_bayar", "Dibayar", Money: true),
        new("nama_bayar", "Akun Bayar"), new("no_bukti", "No. Bukti"), new("petugas", "Petugas"), new("keterangan", "Keterangan"));
    private readonly Control _form;
    private bool _busy;

    public BayarPemesananView(BayarPemesananJenis jenis)
    {
        _jenis = jenis;
        _faktur.SelectionChanged += (_, _) => PilihFaktur();
        _form = new StackPanel
        {
            Children =
            {
                Ui.Bar(_cariFaktur, Ui.Btn("Muat Faktur", async (_, _) => await JalankanAsync(MuatFakturAsync))),
                Ui.Bar(_terpilih),
                Ui.Bar(Ui.L("Tgl. Bayar"), _tglBayar, Ui.L("Akun Bayar"), _akun, Ui.L("No. Bukti"), _noBukti, Ui.L("Jumlah"), _jumlah),
                Ui.Bar(Ui.L("Keterangan"), _keterangan, Ui.L("Petugas"), _petugas,
                    Ui.Btn("Bayar", async (_, _) => await JalankanAsync(BayarAsync))),
                Ui.Bar(Ui.L("Riwayat"), _dari, _sampai, _cariBayar,
                    Ui.Btn("Tampilkan", async (_, _) => await JalankanAsync(MuatRiwayatAsync)),
                    Ui.Btn("Batalkan Pembayaran", async (_, _) => await JalankanAsync(BatalAsync))),
            },
        };
        var tabel = new Grid { RowDefinitions = new RowDefinitions("*,*"), RowSpacing = 6 };
        Grid.SetRow(_faktur, 0);
        Grid.SetRow(_riwayat, 1);
        tabel.Children.Add(_faktur);
        tabel.Children.Add(_riwayat);
        var body = new DockPanel();
        DockPanel.SetDock(_form, Dock.Top);
        body.Children.Add(_form);
        body.Children.Add(tabel);
        Build($"Bayar Pesan {jenis.Label}", body,
            "Pilih faktur di tabel atas, isi pembayaran, lalu Bayar. Jurnal: debit hutang usaha, kredit akun bayar. Pembayaran dibatalkan dari tabel riwayat.");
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
            await MuatFakturAsync();
            await MuatRiwayatAsync();
        });
    }

    private AuthenticatedUser Pengguna => AppSession.CurrentUser ?? throw new InvalidOperationException("Masuk terlebih dahulu.");

    private async Task MuatFakturAsync() => Ui.Fill(_faktur, await _repo.FakturTerbukaAsync(_jenis, Pengguna, _cariFaktur.Text));

    private async Task MuatRiwayatAsync() =>
        Ui.Fill(_riwayat, await _repo.DaftarBayarAsync(_jenis, Pengguna, _dari.SelectedDate ?? DateTime.Today.AddMonths(-1), _sampai.SelectedDate ?? DateTime.Today, _cariBayar.Text));

    private void PilihFaktur()
    {
        if (Ui.Selected<Row>(_faktur) is not { } row) return;
        _terpilih.Text = $"Faktur {row.S("no_faktur")} · {row.S("nama_suplier")} · sisa hutang {Ui.Money(row.D("sisa"))}";
        _jumlah.Text = row.D("sisa").ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task BayarAsync()
    {
        var row = Ui.Selected<Row>(_faktur) ?? throw new InvalidOperationException("Pilih faktur yang akan dibayar.");
        var jumlah = Ui.ParseNumber(_jumlah.Text);
        if (_akun.SelectedItem is not string akun) throw new ArgumentException("Pilih akun bayar.");
        if (!await Dialogs.ConfirmAsync(this, "Bayar hutang",
                $"Bayar {Ui.Money(jumlah)} untuk faktur {row.S("no_faktur")} ({row.S("nama_suplier")}) dari akun {akun}?")) return;
        var status = await _repo.BayarAsync(_jenis, Pengguna, _tglBayar.SelectedDate ?? DateTime.Today, row.S("no_faktur"), _petugas.Kode,
            jumlah, _keterangan.Text ?? "", akun, _noBukti.Text ?? "");
        _noBukti.Text = ""; _keterangan.Text = ""; _jumlah.Text = "0"; _terpilih.Text = "Belum ada faktur dipilih";
        await MuatFakturAsync();
        await MuatRiwayatAsync();
        Ui.Ok(StatusText, $"Pembayaran tersimpan, status faktur {status}.");
    }

    private async Task BatalAsync()
    {
        var row = Ui.Selected<Row>(_riwayat) ?? throw new InvalidOperationException("Pilih pembayaran yang akan dibatalkan.");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan pembayaran",
                $"Batalkan pembayaran {Ui.Money(row.D("besar_bayar"))} faktur {row.S("no_faktur")} (bukti {row.S("no_bukti")})? Jurnal balik akan dibuat.")) return;
        await _repo.BatalAsync(_jenis, Pengguna, new BayarPemesananBaris(row.Dt("tgl_bayar") ?? throw new InvalidOperationException("Tanggal bayar tidak valid."),
            row.S("no_faktur"), row.S("nip"), row.D("besar_bayar"), row.S("keterangan"), row.S("nama_bayar"), row.S("no_bukti")));
        await MuatFakturAsync();
        await MuatRiwayatAsync();
        Ui.Ok(StatusText, "Pembayaran dibatalkan dan jurnal dibalik.");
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
