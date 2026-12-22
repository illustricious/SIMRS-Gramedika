using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Keuangan;

/// <summary>Menu K, Titip Faktur/Tagihan Hutang: kelompokkan faktur pesanan yang belum dibayar menjadi satu tagihan.</summary>
public sealed class TitipFakturView : PageView
{
    private readonly TitipFakturJenis _jenis;
    private readonly TitipFakturRepository _repo = new(DatabaseSettings.Load());
    private readonly CalendarDatePicker _tanggal = new() { SelectedDate = DateTime.Today };
    private readonly TextBlock _nomor = Ui.L("");
    private readonly LookupBox _petugas = new() { PlaceholderText = "Petugas", MinWidth = 220 };
    private readonly TextBox _keterangan = Ui.Text("Keterangan tagihan", 150);
    private readonly TextBox _supplier = Ui.Text("Suplier", 50);
    private readonly TextBox _cari = Ui.Text("Cari faktur", 50);
    private readonly CheckBox _pakaiPesan = new() { Content = "Tgl. pesan" };
    private readonly CalendarDatePicker _pesanDari = new() { SelectedDate = DateTime.Today.AddMonths(-1) };
    private readonly CalendarDatePicker _pesanSampai = new() { SelectedDate = DateTime.Today };
    private readonly CheckBox _pakaiTempo = new() { Content = "Jatuh tempo" };
    private readonly CalendarDatePicker _tempoDari = new() { SelectedDate = DateTime.Today };
    private readonly CalendarDatePicker _tempoSampai = new() { SelectedDate = DateTime.Today.AddMonths(1) };
    private readonly TextBlock _total = Ui.L("");
    private readonly DataGrid _grid = Ui.Grid(
        new("no_faktur", "No. Faktur"), new("no_order", "No. Order"), new("nama_suplier", "Suplier"), new("nama", "Petugas"),
        new("tgl_faktur", "Tgl. Faktur"), new("tgl_pesan", "Tgl. Pesan"), new("tgl_tempo", "Jatuh Tempo"),
        new("nm_bangsal", "Lokasi"), new("tagihan", "Tagihan", Money: true), new("sisa", "Sisa Hutang", Money: true));
    private readonly Control _form;
    private bool _busy;

    public TitipFakturView(TitipFakturJenis jenis)
    {
        _jenis = jenis;
        _grid.SelectionMode = DataGridSelectionMode.Extended;
        _grid.SelectionChanged += (_, _) => Ringkas();
        _tanggal.SelectedDateChanged += async (_, _) => await TampilNomorAsync();
        _form = new StackPanel
        {
            Children =
            {
                Ui.Bar(Ui.L("Tanggal"), _tanggal, Ui.L("No. Tagihan"), _nomor, Ui.L("Petugas"), _petugas, Ui.L("Keterangan"), _keterangan),
                Ui.Bar(Ui.L("Suplier"), _supplier, _cari, _pakaiPesan, _pesanDari, _pesanSampai, _pakaiTempo, _tempoDari, _tempoSampai,
                    Ui.Btn("Tampilkan", async (_, _) => await TampilkanAsync()),
                    Ui.Btn("Pilih Semua", (_, _) => _grid.SelectAll()),
                    Ui.Btn("Simpan Tagihan", async (_, _) => await SimpanAsync()),
                    Ui.Btn("Daftar/Hapus Tagihan...", async (_, _) => await DaftarTagihanAsync())),
                Ui.Bar(_total),
            },
        };
        var body = new DockPanel();
        DockPanel.SetDock(_form, Dock.Top);
        body.Children.Add(_form);
        body.Children.Add(_grid);
        Build($"Titip Faktur/Tagihan {jenis.Label}", body,
            "Pilih faktur yang belum dibayar (tahan Ctrl atau Shift untuk banyak baris), isi petugas dan keterangan, lalu simpan. Status faktur menjadi Titip Faktur.");
    }

