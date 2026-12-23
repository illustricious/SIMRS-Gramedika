using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using System.Globalization;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Core.Entities;
using SimrsGramedika.Data;
using SimrsGramedika.Data.MenuA;
using SimrsGramedika.UI.Controls;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Registrasi;

public partial class RegistrasiView : UserControl
{
    private RegistrasiListItem? _selected;
    private bool _newMode;
    private bool _savingRegistration;
    private int _doctorFilterVersion;
    private IReadOnlyList<Dokter> _allDoctors = [];
    private RegistrasiPasien? _pasienBaru;
    private RujukanMasukData? _drafRujukan;
    private int _loadVersion;
    private const string KodePoliIgd = "IGDK";

    private static RegistrasiAkses Akses() =>
        new(AppSession.CurrentUser?.IsAdminUtama == true, AppSession.CurrentUser?.HasPermission("edit_registrasi") == true);
    /// <summary>Raised when "Kembali ke Menu" is clicked — MainWindow swaps back to the dashboard.</summary>
    public event EventHandler? BackRequested;

    /// <summary>Raised when "🩺 Periksa" is clicked — MainWindow opens RawatJalanView (the vitals/exam form).</summary>
    public event EventHandler? PeriksaRequested;

    /// <summary>Raised from the grid's right-click patient menu — see Modules/Shared/PatientContextMenu.</summary>
    public event EventHandler<PatientMenuRequest>? PatientMenuRequested;

    public RegistrasiView()
    {
        InitializeComponent();

        this.FindControl<ComboBox>("InputPoliCombo")!.SelectionChanged += async (_, _) => await RefreshScheduledDoctorsAsync();
        this.FindControl<CalendarDatePicker>("InputTanggalPicker")!.PropertyChanged += async (_, e) =>
        {
            if (e.Property == CalendarDatePicker.SelectedDateProperty) await RefreshScheduledDoctorsAsync();
        };

        PatientContextMenu.Attach<RegistrasiListItem>(this.FindControl<DataGrid>("RegistrasiGrid")!,
            row => new(row.NoRawat, row.NoRekamMedis, row.NamaPasien, row.StatusRawat == "Ranap"),
            request => PatientMenuRequested?.Invoke(this, request), PatientMenuKind.Registration, OpenSelectedInput,
            BukaRujukanInternal, BukaRujukanMasuk, HapusDariContext, SetStatusDariContext, SetStatusPoliDariContext,
            BukaRujukanKeluarDariContext, BukaSuratSakitDariContext, GabungNoRawatDariContext);
        this.FindControl<TabItem>("RujukanKeluarTab")!.IsVisible = AppSession.CurrentUser?.HasPermission(RujukanKeluarService.Izin) == true;
        PasangCatatanPasien();
        PasangKlikGanda();

        // Periode defaults to "today" (matches the legacy app's "Registrasi
        // Periksa Hari Ini" screen). An earlier revision defaulted to "all
        // registrations, no date filter" — fine against a handful of dev-seed
        // rows, but against the real production DB (169k+ reg_periksa rows)
        // that meant loading/rendering the entire table on every open, which
        // is what caused the "app lags on every screen" + "looks like no
        // data" reports (it wasn't empty, it just never finished loading).
        // "Cari / Semua" still lets the user widen the range deliberately.
        var today = DateTime.Today;
        this.FindControl<CalendarDatePicker>("PeriodeFromPicker")!.SelectedDate = today;
        this.FindControl<CalendarDatePicker>("PeriodeToPicker")!.SelectedDate = today;
        this.FindControl<CalendarDatePicker>("RujukanKeluarFromPicker")!.SelectedDate = today;
        this.FindControl<CalendarDatePicker>("RujukanKeluarToPicker")!.SelectedDate = today;
    }

    /// <summary>Called by MainWindow each time this page becomes visible.</summary>
    public async System.Threading.Tasks.Task ReloadAsync()
    {
        this.FindControl<ToggleButton>("InputDataToggle")!.IsChecked = false;
        await LoadAsync();
        await LoadInputLookupsAsync();
    }

    private async System.Threading.Tasks.Task LoadInputLookupsAsync()
    {
        var dokterCombo = this.FindControl<ComboBox>("InputDokterCombo")!;
        var poliCombo = this.FindControl<ComboBox>("InputPoliCombo")!;
        var penjabCombo = this.FindControl<ComboBox>("InputPenjabCombo")!;

        try
        {
            using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
            var repo = new RegistrasiRepository(db);

            var dokter = await repo.GetDokterAsync();
            _allDoctors = dokter;
            var poli = await repo.GetPoliklinikAsync();
            var penjab = await repo.GetPenjabAsync();

            dokterCombo.DisplayMemberBinding = new Avalonia.Data.Binding(nameof(Dokter.NamaDokter));
            dokterCombo.ItemsSource = dokter;
            poliCombo.DisplayMemberBinding = new Avalonia.Data.Binding(nameof(Poliklinik.NamaPoli));
            poliCombo.ItemsSource = poli;
            penjabCombo.DisplayMemberBinding = new Avalonia.Data.Binding(nameof(Penjab.NamaPenanggungJawab));
            penjabCombo.ItemsSource = penjab;

            var filterDokter = this.FindControl<ComboBox>("FilterDokterCombo")!;
            var dokterCode = (filterDokter.SelectedItem as Dokter)?.KodeDokter;
            filterDokter.DisplayMemberBinding = new Avalonia.Data.Binding(nameof(Dokter.NamaDokter));
            filterDokter.ItemsSource = dokter.Prepend(new Dokter { NamaDokter = "Semua dokter" }).ToList();
            filterDokter.SelectedItem = dokter.FirstOrDefault(x => x.KodeDokter == dokterCode);
            if (filterDokter.SelectedIndex < 0) filterDokter.SelectedIndex = 0;

            var filterPoli = this.FindControl<ComboBox>("FilterPoliCombo")!;
            var poliCode = (filterPoli.SelectedItem as Poliklinik)?.KodePoli;
            filterPoli.DisplayMemberBinding = new Avalonia.Data.Binding(nameof(Poliklinik.NamaPoli));
            filterPoli.ItemsSource = poli.Prepend(new Poliklinik { NamaPoli = "Semua unit" }).ToList();
            filterPoli.SelectedItem = poli.FirstOrDefault(x => x.KodePoli == poliCode);
            if (filterPoli.SelectedIndex < 0) filterPoli.SelectedIndex = 0;

            if (_selected is { } row) SelectInputLookups(row);
            await RefreshScheduledDoctorsAsync();
        }
        catch (Exception)
        {
            // Not connected — Input Data combos stay empty, Simpan will just fail with a clear message.
        }
    }

