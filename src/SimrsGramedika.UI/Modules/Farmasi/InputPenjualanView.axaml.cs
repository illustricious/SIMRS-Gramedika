using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Farmasi;

public partial class InputPenjualanView : UserControl
{
    private async void OnBatalClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        await Shared.ReferensiDialog.BukaAsync(this, SimrsGramedika.Data.Master.ReferensiTerkait.Tiles["btnPenjualan"][0]);

    public event EventHandler? BackRequested;

    private List<PenjualanLine> _all = new();
    private List<BarangKatalogItem> _katalog = new();
    private readonly ObservableCollection<RacikanVm> _racikan = new();
    private List<(string Kode, string Nama)> _metode = new();
    private bool _sinkron;
    private bool _saving;
    private bool _menungguVerifikasi;

    public InputPenjualanView()
    {
        InitializeComponent();

        this.FindControl<CalendarDatePicker>("TanggalPicker")!.SelectedDate = DateTime.Today;

        var jenisCombo = this.FindControl<ComboBox>("JenisJualCombo")!;
        jenisCombo.ItemsSource = new[] { "Jual Bebas" };
        jenisCombo.SelectedIndex = 0;
        this.FindControl<DataGrid>("RacikanGrid")!.ItemsSource = _racikan;
    }

    private async System.Threading.Tasks.Task LoadPetugasAsync()
    {
        var combo = this.FindControl<ComboBox>("PetugasCombo")!;
        try
        {
            var petugas = await new FarmasiStokRepository(DatabaseSettings.Load()).PetugasAsync();
            var items = petugas.Select(p => new PetugasItem(p.Kode, p.Nama)).ToList();
            combo.ItemsSource = items;
            var user = AppSession.CurrentUser;
            var (kode, terkunci) = PetugasPilihan.Tentukan(petugas, user?.IsAdminUtama == true, user?.UserId ?? "");
            combo.SelectedItem = kode is null ? combo.SelectedItem : items.First(i => i.Kode == kode);
            combo.IsEnabled = !terkunci;
        }
        catch (Exception)
        {
            // Tidak terhubung: Simpan akan menolak karena petugas belum dipilih.
        }
    }

    private sealed record PetugasItem(string Kode, string Nama)
    {
        public override string ToString() => $"{Kode} - {Nama}";
    }

    public async System.Threading.Tasks.Task ReloadAsync()
    {
        await LoadPetugasAsync();
        try
        {
            var settings = DatabaseSettings.Load();
            using var db = SimrsGramedikaDbContextFactory.Create(settings);
            var repo = new FarmasiRepository(db);
            var katalog = settings.AktifkanBatchObat
                ? await repo.GetKatalogPenjualanBatchAsync(settings.PembulatanHargaObat)
                : await repo.GetKatalogPenjualanAsync();
            if (AppSession.CurrentUser is not { } user) return;
            var service = new PenjualanTunaiService(settings, user);
            _menungguVerifikasi = await service.PerluVerifikasiAsync();
            var akun = this.FindControl<ComboBox>("AkunBayarCombo")!;
            akun.IsEnabled = !_menungguVerifikasi;
            akun.ItemsSource = _menungguVerifikasi ? null : await service.AkunAsync();
            this.FindControl<TextBox>("JumlahBayarBox")!.IsEnabled = !_menungguVerifikasi;
            _katalog = katalog.ToList();
            _metode = (await service.MetodeRacikAsync()).ToList();
            this.FindControl<ComboBox>("RacikMetodeCombo")!.ItemsSource = _metode.Select(m => $"{m.Kode} - {m.Nama}").ToList();
            _all = katalog.Select(k => new PenjualanLine(k)).ToList();
            foreach (var line in _all)
                line.PropertyChanged += (_, _) => RecalculateTotals();
            // Katalog baru: racikan yang sedang diisi dibuat ulang agar harga dan stok mengikuti.
            var lama = _racikan.ToList();
            _racikan.Clear();
            foreach (var r in lama) _racikan.Add(BuatRacikan(r.No, r));
        }
        catch (Exception ex)
        {
            _all = new List<PenjualanLine>();
            ShowStatus($"Gagal memuat katalog barang: {ex.Message}", isError: true);
        }

        ApplyFilter();
        RecalculateTotals();
    }