    public override async Task ReloadAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            await RunAsync(async () =>
            {
                var petugas = await _repo.PetugasAsync();
                _petugas.SetItems(petugas);
                var saya = AppSession.CurrentUser?.UserId;
                if (saya is not null && petugas.Any(p => p.Kode == saya)) _petugas.Text = $"{saya} - {petugas.First(p => p.Kode == saya).Nama}";
                await TampilNomorAsync();
                await MuatAsync();
            });
        }
        finally { _busy = false; }
    }

    private async Task TampilNomorAsync() => _nomor.Text = await _repo.NomorBerikutnyaAsync(_jenis, _tanggal.SelectedDate ?? DateTime.Today);

    private async Task MuatAsync()
    {
        var user = AppSession.CurrentUser ?? throw new InvalidOperationException("Masuk terlebih dahulu.");
        var pesan = _pakaiPesan.IsChecked == true ? ((DateTime Dari, DateTime Sampai)?)(_pesanDari.SelectedDate ?? DateTime.Today, _pesanSampai.SelectedDate ?? DateTime.Today) : null;
        var tempo = _pakaiTempo.IsChecked == true ? ((DateTime Dari, DateTime Sampai)?)(_tempoDari.SelectedDate ?? DateTime.Today, _tempoSampai.SelectedDate ?? DateTime.Today) : null;
        Ui.Fill(_grid, await _repo.DaftarAsync(_jenis, user, _supplier.Text, _cari.Text, pesan, tempo));
        Ringkas();
    }

    private async Task TampilkanAsync()
    {
        if (_busy) return;
        _busy = true;
        try { await RunAsync(MuatAsync); }
        finally { _busy = false; }
    }

    private IEnumerable<Row> Terpilih() => _grid.SelectedItems.OfType<GridRow>().Select(r => r.Tag).OfType<Row>();

    private void Ringkas()
    {
        var pilih = Terpilih().ToList();
        _total.Text = $"Dipilih {pilih.Count} faktur, sisa hutang {Ui.Money(pilih.Sum(r => r.D("sisa")))}  |  Daftar: {(_grid.ItemsSource as System.Collections.ICollection)?.Count ?? 0} faktur";
    }

    private async Task DaftarTagihanAsync()
    {
        if (AppSession.CurrentUser is not { } user || TopLevel.GetTopLevel(this) is not Window pemilik) return;
        var grid = Ui.Grid(new("no_tagihan", "No. Tagihan"), new("tanggal", "Tanggal"), new("nama", "Petugas"),
            new("faktur", "Jml. Faktur"), new("keterangan", "Keterangan"), new("status", "Status"));
        var cari = Ui.Text("Cari tagihan", 50);
        var info = Ui.L("");
        async Task Muat() => Ui.Fill(grid, await _repo.TagihanAsync(_jenis, user, cari.Text));
        async Task Coba(Func<Task> aksi)
        {
            try { await aksi(); }
            catch (Exception ex) { Ui.Err(info, ex.Message); }
        }
        var bar = Ui.Bar(cari, Ui.Btn("Tampilkan", async (_, _) => await Coba(Muat)), Ui.Btn("Hapus Tagihan", async (_, _) => await Coba(async () =>
        {
            if (Ui.Selected<Row>(grid) is not { } r) throw new InvalidOperationException("Pilih tagihan.");
            var no = r.S("no_tagihan");
            if (!await Dialogs.ConfirmAsync(grid, "Hapus Tagihan", $"Hapus tagihan {no}? Fakturnya kembali menjadi hutang biasa.")) return;
            await _repo.BatalAsync(_jenis, user, no);
            await Muat();
            Ui.Ok(info, $"Tagihan {no} dihapus.");
        })), info);
        var isi = new DockPanel { Margin = new Avalonia.Thickness(12) };
        DockPanel.SetDock(bar, Dock.Top);
        isi.Children.Add(bar);
        isi.Children.Add(grid);
        var jendela = new SimrsGramedika.UI.Controls.GramedikaWindow
        {
            Title = $"Daftar Tagihan {_jenis.Label}", Width = 900, Height = 560, Content = isi, WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        jendela.Opened += async (_, _) => await Coba(Muat);
        await jendela.ShowDialog(pemilik);
        await TampilkanAsync();
    }

    private async Task SimpanAsync()
    {
        if (_busy) return;
        var user = AppSession.CurrentUser;
        if (user is null) { Ui.Err(StatusText, "Masuk terlebih dahulu."); return; }
        var faktur = Terpilih().Select(r => r.S("no_faktur")).ToList();
        _busy = true;
        _form.IsEnabled = false;
        try
        {
            await RunAsync(async () =>
            {
                var nomor = await _repo.SimpanAsync(_jenis, user, _tanggal.SelectedDate ?? DateTime.Today, _petugas.Kode, _keterangan.Text ?? "", faktur);
                _keterangan.Text = "";
                await TampilNomorAsync();
                await MuatAsync();
                Ui.Ok(StatusText, $"Tagihan {nomor} tersimpan ({faktur.Count} faktur).");
            });
        }
        finally
        {
            _form.IsEnabled = true;
            _busy = false;
        }
    }
}