    private async void OnSemuaClick(object? sender, RoutedEventArgs e)
    {
        var dokter = this.FindControl<ComboBox>("FilterDokterCombo")!;
        if (dokter.ItemCount > 0) dokter.SelectedIndex = 0;
        var poli = this.FindControl<ComboBox>("FilterPoliCombo")!;
        if (poli.ItemCount > 0) poli.SelectedIndex = 0;
        this.FindControl<TextBox>("KeyWordBox")!.Text = string.Empty;
        await LoadAsync();
    }

    private async void OnSearchClick(object? sender, RoutedEventArgs e) => await LoadAsync();

    private async void OnTabChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not TabControl tabs || e.Source != tabs || !IsLoaded) return;
        var awal = tabs.SelectedIndex == 0;
        this.FindControl<WrapPanel>("RegistrasiActions")!.IsEnabled = awal;
        this.FindControl<ToggleButton>("InputDataToggle")!.IsEnabled = awal;
        this.FindControl<Border>("RegistrasiFilterPanel")!.IsVisible = tabs.SelectedIndex != 2;
        if (!awal) this.FindControl<ToggleButton>("InputDataToggle")!.IsChecked = false;
        await LoadAsync();
    }

    private async System.Threading.Tasks.Task LoadAsync()
    {
        var version = ++_loadVersion;
        TutupCatatan();
        var tab = this.FindControl<TabControl>("RegistrasiTabs")!.SelectedIndex;
        var internalPoli = tab == 1;
        var rujukanKeluar = tab == 2;
        var grid = this.FindControl<DataGrid>("RegistrasiGrid")!;
        var recordCount = this.FindControl<TextBlock>("RecordCountText")!;
        var fromPicker = this.FindControl<CalendarDatePicker>("PeriodeFromPicker")!;
        var toPicker = this.FindControl<CalendarDatePicker>("PeriodeToPicker")!;
        var keyWord = this.FindControl<TextBox>("KeyWordBox")!.Text?.Trim();
        var dokterCode = (this.FindControl<ComboBox>("FilterDokterCombo")!.SelectedItem as Dokter)?.KodeDokter;
        var poliCode = (this.FindControl<ComboBox>("FilterPoliCombo")!.SelectedItem as Poliklinik)?.KodePoli;

        var from = fromPicker.SelectedDate is { } f ? DateOnly.FromDateTime(f.Date) : DateOnly.MinValue;
        var to = toPicker.SelectedDate is { } t ? DateOnly.FromDateTime(t.Date) : DateOnly.FromDateTime(DateTime.Today);

        try
        {
            var settings = DatabaseSettings.Load();
            if (internalPoli)
            {
                var user = AppSession.CurrentUser ?? throw new InvalidOperationException("Sesi pengguna tidak tersedia.");
                var referrals = await new RujukanInternalService(settings, user).DaftarAsync(from, to, dokterCode, poliCode, keyWord);
                if (version != _loadVersion) return;
                this.FindControl<DataGrid>("RujukanInternalGrid")!.ItemsSource = referrals;
                this.FindControl<Button>("CetakRujukanButton")!.IsEnabled = referrals.Count > 0;
                recordCount.Text = $"{referrals.Count} rujukan internal";
                return;
            }
            if (rujukanKeluar)
            {
                var user = AppSession.CurrentUser ?? throw new InvalidOperationException("Sesi pengguna tidak tersedia.");
                var dari = this.FindControl<CalendarDatePicker>("RujukanKeluarFromPicker")!.SelectedDate is { } mulai
                    ? DateOnly.FromDateTime(mulai.Date) : DateOnly.FromDateTime(DateTime.Today);
                var sampai = this.FindControl<CalendarDatePicker>("RujukanKeluarToPicker")!.SelectedDate is { } akhir
                    ? DateOnly.FromDateTime(akhir.Date) : DateOnly.FromDateTime(DateTime.Today);
                var kata = this.FindControl<TextBox>("RujukanKeluarSearchBox")!.Text;
                var referrals = await new RujukanKeluarService(settings, user).CariAsync(dari, sampai, kata);
                if (version != _loadVersion) return;
                this.FindControl<DataGrid>("RujukanKeluarGrid")!.ItemsSource = referrals;
                this.FindControl<TextBlock>("RujukanKeluarCountText")!.Text = $"{referrals.Count} rujukan keluar";
                this.FindControl<Button>("CetakRujukanKeluarButton")!.IsEnabled = referrals.Count > 0;
                this.FindControl<Button>("BukaRujukanKeluarButton")!.IsEnabled = referrals.Count > 0;
                recordCount.Text = $"{referrals.Count} rujukan keluar";
                return;
            }
            using var db = SimrsGramedikaDbContextFactory.Create(settings);
            var repo = new RegistrasiRepository(db);
            // Seperti DlgReg: kunjungan IGD (poli IGDK) hanya tampil di layar IGD.
            var items = (await repo.GetByPeriodeAsync(from, to)).Where(i => i.KodePoli != KodePoliIgd).ToList();
            if (!string.IsNullOrEmpty(dokterCode))
                items = items.Where(i => i.KodeDokter == dokterCode).ToList();
            if (!string.IsNullOrEmpty(poliCode))
                items = items.Where(i => i.KodePoli == poliCode).ToList();

            if (!string.IsNullOrWhiteSpace(keyWord))
            {
                bool Has(string? text) => text?.Contains(keyWord, StringComparison.OrdinalIgnoreCase) ?? false;
                items = items.Where(i => Has(i.NamaPasien) || Has(i.NoRekamMedis) || Has(i.NoRawat) || Has(i.NoReg)
                                       || Has(i.TanggalRegistrasi?.ToString("yyyy-MM-dd")) || Has(i.TanggalRegistrasi?.ToString("dd/MM/yyyy"))
                                       || Has(i.NamaPoli) || Has(i.NamaDokter) || Has(i.PenanggungJawab) || Has(i.AlamatPj)
                                       || Has(i.JenisBayar) || Has(i.HubunganPj) || Has(i.StatusPoli) || Has(i.Status))
                              .ToList();
            }

            if (version != _loadVersion) return;
            grid.ItemsSource = items;
            recordCount.Text = $"{items.Count} registrasi";
        }
        catch (Exception)
        {
            if (version != _loadVersion) return;
            if (internalPoli)
            {
                this.FindControl<DataGrid>("RujukanInternalGrid")!.ItemsSource = Array.Empty<RujukanInternalItem>();
                this.FindControl<Button>("CetakRujukanButton")!.IsEnabled = false;
            }
            else if (rujukanKeluar)
            {
                this.FindControl<DataGrid>("RujukanKeluarGrid")!.ItemsSource = Array.Empty<RujukanKeluarDaftarItem>();
                this.FindControl<Button>("CetakRujukanKeluarButton")!.IsEnabled = false;
                this.FindControl<Button>("BukaRujukanKeluarButton")!.IsEnabled = false;
                this.FindControl<TextBlock>("RujukanKeluarCountText")!.Text = "Data rujukan keluar tidak dapat dimuat";
            }
            else grid.ItemsSource = new List<RegistrasiListItem>();
            recordCount.Text = "Data tidak dapat dimuat; periksa akses dan koneksi";
        }
    }

    private async void OnRegistrasiSelected(object? sender, SelectionChangedEventArgs e)
    {
        _selected = this.FindControl<DataGrid>("RegistrasiGrid")!.SelectedItem as RegistrasiListItem;
        var row = _selected;
        if (row is not null && row.NoRekamMedis != _catatanRm) TutupCatatan();
        if (_newMode && row is null) return;
        SetNewMode(false);
        SetInputText("InputNoRegBox", row?.NoReg);
        SetInputText("InputNoRawatBox", row?.NoRawat);
        this.FindControl<CalendarDatePicker>("InputTanggalPicker")!.SelectedDate = row?.TanggalRegistrasi is { } tanggalReg
            ? tanggalReg.ToDateTime(TimeOnly.MinValue)
            : null;
        SetInputText("InputJamBox", row?.JamRegistrasi?.ToString("HH:mm:ss"));
        SetInputText("InputNoRekamMedisBox", row?.NoRekamMedis);
        SetInputText("InputNamaPasienBox", row?.NamaPasien);
        SetInputText("InputBiayaBox", row?.BiayaReg?.ToString("N0",
            System.Globalization.CultureInfo.GetCultureInfo("id-ID")));
        SetInputText("InputPenanggungJawabBox", row?.PenanggungJawab);
        SetInputText("InputAlamatPjBox", row?.AlamatPj);
        SetInputText("InputHubunganBox", row?.HubunganPj);
        SetInputText("InputStatusDaftarBox", null);
        SetInputText("InputNoKartuBox", null);
        SetInputText("InputAsalRujukanBox", null);

        var status = this.FindControl<TextBlock>("InputStatusText")!;
        status.IsVisible = row is not null;
        if (row is null)
        {
            this.FindControl<ComboBox>("InputDokterCombo")!.SelectedIndex = -1;
            this.FindControl<ComboBox>("InputPoliCombo")!.SelectedIndex = -1;
            this.FindControl<ComboBox>("InputPenjabCombo")!.SelectedIndex = -1;
            return;
        }

        SelectInputLookups(row);
        status.Classes.Remove("error");
        status.Classes.Remove("saved");
        status.Text = $"Mengubah {row.NoRawat} - {row.NamaPasien}";
        if (IsInputOpen) await LoadVisitDetailsAsync(row);
    }

    private bool IsInputOpen => this.FindControl<ToggleButton>("InputDataToggle")!.IsChecked == true;

    private async void OpenSelectedInput(RegistrasiListItem row)
    {
        this.FindControl<ToggleButton>("InputDataToggle")!.IsChecked = true;
        await LoadVisitDetailsAsync(row);
    }

    private async void OnInputDataClick(object? sender, RoutedEventArgs e)
    {
        if (IsInputOpen && _selected is { } row)
            await LoadVisitDetailsAsync(row);
    }

    private async Task LoadVisitDetailsAsync(RegistrasiListItem row)
    {
        try
        {
            using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
            var details = await new RegistrasiRepository(db).GetInputDetailsAsync(row.NoRawat);
            if (!ReferenceEquals(_selected, row)) return;

            SetInputText("InputStatusDaftarBox", details?.StatusPendaftaran);
            SetInputText("InputNoKartuBox", details?.NoKartu);
            SetInputText("InputAsalRujukanBox", details?.AsalRujukan);
        }
        catch (Exception)
        {
            if (ReferenceEquals(_selected, row))
                this.FindControl<TextBlock>("InputStatusText")!.Text =
                    "Status pendaftaran, nomor kartu, dan asal rujukan tidak dapat dimuat.";
        }
    }

    private void SetInputText(string controlName, string? value) =>
        this.FindControl<TextBox>(controlName)!.Text = value ?? string.Empty;


    private void SelectInputLookups(RegistrasiListItem row)
    {
        var dokter = this.FindControl<ComboBox>("InputDokterCombo")!;
        var poli = this.FindControl<ComboBox>("InputPoliCombo")!;
        var penjab = this.FindControl<ComboBox>("InputPenjabCombo")!;
        dokter.SelectedItem = (dokter.ItemsSource as IEnumerable<Dokter>)?.FirstOrDefault(x => x.KodeDokter == row.KodeDokter);
        poli.SelectedItem = (poli.ItemsSource as IEnumerable<Poliklinik>)?.FirstOrDefault(x => x.KodePoli == row.KodePoli);
        penjab.SelectedItem = (penjab.ItemsSource as IEnumerable<Penjab>)?.FirstOrDefault(x => x.KodePenjab == row.KodePj);
    }

    private async Task RefreshScheduledDoctorsAsync()
    {
        var version = ++_doctorFilterVersion;
        var settings = DatabaseSettings.Load();
        var user = AppSession.CurrentUser;
        var poli = this.FindControl<ComboBox>("InputPoliCombo")!.SelectedItem as Poliklinik;
        var tanggal = this.FindControl<CalendarDatePicker>("InputTanggalPicker")!.SelectedDate;
        var dokterCombo = this.FindControl<ComboBox>("InputDokterCombo")!;
        var selectedCode = (dokterCombo.SelectedItem as Dokter)?.KodeDokter;

        if (!settings.JadwalDokterDiRegistrasi || user?.IsAdminUtama == true || !_newMode)
        {
            dokterCombo.ItemsSource = _allDoctors;
            dokterCombo.SelectedItem = _allDoctors.FirstOrDefault(d => d.KodeDokter == selectedCode);
            return;
        }
        if (poli is null || tanggal is null)
        {
            dokterCombo.ItemsSource = Array.Empty<Dokter>();
            dokterCombo.SelectedIndex = -1;
            return;
        }

        try
        {
            using var db = SimrsGramedikaDbContextFactory.Create(settings);
            var repo = new RegistrasiRepository(db);
            var scheduled = await repo.GetDokterTerjadwalAsync(poli.KodePoli, tanggal.Value.Date);
            if (version != _doctorFilterVersion) return;
            dokterCombo.ItemsSource = scheduled;
            dokterCombo.SelectedItem = scheduled.FirstOrDefault(d => d.KodeDokter == selectedCode);
        }
        catch (Exception ex)
        {
            if (version == _doctorFilterVersion)
            {
                dokterCombo.ItemsSource = Array.Empty<Dokter>();
                dokterCombo.SelectedIndex = -1;
                var status = this.FindControl<TextBlock>("InputStatusText")!;
                ShowInputError(status, $"Jadwal dokter tidak dapat dimuat: {ex.Message}");
            }
        }
    }

    private void SetNewMode(bool on)
    {
        _newMode = on;
        _drafRujukan = null;
        _pasienBaru = null;
        this.FindControl<TextBox>("InputNoRekamMedisBox")!.IsReadOnly = !on;
        var tanggalTerkunci = KunciTanggal.Aktif(DatabaseSettings.Load(), AppSession.CurrentUser?.IsAdminUtama == true);
        this.FindControl<CalendarDatePicker>("InputTanggalPicker")!.IsEnabled = on && !tanggalTerkunci;
        this.FindControl<TextBox>("InputJamBox")!.IsReadOnly = !on || tanggalTerkunci;
        this.FindControl<Button>("PilihPasienButton")!.IsEnabled = on;
        this.FindControl<Button>("PasienBaruButton")!.IsEnabled =
            on && AppSession.CurrentUser?.HasPermission(PasienBaruService.Izin) == true;
        UpdateRujukanMasukButton();
        _ = RefreshScheduledDoctorsAsync();
    }

    private void OnBaruClick(object? sender, RoutedEventArgs e)
    {
        _selected = null;
        SetNewMode(true);
        this.FindControl<DataGrid>("RegistrasiGrid")!.SelectedItem = null;
        var now = DateTime.Now;
        this.FindControl<CalendarDatePicker>("InputTanggalPicker")!.SelectedDate = now.Date;
        SetInputText("InputJamBox", now.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
        foreach (var name in new[] { "InputNoRegBox", "InputNoRawatBox", "InputNoRekamMedisBox", "InputNamaPasienBox",
                     "InputBiayaBox", "InputPenanggungJawabBox", "InputAlamatPjBox", "InputHubunganBox", "InputStatusDaftarBox", "InputNoKartuBox", "InputAsalRujukanBox" })
            SetInputText(name, null);
        this.FindControl<ComboBox>("InputDokterCombo")!.SelectedIndex = -1;
        this.FindControl<ComboBox>("InputPoliCombo")!.SelectedIndex = -1;
        this.FindControl<ComboBox>("InputPenjabCombo")!.SelectedIndex = -1;
        this.FindControl<ToggleButton>("InputDataToggle")!.IsChecked = true;
        var status = this.FindControl<TextBlock>("InputStatusText")!;
        status.Classes.Remove("error");
        status.Classes.Remove("saved");
        status.Text = "Registrasi baru: cari pasien atau isi No. Rekam Medik lalu Enter, pilih dokter, unit, dan jenis bayar. No. reg, no. rawat, status, dan biaya diisi otomatis.";
        status.IsVisible = true;
        this.FindControl<TextBox>("InputNoRekamMedisBox")!.Focus();
    }

    private async void OnNoRmLostFocus(object? sender, RoutedEventArgs e) => await LoadPasienBaruAsync();

    private void OnNoRmChanged(object? sender, TextChangedEventArgs e)
    {
        if (!_newMode) return;
        if (_pasienBaru is not null && _pasienBaru.NoRekamMedis == this.FindControl<TextBox>("InputNoRekamMedisBox")!.Text?.Trim()) return;
        _pasienBaru = null;
        _drafRujukan = null;
        SetInputText("InputAsalRujukanBox", null);
        UpdateRujukanMasukButton();
        foreach (var name in new[] { "InputNamaPasienBox", "InputPenanggungJawabBox", "InputHubunganBox", "InputAlamatPjBox", "InputStatusDaftarBox" }) SetInputText(name, null);
        this.FindControl<ComboBox>("InputPenjabCombo")!.SelectedIndex = -1;
    }

    private async void OnPilihPasienClick(object? sender, RoutedEventArgs e)
    {
        if (!_newMode || TopLevel.GetTopLevel(this) is not Window owner) return;
        try
        {
            var queries = new MenuAQueries(DatabaseSettings.Load());
            var row = await SearchPickerDialog.ShowAsync(owner, "Cari pasien", q => queries.CariPasienAsync(q, false),
                r => $"{r.S("no_rkm_medis")}  •  {r.S("nm_pasien")}");
            if (!_newMode || row is null) return;
            SetInputText("InputNoRekamMedisBox", row.S("no_rkm_medis"));
            await LoadPasienBaruAsync();
        }
        catch (Exception ex) { ShowInputError(this.FindControl<TextBlock>("InputStatusText")!, $"Gagal mencari pasien: {ex.Message}"); }
    }

    private async void OnPasienBaruClick(object? sender, RoutedEventArgs e)
    {
        if (!_newMode || TopLevel.GetTopLevel(this) is not Window owner || AppSession.CurrentUser is not { } user) return;
        try
        {
            var noRm = await new Pasien.PasienBaruWindow(new PasienBaruService(DatabaseSettings.Load(), user))
                .ShowDialog<string?>(owner);
            if (!_newMode || string.IsNullOrEmpty(noRm)) return;
            SetInputText("InputNoRekamMedisBox", noRm);
            await LoadPasienBaruAsync();
        }
        catch (Exception ex) { ShowInputError(this.FindControl<TextBlock>("InputStatusText")!, $"Gagal mendaftarkan pasien: {ex.Message}"); }
    }

    private async void OnNoRmKeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key == Avalonia.Input.Key.Enter) await LoadPasienBaruAsync();
    }

    private async System.Threading.Tasks.Task LoadPasienBaruAsync()
    {
        if (!_newMode) return;
        var status = this.FindControl<TextBlock>("InputStatusText")!;
        var rm = this.FindControl<TextBox>("InputNoRekamMedisBox")!.Text?.Trim();
        if (string.IsNullOrEmpty(rm) || _pasienBaru?.NoRekamMedis == rm) return;
        try
        {
            var pasien = await new RegistrasiService(DatabaseSettings.Load()).CariPasienAsync(rm);
            if (!_newMode || this.FindControl<TextBox>("InputNoRekamMedisBox")!.Text?.Trim() != rm) return;
            _pasienBaru = pasien;
            UpdateRujukanMasukButton();
            if (pasien is null)
            {
                SetInputText("InputNamaPasienBox", null);
                ShowInputError(status, $"Pasien {rm} tidak ditemukan. Gunakan tombol Pasien Baru atau layar Pasien untuk mendaftarkannya.");
                return;
            }
            SetInputText("InputNamaPasienBox", $"{pasien.Nama} ({pasien.Umur})");
            SetInputText("InputPenanggungJawabBox", pasien.NamaKeluarga);
            SetInputText("InputHubunganBox", pasien.Keluarga);
            SetInputText("InputAlamatPjBox", pasien.Alamat);
            SetInputText("InputStatusDaftarBox", pasien.StatusDaftar);
            var penjab = this.FindControl<ComboBox>("InputPenjabCombo")!;
            penjab.SelectedItem = (penjab.ItemsSource as IEnumerable<Penjab>)?.FirstOrDefault(x => x.KodePenjab == pasien.KodePenjab);
            status.Classes.Remove("error");
            status.Text = $"Registrasi baru untuk {pasien.Nama}. Lengkapi dokter dan unit lalu Simpan.";
        }
        catch (Exception ex)
        {
            if (_newMode && this.FindControl<TextBox>("InputNoRekamMedisBox")!.Text?.Trim() == rm)
                ShowInputError(status, $"Gagal memuat pasien: {ex.Message}");
        }
    }

    private async void OnInputSimpanClick(object? sender, RoutedEventArgs e)
    {
        if (_savingRegistration) return;
        var status = this.FindControl<TextBlock>("InputStatusText")!;
        var noRekamMedis = this.FindControl<TextBox>("InputNoRekamMedisBox")!.Text?.Trim();
        var poli = this.FindControl<ComboBox>("InputPoliCombo")!.SelectedItem as Poliklinik;
        var penjab = this.FindControl<ComboBox>("InputPenjabCombo")!.SelectedItem as Penjab;
        var dokter = this.FindControl<ComboBox>("InputDokterCombo")!.SelectedItem as Dokter;
        var pj = this.FindControl<TextBox>("InputPenanggungJawabBox")!.Text?.Trim() ?? "";
        var alamat = this.FindControl<TextBox>("InputAlamatPjBox")!.Text?.Trim() ?? "";
        var hubungan = this.FindControl<TextBox>("InputHubunganBox")!.Text?.Trim() ?? "";

        // Simpan untuk registrasi baru, Ganti untuk baris terpilih, seperti Khanza.
        var ganti = sender is Button { Name: "InputGantiButton" };
        if (ganti == _newMode)
        {
            ShowInputError(status, ganti
                ? "Pilih registrasi pada tabel lebih dulu, lalu tekan Ganti."
                : "Registrasi terpilih sudah tersimpan. Tekan Ganti untuk mengubahnya, atau Baru.");
            return;
        }

        if (string.IsNullOrWhiteSpace(noRekamMedis) || dokter is null || poli is null || penjab is null || (!_newMode && _selected is null))
        {
            ShowInputError(status, _newMode
                ? "Isi No. Rekam Medik pasien dan lengkapi dokter, unit, serta jenis bayar."
                : "Pilih pasien pada tabel dan lengkapi dokter, poli, serta jenis bayar.");
            return;
        }

        _savingRegistration = true;
        try
        {
            var service = new RegistrasiService(DatabaseSettings.Load());
            string noRawat;
            if (_newMode)
            {
                if (_pasienBaru?.NoRekamMedis != noRekamMedis) await LoadPasienBaruAsync();
                if (!_newMode || this.FindControl<TextBox>("InputNoRekamMedisBox")!.Text?.Trim() != noRekamMedis || _pasienBaru?.NoRekamMedis != noRekamMedis)
                { ShowInputError(status, "Data pasien berubah atau tidak ditemukan. Pilih kembali pasien."); return; }
                pj = this.FindControl<TextBox>("InputPenanggungJawabBox")!.Text?.Trim() ?? "";
                alamat = this.FindControl<TextBox>("InputAlamatPjBox")!.Text?.Trim() ?? "";
                hubungan = this.FindControl<TextBox>("InputHubunganBox")!.Text?.Trim() ?? "";
                var tanggal = this.FindControl<CalendarDatePicker>("InputTanggalPicker")!.SelectedDate;
                if (tanggal is null || !TimeSpan.TryParseExact((this.FindControl<TextBox>("InputJamBox")!.Text ?? string.Empty).Trim(),
                        [@"hh\:mm\:ss", @"hh\:mm"], CultureInfo.InvariantCulture, out var jam))
                { ShowInputError(status, "Isi tanggal registrasi dan jam dengan format HH:mm atau HH:mm:ss."); return; }
                var waktuRegistrasi = tanggal.Value.Date + jam;
                noRawat = await service.DaftarAsync(new(noRekamMedis, dokter.KodeDokter, poli.KodePoli, penjab.KodePenjab, pj, alamat, hubungan, waktuRegistrasi),
                    Akses(), rujukan: _drafRujukan, pengguna: AppSession.CurrentUser);
                SetNewMode(false);
                await LoadAsync();
                status.Classes.Remove("error");
                status.Classes.Add("saved");
                status.Text = $"Registrasi baru tersimpan - No.Rawat {noRawat}.";
                status.IsVisible = true;
                return;
            }

            noRawat = _selected!.NoRawat;
            await service.UbahAsync(noRawat, noRekamMedis, dokter.KodeDokter, poli.KodePoli, penjab.KodePenjab, pj, alamat, hubungan, Akses());
            await LoadAsync();
            status.Classes.Remove("error");
            status.Classes.Add("saved");
            status.Text = $"Perubahan registrasi {noRawat} tersimpan.";
            status.IsVisible = true;
        }
        catch (Exception ex)
        {
            ShowInputError(status, $"Gagal simpan registrasi: {ex.Message}");
        }
        finally { _savingRegistration = false; }
    }

    private async void OnHapusClick(object? sender, RoutedEventArgs e)
    {
        var status = this.FindControl<TextBlock>("InputStatusText")!;
        if (_selected is not { } row)
        {
            ShowInputError(status, "Pilih registrasi pada tabel yang akan dihapus.");
            return;
        }
        if (!await Dialogs.ConfirmAsync(this, "Hapus Registrasi", $"Hapus registrasi {row.NoRawat} - {row.NamaPasien}?")) return;
        try
        {
            await new RegistrasiService(DatabaseSettings.Load()).HapusAsync(row.NoRawat, Akses());
            _selected = null;
            await LoadAsync();
            status.Classes.Remove("error");
            status.Classes.Add("saved");
            status.Text = $"Registrasi {row.NoRawat} dihapus.";
            status.IsVisible = true;
        }
        catch (Exception ex)
        {
            ShowInputError(status, $"Gagal hapus registrasi: {ex.Message}");
        }
    }

    private async void GabungNoRawatDariContext(RegistrasiListItem row)
    {
        _selected = row;
        this.FindControl<DataGrid>("RegistrasiGrid")!.SelectedItem = row;
        var status = this.FindControl<TextBlock>("InputStatusText")!;
        try
        {
            if (AppSession.CurrentUser is not { } user) return;
            var hasil = await RegistrasiGabungDialog.TampilkanAsync(this, new RegistrasiGabungService(DatabaseSettings.Load(), user), row.NoRawat, row.NamaPasien);
            if (hasil is null) return;
            _selected = null;
            await LoadAsync();
            status.Classes.Remove("error");
            status.Classes.Add("saved");
            status.Text = $"{row.NoRawat} digabung ke {hasil}.";
            status.IsVisible = true;
        }
        catch (Exception ex)
        {
            ShowInputError(status, $"Gagal gabung nomor rawat: {ex.Message}");
        }
    }

    private void HapusDariContext(RegistrasiListItem row)
    {
        _selected = row;
        this.FindControl<DataGrid>("RegistrasiGrid")!.SelectedItem = row;
        OnHapusClick(this, new RoutedEventArgs());
    }

    private async void SetStatusDariContext(RegistrasiListItem row, string statusBaru)
    {
        _selected = row;
        this.FindControl<DataGrid>("RegistrasiGrid")!.SelectedItem = row;
        if (statusBaru == "Batal" && !await Dialogs.ConfirmAsync(this, "Batalkan Pemeriksaan",
            $"Batalkan pemeriksaan {row.NoRawat} - {row.NamaPasien}? Biaya registrasi akan menjadi Rp0.")) return;
        if (statusBaru == "Meninggal" && !await Dialogs.ConfirmAsync(this, "Status Meninggal",
            $"Tandai {row.NoRawat} - {row.NamaPasien} sebagai meninggal?")) return;

        // Khanza membuka formulir lanjutan; yang belum ada di aplikasi ini disebutkan kepada petugas.
        var lanjutan = statusBaru switch
        {
            "Dirujuk" when AppSession.CurrentUser?.HasPermission(RujukanKeluarService.Izin) != true =>
                " Data rujukan keluar perlu diisi oleh akun berhak Rujukan Keluar.",
            "Meninggal" when AppSession.CurrentUser?.HasPermission(PasienMeninggalService.Izin) != true =>
                " Data pasien meninggal perlu diisi oleh akun berhak Pasien Meninggal.",
            _ => "",
        };
        var tersimpan = await TerapkanStatusAsync(row,
            service => service.SetStatusAsync(row.NoRawat, statusBaru, Akses()),
            $"Status {row.NoRawat} diperbarui menjadi {statusBaru}.{lanjutan}");
        // Seperti DlgReg, "Dirawat" langsung membuka Kamar Inap.
        if (tersimpan && statusBaru == "Dirawat" && AppSession.CurrentUser?.HasPermission("kamar_inap") == true)
            PatientMenuRequested?.Invoke(this,
                new(row.NoRawat, row.NoRekamMedis, row.NamaPasien, PatientMenuAction.KamarInap));
        if (tersimpan && statusBaru == "Meninggal") await IsiPasienMeninggalAsync(row);
        if (tersimpan && statusBaru == "Dirujuk") await IsiRujukanKeluarAsync(row, ubahStatus: false);
    }

    private async void BukaSuratSakitDariContext(RegistrasiListItem row)
    {
        _selected = row;
        this.FindControl<DataGrid>("RegistrasiGrid")!.SelectedItem = row;
        if (AppSession.CurrentUser is not { } user || !user.HasPermission(SuratSakitService.Izin)) return;
        var status = this.FindControl<TextBlock>("InputStatusText")!;
        try
        {
            var form = new SuratSakitWindow(new SuratSakitService(DatabaseSettings.Load(), user), row.NoRawat, row.NamaPasien);
            if (!await form.ShowForAsync(this)) return;
            status.Classes.Remove("error");
            status.Classes.Add("saved");
            status.Text = $"Surat sakit {row.NamaPasien} tersimpan.";
            status.IsVisible = true;
        }
        catch (Exception ex) { ShowInputError(status, $"Gagal membuka surat sakit: {ex.Message}"); }
    }

    private async void BukaRujukanKeluarDariContext(RegistrasiListItem row)
    {
        _selected = row;
        this.FindControl<DataGrid>("RegistrasiGrid")!.SelectedItem = row;
        await IsiRujukanKeluarAsync(row, ubahStatus: row.Status != "Dirujuk" && row.StatusRawat != "Ranap");
    }

    /// <summary>
    /// Khanza menandai kunjungan "Dirujuk" saat formulir dibuka; di sini status baru diubah setelah rujukan tersimpan.
    /// </summary>
    private async Task IsiRujukanKeluarAsync(RegistrasiListItem row, bool ubahStatus)
    {
        if (AppSession.CurrentUser is not { } user || !user.HasPermission(RujukanKeluarService.Izin)) return;
        var status = this.FindControl<TextBlock>("InputStatusText")!;
        try
        {
            var dokter = (this.FindControl<ComboBox>("InputDokterCombo")!.ItemsSource as IEnumerable<Dokter>)?.ToList() ?? [];
            var form = new RujukanKeluarWindow(new RujukanKeluarService(DatabaseSettings.Load(), user),
                row.NoRawat, row.NamaPasien, dokter, row.KodeDokter);
            var tersimpan = await form.ShowForAsync(this);
            if (!tersimpan && !ubahStatus && row.Status == "Dirujuk") return;
            if (tersimpan && ubahStatus && (user.HasPermission("edit_registrasi") || user.IsAdminUtama))
            {
                // Rujukan sudah tersimpan; penolakan perubahan status ditampilkan oleh TerapkanStatusAsync.
                await TerapkanStatusAsync(row, service => service.SetStatusAsync(row.NoRawat, "Dirujuk", Akses()),
                    $"Rujukan keluar {row.NamaPasien} tersimpan dan status diperbarui menjadi Dirujuk.");
                return;
            }
            status.Classes.Remove("error");
            status.Classes.Remove("saved");
            if (tersimpan) status.Classes.Add("saved");
            status.Text = tersimpan
                ? $"Rujukan keluar {row.NamaPasien} tersimpan."
                : $"Data rujukan keluar {row.NoRawat} tidak diubah.";
            status.IsVisible = true;
        }
        catch (Exception ex) { ShowInputError(status, $"Gagal membuka rujukan keluar: {ex.Message}"); }
    }

    private async Task IsiPasienMeninggalAsync(RegistrasiListItem row)
    {
        if (AppSession.CurrentUser is not { } user || !user.HasPermission(PasienMeninggalService.Izin)) return;
        var status = this.FindControl<TextBlock>("InputStatusText")!;
        try
        {
            var dokter = (this.FindControl<ComboBox>("InputDokterCombo")!.ItemsSource as IEnumerable<Dokter>)?.ToList() ?? [];
            var form = new Pasien.PasienMeninggalWindow(new PasienMeninggalService(DatabaseSettings.Load(), user),
                row.NoRekamMedis, row.NamaPasien, dokter, row.KodeDokter);
            var tersimpan = await form.ShowForAsync(this);
            status.Classes.Remove("error");
            status.Classes.Remove("saved");
            if (tersimpan) status.Classes.Add("saved");
            status.Text = tersimpan
                ? $"Data meninggal {row.NamaPasien} tersimpan."
                : $"Status {row.NoRawat} sudah Meninggal, tetapi data kematian belum disimpan.";
            status.IsVisible = true;
        }
        catch (Exception ex) { ShowInputError(status, $"Gagal membuka data pasien meninggal: {ex.Message}"); }
    }

    private async void SetStatusPoliDariContext(RegistrasiListItem row, string statusPoli) =>
        await TerapkanStatusAsync(row, service => service.SetStatusPoliAsync(row.NoRawat, statusPoli, Akses()),
            $"Status poli {row.NoRawat} diperbarui menjadi {statusPoli}.");

    private async Task<bool> TerapkanStatusAsync(RegistrasiListItem row, Func<RegistrasiService, Task> ubah, string berhasil)
    {
        var status = this.FindControl<TextBlock>("InputStatusText")!;
        _selected = row;
        this.FindControl<DataGrid>("RegistrasiGrid")!.SelectedItem = row;
        try
        {
            await ubah(new RegistrasiService(DatabaseSettings.Load()));
            _selected = null;
            await LoadAsync();
            status.Classes.Remove("error");
            status.Classes.Add("saved");
            status.Text = berhasil;
            status.IsVisible = true;
            return true;
        }
        catch (Exception ex)
        {
            ShowInputError(status, $"Gagal mengubah status registrasi: {ex.Message}");
            return false;
        }
    }

    private static void ShowInputError(TextBlock block, string message)
    {
        block.Classes.Remove("saved");
        block.Classes.Add("error");
        block.Text = message;
        block.IsVisible = true;
    }

    private void OnBackClick(object? sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);

    private void OnPeriksaClick(object? sender, RoutedEventArgs e) => PeriksaRequested?.Invoke(this, EventArgs.Empty);

    private async void OnCetakClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            string path;
            if (ReferenceEquals(sender, this.FindControl<Button>("CetakRujukanButton")))
            {
                if (this.FindControl<DataGrid>("RujukanInternalGrid")!.ItemsSource is not IReadOnlyList<RujukanInternalItem> { Count: > 0 } referrals) return;
                path = RegistrasiReport.GenerateRujukanPdf(referrals, await KopInstansi.MuatAsync(DatabaseSettings.Load()));
            }
            else
            {
                if (this.FindControl<DataGrid>("RegistrasiGrid")!.ItemsSource is not IReadOnlyList<RegistrasiListItem> { Count: > 0 } items)
                {
                    await Dialogs.InfoAsync(this, "Cetak Registrasi", "Tidak ada data untuk dicetak.");
                    return;
                }
                var settings = DatabaseSettings.Load();
                var rows = await RegistrasiCetakRow.MuatAsync(settings, items.Select(i => i.NoRawat).ToList());
                path = RegistrasiReport.GenerateRegistrasiPdf(rows, await KopInstansi.MuatAsync(settings));
            }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            await Dialogs.InfoAsync(this, "Gagal Cetak", $"Gagal membuat atau membuka PDF: {ex.Message}");
        }
    }


}