    private void ApplyFilter()
    {
        var keyword = this.FindControl<TextBox>("KeywordBox")!.Text?.Trim();
        IEnumerable<PenjualanLine> query = _all;

        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(x =>
                (x.NamaBarang ?? "").Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                x.KodeBarang.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                x.NoBatch.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                x.NoFaktur.Contains(keyword, StringComparison.OrdinalIgnoreCase));

        this.FindControl<DataGrid>("DataGrid")!.ItemsSource = query.ToList();
        TampilkanItemRacikan();
    }

    private RacikanVm BuatRacikan(int no, RacikanVm? salin = null)
    {
        var vm = new RacikanVm(no, _katalog);
        if (salin is not null)
        {
            vm.Nama = salin.Nama; vm.KdRacik = salin.KdRacik; vm.MetodeNama = salin.MetodeNama;
            vm.JmlRacik = salin.JmlRacik; vm.Aturan = salin.Aturan; vm.Keterangan = salin.Keterangan;
        }
        foreach (var item in vm.Items)
            item.PropertyChanged += (_, _) => { vm.RefreshTotal(); RecalculateTotals(); };
        return vm;
    }

    private RacikanVm? RacikanTerpilih => this.FindControl<DataGrid>("RacikanGrid")!.SelectedItem as RacikanVm;

    private void TampilkanItemRacikan()
    {
        var grid = this.FindControl<DataGrid>("RacikanItemGrid")!;
        var vm = RacikanTerpilih;
        if (vm is null) { grid.ItemsSource = null; return; }
        var keyword = this.FindControl<TextBox>("KeywordBox")!.Text?.Trim();
        IEnumerable<PenjualanLine> query = vm.Items;
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(x => x.Jml > 0 ||
                (x.NamaBarang ?? "").Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                x.KodeBarang.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                x.NoBatch.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                x.NoFaktur.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        grid.ItemsSource = query.ToList();
    }

    private void OnTambahRacikanClick(object? sender, RoutedEventArgs e)
    {
        if (_racikan.Count >= 98) { ShowStatus("Maksimal 98 racikan.", isError: true); return; }
        var vm = BuatRacikan(_racikan.Count + 1);
        vm.Nama = $"Racikan {vm.No}";
        if (_metode.Count > 0) { vm.KdRacik = _metode[0].Kode; vm.MetodeNama = _metode[0].Nama; }
        _racikan.Add(vm);
        this.FindControl<DataGrid>("RacikanGrid")!.SelectedItem = vm;
    }

    private void OnHapusRacikanClick(object? sender, RoutedEventArgs e)
    {
        if (RacikanTerpilih is not { } vm) return;
        _racikan.Remove(vm);
        for (var i = 0; i < _racikan.Count; i++) _racikan[i].No = i + 1;
        this.FindControl<DataGrid>("RacikanGrid")!.ItemsSource = null;
        this.FindControl<DataGrid>("RacikanGrid")!.ItemsSource = _racikan;
        RecalculateTotals();
    }

    private void OnRacikanSelected(object? sender, SelectionChangedEventArgs e)
    {
        var vm = RacikanTerpilih;
        var form = this.FindControl<Grid>("RacikanForm")!;
        form.IsEnabled = vm is not null;
        _sinkron = true;
        this.FindControl<TextBox>("RacikNamaBox")!.Text = vm?.Nama ?? "";
        this.FindControl<TextBox>("RacikJmlBox")!.Text = vm?.JmlRacik.ToString() ?? "";
        this.FindControl<TextBox>("RacikAturanBox")!.Text = vm?.Aturan ?? "";
        this.FindControl<TextBox>("RacikKeteranganBox")!.Text = vm?.Keterangan ?? "";
        var combo = this.FindControl<ComboBox>("RacikMetodeCombo")!;
        combo.SelectedItem = vm is null ? null : _metode.Where(m => m.Kode == vm.KdRacik).Select(m => $"{m.Kode} - {m.Nama}").FirstOrDefault();
        _sinkron = false;
        TampilkanItemRacikan();
    }

    private void OnRacikFormChanged(object? sender, Avalonia.Controls.TextChangedEventArgs e) => SimpanForm();
    private void OnRacikFormSelectionChanged(object? sender, SelectionChangedEventArgs e) => SimpanForm();

    private void SimpanForm()
    {
        if (_sinkron || RacikanTerpilih is not { } vm) return;
        vm.Nama = this.FindControl<TextBox>("RacikNamaBox")!.Text ?? "";
        vm.JmlRacik = int.TryParse(this.FindControl<TextBox>("RacikJmlBox")!.Text, out var n) ? n : 0;
        vm.Aturan = this.FindControl<TextBox>("RacikAturanBox")!.Text ?? "";
        vm.Keterangan = this.FindControl<TextBox>("RacikKeteranganBox")!.Text ?? "";
        var dipilih = this.FindControl<ComboBox>("RacikMetodeCombo")!.SelectedItem as string;
        var m = _metode.FirstOrDefault(x => $"{x.Kode} - {x.Nama}" == dipilih);
        vm.KdRacik = m.Kode ?? ""; vm.MetodeNama = m.Nama ?? "";
    }

    private void OnKeywordChanged(object? sender, Avalonia.Controls.TextChangedEventArgs e) => ApplyFilter();

    private async void OnCariClick(object? sender, RoutedEventArgs e) => await ReloadAsync();

    private void OnCellEditEnded(object? sender, DataGridCellEditEndedEventArgs e) => RecalculateTotals();

    private void OnPaymentFieldChanged(object? sender, Avalonia.Controls.TextChangedEventArgs e) => RecalculateTotals();

    private void RecalculateTotals()
    {
        var grandTotal = _all.Where(l => l.Jml > 0).Sum(l => l.Total) + _racikan.Sum(r => r.Total);
        this.FindControl<TextBlock>("GrandTotalText")!.Text = grandTotal.ToString("N0");

        var ppnPercent = ParseDecimal(this.FindControl<TextBox>("PpnPercentBox")!.Text);
        var ongkosKirim = ParseDecimal(this.FindControl<TextBox>("OngkosKirimBox")!.Text);
        var tagihanPpn = grandTotal + Math.Round(grandTotal * ppnPercent / 100m, 0) + ongkosKirim;
        this.FindControl<TextBlock>("TagihanPpnText")!.Text = tagihanPpn.ToString("N0");

        var jumlahBayar = ParseDecimal(this.FindControl<TextBox>("JumlahBayarBox")!.Text);
        var kembali = jumlahBayar - tagihanPpn;
        this.FindControl<TextBlock>("KembaliText")!.Text = (kembali > 0 ? kembali : 0).ToString("N0");
    }

    private static decimal ParseDecimal(string? text)
        => decimal.TryParse(text, out var v) ? v : 0;

    private async void OnSimpanClick(object? sender, RoutedEventArgs e)
    {
        if (_saving || AppSession.CurrentUser is not { } user || !user.HasPermission(PenjualanTunaiService.Izin)) return;
        var lines = _all.Where(l => l.Jml > 0).ToList();
        var racikanTerisi = _racikan.Where(r => r.Items.Any(i => i.Jml > 0)).ToList();
        if (lines.Count == 0 && racikanTerisi.Count == 0)
        {
            ShowStatus("Isi jumlah (Jml) minimal satu barang terlebih dahulu.", isError: true);
            return;
        }
        if (_racikan.Except(racikanTerisi).FirstOrDefault() is { } kosong)
        {
            ShowStatus($"Racikan {kosong.No} belum ada obatnya. Isi Jml obat atau hapus racikannya.", isError: true);
            return;
        }
        var ganda = lines.Select(l => (l.KodeBarang, l.NoBatch, l.NoFaktur))
            .Concat(racikanTerisi.SelectMany(r => r.Items.Where(i => i.Jml > 0).Select(i => (i.KodeBarang, i.NoBatch, i.NoFaktur))))
            .GroupBy(x => x).FirstOrDefault(g => g.Count() > 1);
        if (ganda is not null)
        {
            ShowStatus($"Obat {ganda.Key.KodeBarang} muncul lebih dari sekali (juga antar racikan). Gabungkan jumlahnya di satu baris.", isError: true);
            return;
        }

        if (this.FindControl<ComboBox>("PetugasCombo")!.SelectedItem is not PetugasItem petugas)
        {
            ShowStatus(AppSession.CurrentUser is { IsAdminUtama: false }
                ? $"Akun {AppSession.CurrentUser.UserId} tidak terdaftar sebagai petugas aktif, transaksi tidak bisa disimpan."
                : "Pilih petugas terlebih dahulu.", isError: true);
            return;
        }

        var catatan = this.FindControl<TextBox>("CatatanBox")!.Text?.Trim();
        if (string.IsNullOrWhiteSpace(catatan))
        {
            ShowStatus("Catatan wajib diisi (jadi keterangan transaksi — kolom NOT NULL di skema legacy).", isError: true);
            return;
        }

        var pasien = this.FindControl<TextBox>("PasienBox")!.Text?.Trim() ?? "";
        var akun = this.FindControl<ComboBox>("AkunBayarCombo")!.SelectedItem as string ?? "";
        if (pasien == "" || (!_menungguVerifikasi && akun == ""))
        {
            ShowStatus(_menungguVerifikasi ? "Isi nomor RM." : "Isi nomor RM dan pilih akun bayar.", isError: true);
            return;
        }
        var diterima = ParseDecimal(this.FindControl<TextBox>("JumlahBayarBox")!.Text);

        _saving = true;
        var button = this.FindControl<Button>("SimpanButton")!;
        button.IsEnabled = false;
        try
        {
            var inputs = lines.Select(l => new PenjualanLineInput(
                l.KodeBarang, l.Jml, l.Harga, l.PtgRp, l.TmbRp + l.EmbRp + l.TslRp, l.NoBatch, l.NoFaktur)).ToList();
            var racikInputs = racikanTerisi.Select(r => new PenjualanRacikanInput(r.Nama, r.KdRacik, r.JmlRacik, r.Aturan, r.Keterangan,
                r.Items.Where(i => i.Jml > 0).Select(i => new PenjualanLineInput(i.KodeBarang, i.Jml, i.Harga, 0, 0, i.NoBatch, i.NoFaktur)).ToList())).ToList();
            var total = lines.Sum(l => l.Total) + racikanTerisi.Sum(r => r.Total);
            var tujuan = _menungguVerifikasi ? " untuk diverifikasi Kasir" : "";
            if (!await Dialogs.ConfirmAsync(this, "Simpan penjualan", $"Catat jual bebas Rp{total:N0} untuk RM {pasien}{tujuan}?")) return;
            var noKeluar = await new PenjualanTunaiService(DatabaseSettings.Load(), user)
                .SimpanAsync(inputs, catatan, petugas.Kode, pasien, "F.A", akun, diterima, _menungguVerifikasi, racikInputs);

            ShowStatus($"Transaksi {noKeluar} tersimpan{tujuan}. Total Rp {total:N0}.", isError: false);
            _racikan.Clear();

            this.FindControl<TextBox>("PasienBox")!.Text = string.Empty;
            this.FindControl<TextBox>("CatatanBox")!.Text = "Jual bebas";
            this.FindControl<TextBox>("JumlahBayarBox")!.Text = "0";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            ShowStatus($"Gagal simpan transaksi: {ex.Message}", isError: true);
        }
        finally { _saving = false; button.IsEnabled = true; }
    }

    private void ShowStatus(string message, bool isError)
    {
        var status = this.FindControl<TextBlock>("StatusText")!;
        status.Foreground = isError ? Avalonia.Media.Brush.Parse("#DC2626") : Avalonia.Media.Brushes.Green;
        status.Text = message;
        status.IsVisible = true;
    }

    private void OnBackClick(object? sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
}
