using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Kepegawaian;
using SimrsGramedika.Data.Master;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _clockTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private AuthenticatedUser? _user;
    private bool _pemeriksaanFromTindakan;

    public MainWindow() : this(null)
    {
    }

    public MainWindow(AuthenticatedUser? user)
    {
        InitializeComponent();
        if (OperatingSystem.IsMacOS())
        {
            WindowDecorations = WindowDecorations.Full;
            ExtendClientAreaToDecorationsHint = false;
            TitleBar.IsVisible = false;
        }
        _user = user;
        AppSession.CurrentUser = user;
        if (OperatingSystem.IsMacOS()) NativeMenu.SetMenu(this, BuildMacMenu());

        var loginLabel = this.FindControl<TextBlock>("LoggedInUserText");
        if (loginLabel is not null)
        {
            loginLabel.Text = user is null
                ? "Login sebagai: (belum terhubung)"
                : $"Login sebagai: {user.DisplayName}";
        }

        _clockTimer.Tick += (_, _) => UpdateClock();
        _clockTimer.Start();
        Closed += (_, _) => _clockTimer.Stop();
        UpdateClock();

        ThemePicker.Content = $"Tema: {Appearance.Name(Application.Current?.RequestedThemeVariant)}";

        if (user is not null)
        {
            SetupMenuCategoryCombo(user);
        }

        this.FindControl<ContentControl>("PageHost")!.PropertyChanged += (_, args) =>
        {
            if (args.Property == ContentControl.ContentProperty) UpdateShortcutAppearance();
        };
        ShowPage(Page.Menu);
    }

    private void UpdateClock()
    {
        var clock = this.FindControl<TextBlock>("ClockText");
        if (clock is not null)
        {
            clock.Text = DateTime.Now.ToString("dddd, dd MMMM yyyy HH:mm:ss", System.Globalization.CultureInfo.GetCultureInfo("id-ID"));
        }
    }

    private void OnThemeClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string name }) ApplyTheme(name);
    }

    private void ApplyTheme(string name)
    {
        if (Application.Current is not { } app) return;
        app.RequestedThemeVariant = Appearance.Variant(name);
        ThemePicker.Content = $"Tema: {name}";
        Appearance.Save(name);
    }

    internal NativeMenu BuildMacMenu()
    {
        var bar = new NativeMenu();
        void Add(string title, ContextMenu menu) => bar.Items.Add(new NativeMenuItem(title) { Menu = ToNative(menu.Items) });
        Add("Program", BuildProgramMenu());
        Add("Presensi Pegawai", BuildPresensiMenu());
        Add("Informasi", BuildInformasiMenu());
        Add("Anjungan & Antrian", BuildAntrianMenu());
        var about = new NativeMenuItem("Tentang Program");
        about.Click += (_, _) => OpenAbout();
        var help = new NativeMenu();
        help.Items.Add(about);
        bar.Items.Add(new NativeMenuItem("Bantuan") { Menu = help });
        var themes = new NativeMenu();
        foreach (var name in new[] { "Gramedika", "Hijau", "Pink", "Gelap" })
        {
            var theme = new NativeMenuItem(name);
            theme.Click += (_, _) => ApplyTheme(name);
            themes.Items.Add(theme);
        }
        bar.Items.Add(new NativeMenuItem("Tema") { Menu = themes });
        return bar;
    }

    private static NativeMenu ToNative(IEnumerable<object?> items)
    {
        var menu = new NativeMenu();
        foreach (var entry in items)
        {
            if (entry is Separator) menu.Items.Add(new NativeMenuItemSeparator());
            else if (entry is MenuItem item)
            {
                var title = item.Header?.ToString() ?? "";
                if (title.Contains(' ') && title.Split(' ', 2)[0].Any(c => c > 127))
                    title = title.Split(' ', 2)[1];
                var native = new NativeMenuItem(title) { IsEnabled = item.IsEnabled };
                if (item.Items.Count > 0) native.Menu = ToNative(item.Items);
                else native.Click += (_, _) => item.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
                menu.Items.Add(native);
            }
        }
        return menu;
    }

    private void OnMenuShortcutClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ShowPage(Page.Menu);
    }

    /// <summary>
    /// The dashboard and feature views share the same window.
    /// </summary>
    private enum Page { Menu, Feature }

    private void ShowPage(Page page)
    {
        var menu = this.FindControl<Grid>("MenuPanel")!;
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        menu.IsVisible = page == Page.Menu;
        pageHost.IsVisible = page == Page.Feature;
        UpdateShortcutAppearance();
    }

    private void UpdateShortcutAppearance()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;
        var module = pageHost.IsVisible ? pageHost.Content?.GetType().Namespace : null;
        var active = module switch
        {
            "SimrsGramedika.UI.Modules.Registrasi" => "Registrasi",
            "SimrsGramedika.UI.Modules.Igd" => "IGD/UGD",
            "SimrsGramedika.UI.Modules.Laboratorium" => "Laboratorium",
            "SimrsGramedika.UI.Modules.Radiologi" => "Radiologi",
            "SimrsGramedika.UI.Modules.Farmasi" => "Farmasi",
            "SimrsGramedika.UI.Modules.RawatInap" => "Rawat Inap",
            "SimrsGramedika.UI.Modules.RawatJalan" => "Rawat Jalan",
            _ => pageHost.IsVisible ? null : "Menu Utama",
        };
        pageHost.Classes.Set("biruTegas", (active is not null and not "Menu Utama") ||
            module is "SimrsGramedika.UI.Modules.Informasi" or "SimrsGramedika.UI.Modules.About");
        foreach (var button in this.FindControl<WrapPanel>("FeatureShortcuts")!.Children.OfType<Button>())
            button.Classes.Set("current", active is not null && Equals(button.Tag, active));
    }


    private void SetupMenuCategoryCombo(AuthenticatedUser user)
    {
        var combo = this.FindControl<ComboBox>("MenuCategoryCombo")!;
        combo.ItemsSource = LegacyMenuCatalog.Categories;
        combo.SelectedIndex = 0;
        combo.SelectionChanged += (_, _) => BuildDashboard();
        this.FindControl<TextBox>("MenuSearchBox")!.TextChanged += (_, _) => BuildDashboard();
        this.FindControl<ScrollViewer>("DashboardScroll")!.SizeChanged += (_, _) => LayoutDashboardTiles();

        BuildDashboard();
    }

    private void BuildDashboard()
    {
        var panel = this.FindControl<UniformGrid>("DashboardPanel");
        var combo = this.FindControl<ComboBox>("MenuCategoryCombo");
        if (panel is null || combo is null || combo.SelectedIndex < 0) return;

        panel.Children.Clear();

        // Legacy frmUtama TCari: a search term looks across every category.
        var cari = this.FindControl<TextBox>("MenuSearchBox")?.Text?.Trim() ?? "";
        var source = cari.Length == 0
            ? LegacyMenuCatalog.Tiles[combo.SelectedIndex].Select(t => (t.Key, t.Label, Category: combo.SelectedIndex))
            : LegacyMenuCatalog.Tiles.SelectMany((tiles, category) => tiles.Select(t => (t.Key, t.Label, Category: category)))
                .Where(t => t.Label.Contains(cari, StringComparison.OrdinalIgnoreCase))
                .DistinctBy(t => t.Key);

        var shown = 0;
        foreach (var (key, label, category) in source)
        {
            // Same per-user hak akses filter as legacy frmUtama (akses.getXxx()).
            if (_user is not null && !LegacyTilePermissions.CanSeeTile(_user, key)) continue;
            shown++;

            var icon = DashboardIcons.Create(category, key);
            var caption = new TextBlock
            {
                Text = label, TextWrapping = TextWrapping.Wrap,
            };
            var tileBody = new StackPanel
            {
                Spacing = 8,
                Margin = new Thickness(12),
                Children = { icon, caption },
            };
            var button = new Button
            {
                Classes = { "menuTile" },
                Content = tileBody,
            };
            Avalonia.Automation.AutomationProperties.SetName(button, label);
            button.Click += (_, _) => OnLegacyTileClick(key, label);
            panel.Children.Add(button);
        }

        this.FindControl<TextBlock>("MenuCountText")!.Text = $"{shown} menu";
        var empty = this.FindControl<TextBlock>("EmptyMenuText")!;
        empty.Text = cari.Length > 0 ? "Tidak ada menu yang cocok dengan pencarian." : "Tidak ada menu yang bisa diakses di kategori ini.";
        empty.IsVisible = shown == 0;

        LayoutDashboardTiles();
    }

    private void LayoutDashboardTiles()
    {
        var panel = this.FindControl<UniformGrid>("DashboardPanel");
        var scroll = this.FindControl<ScrollViewer>("DashboardScroll");
        if (panel is null || scroll is null || scroll.Bounds.Width <= 0) return;
        panel.Columns = Math.Clamp((int)(scroll.Bounds.Width / 188), 2, 7);
    }

    /// <summary>
    /// Routes a legacy Menu Utama tile (by legacy button field name) to the screen
    /// that exists for it; everything else is a placeholder for now.
    /// </summary>
    private string _tileReferensi = "";

    private async void OnLegacyTileClick(string key, string label)
    {
        _tileReferensi = key;
        switch (key)
        {
            case "btnAnalisaKamar": await OpenMenuAInformasiAsync(false); return;
            case "BtnJadwal": await OpenMenuAInformasiAsync(true); return;
            case "btnBookingPeriksa": await OpenBookingMenuAAsync("Booking Periksa"); return;
            case "btnBookingRegistrasi": await OpenBookingMenuAAsync("Booking Registrasi"); return;
            case "btnBookingMCUPerusahaan": await OpenBookingMenuAAsync("Booking MCU Perusahaan"); return;
            case "BtnDpjp": await OpenRanapMenuAsync("DPJP Ranap"); return;
            case "btnRanap": await OpenRanapMenuAsync("Tindakan Ranap"); return;
            case "btnTagihanOperasi": await OpenRanapMenuAsync("Operasi/VK"); return;
            case "btnRujukPasien": await OpenRanapMenuAsync("Rujukan Keluar"); return;
            case "btnRujukMasuk": await OpenRanapMenuAsync("Rujukan Masuk"); return;
            case "btnBeriObat": await OpenRanapMenuAsync("Beri Obat/BHP"); return;
            case "btnKonsultasiMedik":
            case "btnKonsultasiPerawat":
            case "btnPelayananInformasiObat":
                await OpenPageAsync(new Modules.RekamMedis.KomunikasiView(SimrsGramedika.Data.KomunikasiKatalog.Cari(key)!, _user!)); return;
            case "btnSKDPBPJS":
                await OpenPageAsync(new Modules.RekamMedis.SuratKontrolView(_user!)); return;
            case "btnRekonsiliasiObat":
                await OpenPageAsync(new Modules.RekamMedis.RekonsiliasiObatView(_user!)); return;
            case "btnRegistrasi": await OpenRegistrasiAsync(); return;
            case "btnIGD": await OpenIgdAsync(); return;
            case "btnRalan": await OpenTindakanRalanAsync(); return;
            case "btnKamarInap": await OpenRawatInapAsync(); return;
            case "btnPasien": await OpenPasienAsync(); return;
            case "btnKasir": await OpenKasirAsync(); return;

            case "btnPermintaanLab": await OpenLabTileAsync(Modules.Laboratorium.LabAction.PermintaanPk); return;
            case "btnPermintaanLabPA": await OpenLabTileAsync(Modules.Laboratorium.LabAction.PermintaanPa); return;
            case "btnPermintaanLabMB": await OpenLabTileAsync(Modules.Laboratorium.LabAction.PermintaanMb); return;
            case "btnLaboratorium": await OpenLabTileAsync(Modules.Laboratorium.LabAction.PeriksaPk); return;
            case "btnLaboratoriumPA": await OpenLabTileAsync(Modules.Laboratorium.LabAction.PeriksaPa); return;
            case "btnLaboratoriumMB": await OpenLabTileAsync(Modules.Laboratorium.LabAction.PeriksaMb); return;

            case "btnPermintaanRadiologi": await OpenRadiologiTileAsync(Modules.Radiologi.RadiologiAction.Permintaan); return;
            case "btnPeriksaRadiologi": await OpenRadiologiTileAsync(Modules.Radiologi.RadiologiAction.Periksa); return;

            case "btnPenjualan": await OpenFarmasiTileAsync(Modules.Farmasi.FarmasiAction.InputPenjualan); return;
            case "btnDaftarPermintaanResep": await OpenFarmasiTileAsync(Modules.Farmasi.FarmasiAction.DaftarResepDokter); return;
            case "btnResepObat": await OpenFarmasiTileAsync(Modules.Farmasi.FarmasiAction.NoResep); return;

            // [B] Tindakan & Obat via Barcode, Lab Kesehatan Lingkungan
            case "btnBarcodeRalan": await OpenPageAsync(new Modules.Barcode.BarcodeView(ranap: false)); return;
            case "btnBarcodeRanap": await OpenPageAsync(new Modules.Barcode.BarcodeView(ranap: true)); return;
            case "btnLabKeslingPelanggan": await OpenPageAsync(new Modules.Shared.MasterView(SimrsGramedika.Data.LabKesling.LabKeslingMasters.Pelanggan)); return;
            case "btnLabKeslingSampelBakuMutu": await OpenPageAsync(new Modules.Shared.MasterView(SimrsGramedika.Data.LabKesling.LabKeslingMasters.Sampel)); return;
            case "btnLabKeslingParameterPengujian": await OpenPageAsync(new Modules.Shared.MasterView(SimrsGramedika.Data.LabKesling.LabKeslingMasters.Parameter)); return;
            case "btnLabKeslingNilaiNormalBakuMutu": await OpenPageAsync(new Modules.Shared.MasterView(SimrsGramedika.Data.LabKesling.LabKeslingMasters.NilaiNormal)); return;
            case "btnLabKeslingPermintaanPengujianSampel": await OpenStageAsync(Modules.LabKesling.LabKeslingStage.Permintaan); return;
            case "btnLabKeslingPengujianSampelTidakDapatDilayani": await OpenStageAsync(Modules.LabKesling.LabKeslingStage.TidakDilayani); return;
            case "btnLabKeslingPengujianSampelDapatDilayani": await OpenStageAsync(Modules.LabKesling.LabKeslingStage.Dilayani); return;
            case "btnLabKeslingPenugasanPengujianSampel": await OpenStageAsync(Modules.LabKesling.LabKeslingStage.Penugasan); return;
            case "btnLabKeslingHasilPengujianSampel": await OpenStageAsync(Modules.LabKesling.LabKeslingStage.Hasil); return;
            case "btnLabKeslingVerifikasiPengujianSampel": await OpenStageAsync(Modules.LabKesling.LabKeslingStage.Verifikasi); return;
            case "btnLabKeslingValidasiPengujianSampel": await OpenStageAsync(Modules.LabKesling.LabKeslingStage.Validasi); return;
            case "btnLabKeslingRekapPelayanan": await OpenStageAsync(Modules.LabKesling.LabKeslingStage.RekapPelayanan); return;
            case "btnLabKeslingPembyaranPengujianSampel": await OpenStageAsync(Modules.LabKesling.LabKeslingStage.Pembayaran); return;
            case "btnLabKeslingRekapPembayaran": await OpenStageAsync(Modules.LabKesling.LabKeslingStage.RekapPembayaran); return;

            case "btnSetupAplikasi": await OpenPengaturanAsync(); return;
            case "btnDisplay": await OpenPageAsync(new Modules.Pengaturan.MenuUDisplayView(apotek: false)); return;
            case "btnDisplayApotek": await OpenPageAsync(new Modules.Pengaturan.MenuUDisplayView(apotek: true)); return;
            case "btnPasswordAsuransi": await OpenPageAsync(new Modules.Pengaturan.MenuUKredensialView(eksekutif: false)); return;
            case "btnEEksekutif":
                if (await RequireAdminUtamaAsync(label))
                    await OpenPageAsync(new Modules.Pengaturan.MenuUKredensialView(eksekutif: true));
                return;
            case "btnVakum":
                if (await RequireAdminUtamaAsync(label))
                    await OpenPageAsync(new Modules.Pengaturan.MenuUVakumView());
                return;
            case LegacyTilePermissions.DatabaseBackupTile:
                if (_user is not null && ReferenceEquals(_user, AppSession.CurrentUser))
                    await OpenPageAsync(new Modules.Pengaturan.DatabaseBackupView());
                return;
            case "btnUser":
            {
                if (!await RequireAdminUtamaAsync(label)) return;
                var v = new Modules.Akun.ManajemenUserView();
                v.BackRequested += (_, _) => ShowPage(Page.Menu);
                await OpenFeatureAsync(v, v.ReloadAsync);
                return;
            }
            case "btnAdmin":
            {
                if (!await RequireAdminUtamaAsync(label)) return;
                var v = new Modules.Akun.AdminView();
                v.BackRequested += (_, _) => ShowPage(Page.Menu);
                await OpenFeatureAsync(v, v.ReloadAsync);
                return;
            }
            case "btnTracker":
            {
                var v = new Modules.Akun.TrackerLoginView();
                v.BackRequested += (_, _) => ShowPage(Page.Menu);
                await OpenFeatureAsync(v, v.ReloadAsync);
                return;
            }

            // [C] Presensi, Manajemen & Penggajian Pegawai (most tiles are data — see MenuCSpecs below)
            case "btnPemesanan": await OpenPageAsync(new Modules.Farmasi.PenerimaanView()); return;
            case "btnPembelian": await OpenPageAsync(new Modules.Farmasi.PembelianView()); return;
            case "btnHibahObatBHP": await OpenPageAsync(new Modules.Farmasi.HibahObatView()); return;
            case "btnPiutangLainLain" when _user is not null: await OpenPageAsync(new Modules.Keuangan.PiutangUangView(_user, 0)); return;
            case "btnPiutangPeminjamanUangBelumLunas" when _user is not null: await OpenPageAsync(new Modules.Keuangan.PiutangUangView(_user, 1)); return;
            case "btnBayarPiutangLainLain" when _user is not null: await OpenPageAsync(new Modules.Keuangan.PiutangUangView(_user, 2)); return;
            case "btnPenagihanPiutangPasien" when _user is not null: await OpenPageAsync(new Modules.Keuangan.PenagihanPiutangView(_user)); return;
            case "btnPengadaanAset" when _user is not null: await OpenPageAsync(new Modules.Inventaris.AsetPengadaanView(_user, Data.Inventaris.JenisPengadaanAset.Pembelian)); return;
            case "btnPenerimaanAset" when _user is not null: await OpenPageAsync(new Modules.Inventaris.AsetPengadaanView(_user, Data.Inventaris.JenisPengadaanAset.Penerimaan)); return;
            case "btnHibahAsetInventaris" when _user is not null: await OpenPageAsync(new Modules.Inventaris.AsetPengadaanView(_user, Data.Inventaris.JenisPengadaanAset.Hibah)); return;
            case "btnSirkulasiInventarisCSSD" when _user is not null: await OpenPageAsync(new Modules.Inventaris.CssdSirkulasiView(_user)); return;
            case "btnUTDDonorDarah" when _user is not null: await OpenPageAsync(new Modules.Utd.UtdDonorView(_user, 0)); return;
            case "btnUTDCekalDarah" when _user is not null: await OpenPageAsync(new Modules.Utd.UtdDonorView(_user, 1)); return;
            case "btnUTDPemisahanDarah" when _user is not null: await OpenPageAsync(new Modules.Utd.UtdDonorView(_user, 2)); return;
            case "btnUTDMedisRusak" when _user is not null: await OpenPageAsync(new Modules.Utd.UtdRusakView(_user, true)); return;
            case "btnUTDPenunjangRusak" when _user is not null: await OpenPageAsync(new Modules.Utd.UtdRusakView(_user, false)); return;
            case "btnUTDPenyerahanDarah" when _user is not null: await OpenPageAsync(new Modules.Utd.UtdPenyerahanView(_user)); return;
            case "btnPiutangBelumLunas" when _user is not null: await OpenPageAsync(new Modules.Keuangan.PiutangBelumLunasView(_user)); return;
            case "btnPengeluaran" when _user is not null: await OpenPageAsync(new Modules.Keuangan.KasHarianView(_user, Data.Keuangan.JenisKasHarian.Pengeluaran)); return;
            case "btnPemasukanLain" when _user is not null: await OpenPageAsync(new Modules.Keuangan.KasHarianView(_user, Data.Keuangan.JenisKasHarian.Pemasukan)); return;
            case "btnReturPiutang" when _user is not null: await OpenPageAsync(new Modules.Farmasi.ReturPiutangObatView(_user)); return;
            case "btnLahir": await OpenPageAsync(new Modules.RekamMedis.KelahiranBayiView()); return;
            case "btnPenggajian": await OpenPageAsync(new Modules.Kepegawaian.PenggajianView()); return;
            case "btnSKPPenilaianPegawai": await OpenPageAsync(new Modules.Kepegawaian.SkpPenilaianView()); return;
            case "btnSKPRekapitulasiPenilaian": await OpenPageAsync(new Modules.Kepegawaian.SkpRekapView()); return;
            case "btnPegawai":
            {
                var v = new Modules.Kepegawaian.PetugasView();
                v.BackRequested += (_, _) => ShowPage(Page.Menu);
                await OpenFeatureAsync(v, v.ReloadAsync);
                return;
            }

            // Our own report screens (kunjungan/pendapatan/penjualan farmasi) have no 1:1 legacy tile; hang the menu here.
            case "btnLaporanBulananIRJ": await OpenLaporanMenuAsync(); return;
            case "btnKedatanganPasienPerJam":
                await OpenPageAsync(new Modules.Shared.ReportView(SimrsGramedika.Data.Master.VisitReportSpecs.HourlyArrivals));
                return;
            case "btnSensusHarianPoli":
                await OpenPageAsync(new Modules.Shared.ReportView(SimrsGramedika.Data.Master.VisitReportSpecs.DailyClinicCensus));
                return;
            case "btnKunjunganRalan":
                await OpenPageAsync(new Modules.Shared.ReportView(SimrsGramedika.Data.Master.VisitReportSpecs.OutpatientVisits));
                return;
            case "btnKunjunganRanap":
                await OpenPageAsync(new Modules.Shared.ReportView(SimrsGramedika.Data.Master.VisitReportSpecs.InpatientVisits));
                return;
            case "btnRekapKunjungan":
                await OpenPageAsync(new Modules.Shared.ReportView(SimrsGramedika.Data.Master.VisitReportSpecs.MonthlyVisitSummary));
                return;
        }

        if (key == "btnBPJSSEP" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.SepView(_user));
            return;
        }

        if (key is "btnBPJSSuratKontrol" or "btnBPJSSuratPRI" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.SuratBpjsView(_user, spri: key == "btnBPJSSuratPRI"));
            return;
        }

        if (key == "btnRujukanKeluarBPJS" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.RujukanKeluarView(_user));
            return;
        }

        if (key == "btnBPJSProgramPRB" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.PrbView(_user));
            return;
        }

        if (key == "btnMapingPoliBPJS" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.MappingBpjsView(dokter: false));
            return;
        }

        if (key == "btnMappingDokterDPJPVClaim" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.MappingBpjsView(dokter: true));
            return;
        }

        if (key == "btnBPJSRujukanKhusus" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.RujukanKhususView(_user));
            return;
        }

        if (key == "btnMonitoringKlaim" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.MonitoringKlaimView());
            return;
        }

        if (key == "btnReferensiPendaftaranMobileJKN" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.MobileJknView(Modules.Bridging.HalamanJkn.Pendaftaran));
            return;
        }

        if (key == "btnBatalPendaftaranMobileJKN" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.MobileJknView(Modules.Bridging.HalamanJkn.Pembatalan));
            return;
        }

        if (key == "btnBPJSTaskIDMobileJKN" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.MobileJknView(Modules.Bridging.HalamanJkn.TaskId));
            return;
        }

        if (key == "btnAplicareKetersediaanKamar" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.AplicareKamarView());
            return;
        }

        if (key == "btnRiwayatPerawatanICare" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.IcareView());
            return;
        }

        if (key == "btnInaCBGCoderNIK" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.CoderNikView());
            return;
        }

        if (key == "btnCekSisruteFaskes" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.SisruteReferensiView("Referensi Faskes Sisrute", "/referensi/faskes", true));
            return;
        }

        if (key == "btnCekSisruteAlasanRujuk" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.SisruteReferensiView("Referensi Alasan Rujuk Sisrute", "/referensi/alasanrujukan"));
            return;
        }

        if (key == "btnCekSisruteDiagnosa" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.SisruteReferensiView("Referensi Diagnosa Sisrute", "/referensi/diagnosa", true));
            return;
        }

        if (key == "btnRujukanMasukSisrute" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.SisruteMasukView());
            return;
        }

        if (key == "btnRujukanKeluarSisrute" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.SisruteKeluarView());
            return;
        }

        if (key == "btnSiranapKetersediaanKamar" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.SiranapView());
            return;
        }

        if (key == "btnInaCBGKlaimBaruOtomatis" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.InacbgKlaimView("Klaim Baru Otomatis INACBG", "KlaimBaruOtomatis", _user.UserId, _user.IsAdminUtama));
            return;
        }

        if (key == "btnInaCBGKlaimBaruManual" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.InacbgKlaimView("Klaim Baru Manual INACBG", "KlaimBaruManual", _user.UserId, _user.IsAdminUtama));
            return;
        }

        if (key == "btnInaCBGKlaimBaruManual2" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.InacbgKlaimView("Klaim Baru Manual INACBG 2", "KlaimBaruManual2", _user.UserId, _user.IsAdminUtama));
            return;
        }

        if (SimrsGramedika.Data.Bridging.MapSpecs.Tiles.TryGetValue(key, out var mapping) && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.MapView(mapping));
            return;
        }

        if (key == "btnPCarePendaftaran" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.PcarePendaftaranView());
            return;
        }

        if (key == "btnPCareKegiatanKelompok" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.PcareKegiatanView());
            return;
        }

        if (key == "btnInhealthSJP" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.InhealthSjpView("Data SJP Inhealth", _user.UserId));
            return;
        }

        if (key == "btnCekEligibilitasInhealth" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.InhealthSjpView("Cek Eligibilitas Inhealth", _user.UserId));
            return;
        }

        if (Modules.Bridging.DaftarSpecs.Tiles.TryGetValue(key, out var layarDaftar) && _user is not null)
        {
            await OpenPageAsync(layarDaftar(DatabaseSettings.Load()));
            return;
        }

        if (key == "btnKirimFHIRSmartKlaimBPJS" && _user is not null)
        {
            await OpenPageAsync(new Modules.Bridging.FhirKlaimView());
            return;
        }

        // [L] Bridging BPJS: layar baca saja (cek peserta, rujukan, referensi, monitoring).
        if (SimrsGramedika.Data.Bridging.BpjsSpecs.Tiles.TryGetValue(key, out var bpjs))
        {
            await OpenPageAsync(new Modules.Bridging.BpjsView(bpjs));
            return;
        }

        if (SimrsGramedika.Data.Pengaturan.MenuUSpecs.Tiles.TryGetValue(key, out var menuU))
        {
            await OpenMenuUAsync(label, menuU);
            return;
        }

        if (SimrsGramedika.Data.MenuA.MenuASpecs.Tiles.TryGetValue(key, out var menuA))
        {
            var page = new Modules.Informasi.MenuAView(menuA);
            page.SesiKfrRequested += async (_, noRawat) =>
            {
                var sesi = new Modules.Informasi.MenuAView(SimrsGramedika.Data.MenuA.MenuASpecs.SesiKfr, noRawat);
                sesi.BackRequested += async (_, _) => await OpenFeatureAsync(page, page.ReloadAsync);
                await OpenFeatureAsync(sesi, sesi.ReloadAsync);
            };
            await OpenPageAsync(page);
            return;
        }

        // [E]/[F] Stok opname barang non medis & dapur (input); the other logistics screens stay report-style.
        if (key is "btnOpnameIPSRS" or "btnOpnameDapur")
        {
            await OpenPageAsync(new Modules.Inventaris.LogistikOpnameView(key == "btnOpnameDapur"
                ? SimrsGramedika.Data.Inventaris.LogistikGudang.Dapur : SimrsGramedika.Data.Inventaris.LogistikGudang.NonMedis));
            return;
        }

        if (key is "btnPengeluaranIpsrs" or "btnPengeluaranDapur")
        {
            await OpenPageAsync(new Modules.Inventaris.LogistikStokKeluarView(key == "btnPengeluaranDapur"
                ? SimrsGramedika.Data.Inventaris.LogistikGudang.Dapur : SimrsGramedika.Data.Inventaris.LogistikGudang.NonMedis));
            return;
        }

        if (key is "btnSuratPemesananNonMedis" or "btnSuratPemesananDapur" or "btnPermintaanNonMedis" or "btnPermintaanDapur" or "btnPengajuanBarangNonMedis" or "btnPengajuanBarangDapur")
        {
            var dok = key.Contains("Surat") ? Modules.Inventaris.LogistikDokumen.SuratPemesanan
                : key.Contains("Permintaan") ? Modules.Inventaris.LogistikDokumen.Permintaan : Modules.Inventaris.LogistikDokumen.Pengajuan;
            await OpenPageAsync(new Modules.Inventaris.LogistikDokumenView(dok, key.EndsWith("Dapur")
                ? SimrsGramedika.Data.Inventaris.LogistikGudang.Dapur : SimrsGramedika.Data.Inventaris.LogistikGudang.NonMedis));
            return;
        }
        if (key is "btnHibahNonMedis" or "btnHibahDapur")
        {
            await OpenPageAsync(new Modules.Inventaris.LogistikHibahView(key == "btnHibahDapur"
                ? SimrsGramedika.Data.Inventaris.LogistikGudang.Dapur : SimrsGramedika.Data.Inventaris.LogistikGudang.NonMedis));
            return;
        }
        if (key is "btnReturBarangNonMedis" or "btnReturBarangDapur")
        {
            await OpenPageAsync(new Modules.Inventaris.LogistikReturBeliView(key == "btnReturBarangDapur"
                ? SimrsGramedika.Data.Inventaris.LogistikGudang.Dapur : SimrsGramedika.Data.Inventaris.LogistikGudang.NonMedis));
            return;
        }
        if (key is "btnPenerimaanNonMedis" or "btnPenerimaanBarangDapur")
        {
            await OpenPageAsync(new Modules.Inventaris.LogistikPenerimaanView(key == "btnPenerimaanBarangDapur"
                ? SimrsGramedika.Data.Inventaris.LogistikGudang.Dapur : SimrsGramedika.Data.Inventaris.LogistikGudang.NonMedis));
            return;
        }
        if (key is "btnSuratPemesananToko" or "btnPengajuanBarangToko")
        {
            await OpenPageAsync(new Modules.Inventaris.LogistikDokumenView(key == "btnSuratPemesananToko"
                ? Modules.Inventaris.LogistikDokumen.SuratPemesanan : Modules.Inventaris.LogistikDokumen.Pengajuan,
                SimrsGramedika.Data.Inventaris.LogistikGudang.Toko));
            return;
        }
        if (key is "btnSuratPemesananMedis" or "btnPengajuanBarangMedis")
        {
            await OpenPageAsync(new Modules.Inventaris.LogistikDokumenView(key == "btnSuratPemesananMedis"
                ? Modules.Inventaris.LogistikDokumen.SuratPemesanan : Modules.Inventaris.LogistikDokumen.Pengajuan,
                SimrsGramedika.Data.Inventaris.LogistikGudang.Medis));
            return;
        }
        if (key == "btnPenerimaanBarangToko")
        {
            await OpenPageAsync(new Modules.Inventaris.TokoPenerimaanView());
            return;
        }
        if (key == "btnPengadaanBarangToko")
        {
            await OpenPageAsync(new Modules.Inventaris.TokoPengadaanView());
            return;
        }
        if (key == "btnReturKeSuplierToko")
        {
            await OpenPageAsync(new Modules.Inventaris.TokoReturBeliView());
            return;
        }
        if (key == "btnStokOpnameToko")
        {
            await OpenPageAsync(new Modules.Inventaris.TokoOpnameView());
            return;
        }
        if (key == "btnReturPiutangToko")
        {
            await OpenPageAsync(new Modules.Inventaris.TokoReturPiutangView());
            return;
        }
        if (key == "btnBayarPiutangToko")
        {
            await OpenPageAsync(new Modules.Inventaris.TokoBayarPiutangView());
            return;
        }
        if (key == "btnPiutangToko")
        {
            await OpenPageAsync(new Modules.Inventaris.TokoPiutangView());
            return;
        }
        if (key == "btnReturJualToko")
        {
            await OpenPageAsync(new Modules.Inventaris.TokoReturJualView());
            return;
        }
        if (key == "btnPenjualanToko")
        {
            await OpenPageAsync(new Modules.Inventaris.TokoPenjualanView());
            return;
        }
        if (key is "btnPembelianIpsrs" or "btnPembelianDapur")
        {
            await OpenPageAsync(new Modules.Inventaris.LogistikPengadaanView(key == "btnPembelianDapur"
                ? SimrsGramedika.Data.Inventaris.LogistikGudang.Dapur : SimrsGramedika.Data.Inventaris.LogistikGudang.NonMedis));
            return;
        }

        // [D] Farmasi stock transactions; its masters & reports are data (MenuDSpecs) like [C].
        var stokMode = key switch
        {
            "btnMutasiBarang" => SimrsGramedika.Data.Farmasi.StokMode.Mutasi,
            "btnOpname" => SimrsGramedika.Data.Farmasi.StokMode.Opname,
            "btnStokKeluarMedis" => SimrsGramedika.Data.Farmasi.StokMode.StokKeluar,
            "btnPermintaanMedis" => (SimrsGramedika.Data.Farmasi.StokMode?)SimrsGramedika.Data.Farmasi.StokMode.Permintaan,
            _ => null,
        };
        if (stokMode is { } sm)
        {
            await OpenPageAsync(new Modules.Farmasi.StokTransaksiView(sm));
            return;
        }
        if (key == "btnPermintaanStokObatPasien")
        {
            await OpenPageAsync(new Modules.Farmasi.PermintaanStokPasienView());
            return;
        }
        if (SimrsGramedika.Data.Farmasi.MenuDLists.Masters.TryGetValue(key, out var listD))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(listD));
            return;
        }
        if (key == "btnReturBeli")
        {
            await OpenPageAsync(new Modules.Farmasi.ReturBeliView());
            return;
        }
        if (key == "btnReturJual")
        {
            await OpenPageAsync(new Modules.Farmasi.ReturJualView());
            return;
        }
        if (key == "btnPiutang")
        {
            await OpenPageAsync(new Modules.Farmasi.PiutangObatView());
            return;
        }
        if (SimrsGramedika.Data.Farmasi.MenuDLists.Reports.TryGetValue(key, out var listReportD))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(listReportD));
            return;
        }
        if (SimrsGramedika.Data.Farmasi.MenuDSpecs.Masters.TryGetValue(key, out var masterD))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(masterD));
            return;
        }
        if (SimrsGramedika.Data.Farmasi.MenuDSpecs.Reports.TryGetValue(key, out var reportD))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(reportD));
            return;
        }

        if (SimrsGramedika.Data.Kepegawaian.MenuCSpecs.Masters.TryGetValue(key, out var master))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(master));
            return;
        }
        if (SimrsGramedika.Data.Kepegawaian.MenuCSpecs.Reports.TryGetValue(key, out var report))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(report));
            return;
        }

        if (SimrsGramedika.Data.Master.MenuJSpecs.Masters.TryGetValue(key, out var masterJ))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(masterJ));
            return;
        }
        if (SimrsGramedika.Data.Master.MenuJSpecs.Reports.TryGetValue(key, out var reportJ))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(reportJ));
            return;
        }

        if (SimrsGramedika.Data.Inventaris.MenuESpecs.Masters.TryGetValue(key, out var logisticsMaster)
            || SimrsGramedika.Data.Inventaris.MenuFSpecs.Masters.TryGetValue(key, out logisticsMaster))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(logisticsMaster));
            return;
        }
        if (SimrsGramedika.Data.Inventaris.MenuESpecs.Reports.TryGetValue(key, out var logisticsReport)
            || SimrsGramedika.Data.Inventaris.MenuFSpecs.Reports.TryGetValue(key, out logisticsReport))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(logisticsReport));
            return;
        }

        if (SimrsGramedika.Data.Inventaris.MenuGSpecs.Masters.TryGetValue(key, out var masterG))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(masterG));
            return;
        }
        if (SimrsGramedika.Data.Inventaris.MenuGSpecs.Reports.TryGetValue(key, out var reportG))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(reportG));
            return;
        }

        if (SimrsGramedika.Data.Parkir.MenuHSpecs.Masters.TryGetValue(key, out var masterH))
        {
            await OpenPageAsync(key == SimrsGramedika.Data.Parkir.MenuHSpecs.JenisParkirKey
                ? new Modules.Parkir.JenisParkirView()
                : new Modules.Shared.MasterView(masterH));
            return;
        }
        if (key == SimrsGramedika.Data.Parkir.MenuHSpecs.ParkirMasukKey)
        {
            await OpenPageAsync(new Modules.Parkir.ParkirMasukView());
            return;
        }

        if (SimrsGramedika.Data.Master.MenuIReports.Reports.TryGetValue(key, out var reportI)
            || SimrsGramedika.Data.Master.MenuIAdditionalReports.Reports.TryGetValue(key, out reportI)
            || SimrsGramedika.Data.Master.MenuIDrugReports.Reports.TryGetValue(key, out reportI)
            || SimrsGramedika.Data.Master.MenuIBillingReports.Reports.TryGetValue(key, out reportI)
            || SimrsGramedika.Data.Master.MenuIPaymentReports.Reports.TryGetValue(key, out reportI)
            || SimrsGramedika.Data.Master.MenuIClinicianReports.Reports.TryGetValue(key, out reportI)
            || SimrsGramedika.Data.Master.MenuIProcedureReports.Reports.TryGetValue(key, out reportI)
            || SimrsGramedika.Data.Master.MenuIPaymentPointReports.Reports.TryGetValue(key, out reportI)
            || SimrsGramedika.Data.Master.MenuIDailyReports.Reports.TryGetValue(key, out reportI)
            || SimrsGramedika.Data.Master.MenuIPatientFeesReports.Reports.TryGetValue(key, out reportI)
            || SimrsGramedika.Data.Master.MenuIAccountPaymentReports.Reports.TryGetValue(key, out reportI)
            || SimrsGramedika.Data.Master.MenuIFinalReports.Reports.TryGetValue(key, out reportI))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(reportI));
            return;
        }

        if (SimrsGramedika.Data.Master.MenuTSpecs.Masters.TryGetValue(key, out var masterT))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(masterT));
            return;
        }

        if (SimrsGramedika.Data.Inventaris.MenuSSpecs.Masters.TryGetValue(key, out var masterS))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(masterS));
            return;
        }
        if (SimrsGramedika.Data.Inventaris.MenuSSpecs.Reports.TryGetValue(key, out var reportS))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(reportS));
            return;
        }

        if (SimrsGramedika.Data.Keuangan.TitipFakturRepository.Cari(key) is { } titipFaktur)
        {
            await OpenPageAsync(new Modules.Keuangan.TitipFakturView(titipFaktur));
            return;
        }

        if (key == SimrsGramedika.Data.Keuangan.BayarJMDokterRepository.Key)
        {
            await OpenPageAsync(new Modules.Keuangan.BayarJMDokterView());
            return;
        }

        if (key == SimrsGramedika.Data.Keuangan.BebanHutangLainRepository.HutangKey)
        {
            await OpenPageAsync(new Modules.Keuangan.BebanHutangLainView());
            return;
        }
        if (key == SimrsGramedika.Data.Keuangan.BebanHutangLainRepository.BayarKey)
        {
            await OpenPageAsync(new Modules.Keuangan.BayarBebanHutangLainView());
            return;
        }

        if (key == SimrsGramedika.Data.Keuangan.PiutangJasaPerusahaanRepository.PiutangKey)
        {
            await OpenPageAsync(new Modules.Keuangan.PiutangJasaPerusahaanView());
            return;
        }
        if (key == SimrsGramedika.Data.Keuangan.PiutangJasaPerusahaanRepository.BayarKey)
        {
            await OpenPageAsync(new Modules.Keuangan.BayarPiutangJasaPerusahaanView());
            return;
        }

        if (SimrsGramedika.Data.Keuangan.ValidasiTagihanRepository.Cari(key) is { } validasiTagihan)
        {
            await OpenPageAsync(new Modules.Keuangan.ValidasiTagihanView(validasiTagihan));
            return;
        }

        if (SimrsGramedika.Data.Keuangan.BayarPemesananRepository.Cari(key) is { } bayarPemesanan)
        {
            await OpenPageAsync(new Modules.Keuangan.BayarPemesananView(bayarPemesanan));
            return;
        }

        if (SimrsGramedika.Data.Master.MenuKSpecs.Masters.TryGetValue(key, out var masterK))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(masterK));
            return;
        }
        if (SimrsGramedika.Data.Master.MenuKSpecs.Reports.TryGetValue(key, out var reportK))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(reportK));
            return;
        }

        if (SimrsGramedika.Data.Master.MenuKExtraSpecs.Masters.TryGetValue(key, out var masterK2))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(masterK2));
            return;
        }
        if (SimrsGramedika.Data.Master.MenuKPayablesSpecs.Reports.TryGetValue(key, out var reportK2))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(reportK2));
            return;
        }

        if (key == SimrsGramedika.Data.Master.MenuKFinanceSpecs.PostingJurnalKey)
        {
            await OpenPageAsync(new Modules.Keuangan.PostingJurnalView());
            return;
        }
        if (SimrsGramedika.Data.Master.MenuKFinanceSpecs.Reports.TryGetValue(key, out var reportK3))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(reportK3));
            return;
        }

        if (SimrsGramedika.Data.Master.MenuMSpecs.Masters.TryGetValue(key, out var masterM))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(masterM));
            return;
        }
        if (SimrsGramedika.Data.Master.MenuMSpecs.Reports.TryGetValue(key, out var reportM))
        {
            var daftar = new Modules.Shared.ReportView(reportM);
            if (FormKlinisUntuk(key) is { } formulir) PasangFormulir(daftar, formulir);
            if (SimrsGramedika.Data.RekamMedis.CatatanRanap.Cari(key) is { } catatan && _user?.HasPermission(catatan.Izin) == true)
                PasangCatatanRanap(daftar, catatan);
            if (key == "btnSirkulasiBerkas" && _user?.HasPermission(SimrsGramedika.Data.RekamMedis.PeminjamanBerkasService.Izin) == true)
                PasangPeminjamanBerkas(daftar);
            if (key == "btnDataTriaseIGD" && _user?.HasPermission("data_triase_igd") == true)
            {
                daftar.TambahAksi("Ganti", async row =>
                {
                    if (row is null || row.S("no_rawat").Length == 0) throw new InvalidOperationException("Pilih baris yang akan diubah.");
                    if (await Modules.Igd.IgdTriaseUbahDialog.TampilkanAsync(this, _user!, row.S("no_rawat"), row.S("nm_pasien")))
                        await daftar.ReloadAsync();
                });
                daftar.TambahAksi("Hapus", async row =>
                {
                    if (row is null || row.S("no_rawat").Length == 0) throw new InvalidOperationException("Pilih baris yang akan dihapus.");
                    if (!await Modules.Shared.Dialogs.ConfirmAsync(this, "Hapus Data", $"Hapus triase IGD {row.S("no_rawat")} ({row.S("nm_pasien")})?")) return;
                    using var db = SimrsGramedika.Data.SimrsGramedikaDbContextFactory.Create(SimrsGramedika.Config.DatabaseSettings.Load());
                    await new SimrsGramedika.Data.IgdRepository(db).HapusTriaseAsync(row.S("no_rawat"), _user!.UserId, _user.IsAdminUtama);
                    await daftar.ReloadAsync();
                });
            }
            if (key == "btnSkriningMPPFormA")
                daftar.TambahAksi("Kelola Master Masalah MPP", async _ =>
                {
                    var master = new Modules.Shared.MasterView(SimrsGramedika.Data.Master.MenuMSpecs.MasalahMpp);
                    master.BackRequested += async (_, _) =>
                    {
                        this.FindControl<ContentControl>("PageHost")!.Content = daftar;
                        ShowPage(Page.Feature);
                        await daftar.ReloadAsync();
                    };
                    await OpenFeatureAsync(master, master.ReloadAsync);
                });
            await OpenPageAsync(daftar);
            return;
        }

        if (SimrsGramedika.Data.Master.MenuNRSpecs.Masters.TryGetValue(key, out var masterNR))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(masterNR));
            return;
        }
        if (SimrsGramedika.Data.Master.MenuNRSpecs.Reports.TryGetValue(key, out var reportNR))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(reportNR));
            return;
        }

        if (SimrsGramedika.Data.Master.MenuQSpecs.Masters.TryGetValue(key, out var masterQ))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(masterQ));
            return;
        }
        if (SimrsGramedika.Data.Master.MenuQSpecs.Reports.TryGetValue(key, out var reportQ))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(reportQ));
            return;
        }

        if (SimrsGramedika.Data.Master.MenuPSpecs.Masters.TryGetValue(key, out var masterP))
        {
            await OpenPageAsync(new Modules.Shared.MasterView(masterP));
            return;
        }
        if (SimrsGramedika.Data.Master.MenuPSpecs.Reports.TryGetValue(key, out var reportP))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(reportP));
            return;
        }

        if (SimrsGramedika.Data.Master.MenuOSpecs.Reports.TryGetValue(key, out var reportO))
        {
            await OpenPageAsync(new Modules.Shared.ReportView(reportO));
            return;
        }

        await ShowNotImplementedAsync(label);
    }

    private async System.Threading.Tasks.Task OpenFeatureAsync(Control view, Func<System.Threading.Tasks.Task> reload)
    {
        this.FindControl<ContentControl>("PageHost")!.Content = view;
        ShowPage(Page.Feature);
        if (view is Modules.Shared.PageView halaman && SimrsGramedika.Data.Master.ReferensiTerkait.Tiles.TryGetValue(_tileReferensi, out var rujukan))
        {
            halaman.PasangReferensi(rujukan);
            _tileReferensi = "";
        }
        await reload();
    }

    /// <summary>Formulir rekam medis yang bisa diisi akun ini untuk tile tersebut.</summary>
    private SimrsGramedika.Data.RekamMedis.FormKlinis? FormKlinisUntuk(string? tile) =>
        SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Cari(tile) is { } form && _user?.HasPermission(form.Izin) == true
            ? form : null;

    private Task OpenFormKlinisAsync(SimrsGramedika.Data.RekamMedis.FormKlinis form, string noRawat, Func<Task> kembali)
    {
        var view = new Modules.RekamMedis.FormKlinisView(form, noRawat, _user!);
        view.BackRequested += async (_, _) => await kembali();
        return OpenFeatureAsync(view, view.ReloadAsync);
    }

    /// <summary>Daftar baca-saja lintas pasien tetap ada; tombol ini membuka formulir untuk baris atau kunjungan terpilih.</summary>
    private void PasangFormulir(Modules.Shared.ReportView daftar, SimrsGramedika.Data.RekamMedis.FormKlinis form) =>
        daftar.TambahAksi("Isi / Ubah Formulir", async row =>
        {
            var noRawat = row?.S("no_rawat") ?? "";
            if (noRawat.Length == 0)
            {
                var queries = new SimrsGramedika.Data.MenuA.MenuAQueries(SimrsGramedika.Config.DatabaseSettings.Load());
                var pasien = await Controls.SearchPickerDialog.ShowAsync<SimrsGramedika.Data.Sql.Row>(this, "Pilih Kunjungan",
                    q => queries.CariPasienAsync(q, true),
                    r => $"{r.S("no_rawat")}  •  {r.S("no_rkm_medis")}  •  {r.S("nm_pasien")}");
                if (pasien is null) return;
                noRawat = pasien.S("no_rawat");
            }
            await OpenFormKlinisAsync(form, noRawat, async () =>
            {
                this.FindControl<ContentControl>("PageHost")!.Content = daftar;
                ShowPage(Page.Feature);
                await daftar.ReloadAsync();
            });
        });

    /// <summary>Pinjam, kembalikan dan hapus berkas rekam medis di atas daftar peminjaman.</summary>
    private void PasangPeminjamanBerkas(Modules.Shared.ReportView daftar)
    {
        var svc = new SimrsGramedika.Data.RekamMedis.PeminjamanBerkasService(SimrsGramedika.Config.DatabaseSettings.Load());

        daftar.TambahAksi("Pinjam", async _ =>
        {
            var queries = new SimrsGramedika.Data.MenuA.MenuAQueries(SimrsGramedika.Config.DatabaseSettings.Load());
            var pasien = await Controls.SearchPickerDialog.ShowAsync<SimrsGramedika.Data.Sql.Row>(this, "Pilih Berkas Pasien",
                q => queries.CariPasienAsync(q, false),
                r => $"{r.S("no_rkm_medis")}  •  {r.S("nm_pasien")}");
            if (pasien is null) return;
            if (await Modules.RekamMedis.PeminjamanBerkasDialog.TampilkanAsync(this, svc, _user!, pasien.S("no_rkm_medis"), pasien.S("nm_pasien"), null))
                await daftar.ReloadAsync();
        });

        daftar.TambahAksi("Kembalikan", async row =>
        {
            if (row is null || row.S("no_rkm_medis").Length == 0) throw new InvalidOperationException("Pilih baris yang akan dikembalikan.");
            if (await Modules.RekamMedis.PeminjamanBerkasDialog.TampilkanAsync(this, svc, _user!, row.S("no_rkm_medis"), row.S("nm_pasien"), row))
                await daftar.ReloadAsync();
        });

        daftar.TambahAksi("Hapus", async row =>
        {
            if (row is null || row.S("no_rkm_medis").Length == 0) throw new InvalidOperationException("Pilih baris yang akan dihapus.");
            if (!await Modules.Shared.Dialogs.ConfirmAsync(this, "Hapus Data", $"Hapus peminjaman berkas {row.S("no_rkm_medis")} ({row.S("nm_pasien")})?")) return;
            await svc.HapusAsync(_user!, row);
            await daftar.ReloadAsync();
        });
    }

    /// <summary>Tambah, ubah dan hapus catatan ranap tanpa pemilik (HAIs, klasifikasi, insiden) di atas daftar baca-saja.</summary>
    private void PasangCatatanRanap(Modules.Shared.ReportView daftar, SimrsGramedika.Data.RekamMedis.CatatanRanap spec)
    {
        var repo = new SimrsGramedika.Data.RekamMedis.CatatanRanapRepository(SimrsGramedika.Config.DatabaseSettings.Load());

        daftar.TambahAksi("Tambah", async _ =>
        {
            var queries = new SimrsGramedika.Data.MenuA.MenuAQueries(SimrsGramedika.Config.DatabaseSettings.Load());
            var pasien = await Controls.SearchPickerDialog.ShowAsync<SimrsGramedika.Data.Sql.Row>(this, "Pilih Kunjungan",
                q => queries.CariPasienAsync(q, true),
                r => $"{r.S("no_rawat")}  •  {r.S("no_rkm_medis")}  •  {r.S("nm_pasien")}");
            if (pasien is null) return;
            if (await Modules.RekamMedis.CatatanRanapDialog.TampilkanAsync(this, spec, repo, _user!, pasien.S("no_rawat"), pasien.S("nm_pasien"), null))
                await daftar.ReloadAsync();
        });

        if (spec.BisaUbah)
            daftar.TambahAksi("Ganti", async row =>
            {
                if (row is null || row.S("no_rawat").Length == 0) throw new InvalidOperationException("Pilih baris yang akan diubah.");
                if (await Modules.RekamMedis.CatatanRanapDialog.TampilkanAsync(this, spec, repo, _user!, row.S("no_rawat"), row.S("nm_pasien"), row))
                    await daftar.ReloadAsync();
            });

        daftar.TambahAksi("Hapus", async row =>
        {
            if (row is null || row.S("no_rawat").Length == 0) throw new InvalidOperationException("Pilih baris yang akan dihapus.");
            if (!await Modules.Shared.Dialogs.ConfirmAsync(this, "Hapus Data", $"Hapus {spec.Judul} untuk {row.S("no_rawat")} ({row.S("nm_pasien")})?")) return;
            var kunci = spec.Kunci.ToDictionary(k => k, k => row.S(k));
            await repo.HapusAsync(_user!, spec, row.S("no_rawat"), kunci);
            await daftar.ReloadAsync();
        });
    }

    private async System.Threading.Tasks.Task OpenPageAsync(Modules.Shared.PageView view)
    {
        view.BackRequested += (_, _) => ShowPage(Page.Menu);
        await OpenFeatureAsync(view, view.ReloadAsync);
    }

    private System.Threading.Tasks.Task OpenStageAsync(Modules.LabKesling.LabKeslingStage stage)
        => OpenPageAsync(new Modules.LabKesling.LabKeslingStageView(stage));

    private async Task OpenMenuUAsync(string label, SimrsGramedika.Data.Master.MasterSpec[] sections)
    {
        if (sections.Length == 1)
        {
            await OpenPageAsync(new Modules.Pengaturan.MenuUMasterView(sections[0]));
            return;
        }

        var hub = new Modules.Pengaturan.MenuUHubView(label, sections);
        hub.SectionRequested += async (_, spec) =>
        {
            var page = new Modules.Pengaturan.MenuUMasterView(spec);
            page.BackRequested += (_, _) =>
            {
                this.FindControl<ContentControl>("PageHost")!.Content = hub;
                ShowPage(Page.Feature);
            };
            await OpenFeatureAsync(page, page.ReloadAsync);
        };
        await OpenPageAsync(hub);
    }

    private async System.Threading.Tasks.Task<bool> RequireAdminUtamaAsync(string label)
    {
        if (_user?.IsAdminUtama == true) return true;
        await Modules.Shared.Dialogs.InfoAsync(this, label, "Menu ini khusus Admin Utama (akun dari tabel admin).");
        return false;
    }

    private async System.Threading.Tasks.Task OpenMenuAInformasiAsync(bool jadwal)
    {
        var view = new Modules.Informasi.MenuAInformasiView(jadwal);
        view.BackRequested += (_, _) => ShowPage(Page.Menu);
        this.FindControl<ContentControl>("PageHost")!.Content = view;
        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenBookingMenuAAsync(string jenis)
    {
        var view = new Modules.Informasi.BookingMenuAView(jenis);
        view.BackRequested += (_, _) => ShowPage(Page.Menu);
        this.FindControl<ContentControl>("PageHost")!.Content = view;
        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenRanapMenuAsync(string jenis)
    {
        var view = new Modules.Informasi.RanapMenuView(jenis);
        view.BackRequested += (_, _) => ShowPage(Page.Menu);
        this.FindControl<ContentControl>("PageHost")!.Content = view;
        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenLaporanMenuAsync()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.Laporan.LaporanMenuView view)
        {
            view = new Modules.Laporan.LaporanMenuView();
            view.BackRequested += (_, _) => ShowPage(Page.Menu);
            view.TileClicked += async (_, action) => await OpenLaporanTileAsync(action);
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
    }

    private async System.Threading.Tasks.Task OpenLaporanTileAsync(Modules.Laporan.LaporanAction action)
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        switch (action)
        {
            case Modules.Laporan.LaporanAction.Kunjungan:
            {
                var view = new Modules.Laporan.LaporanKunjunganView();
                view.BackRequested += async (_, _) => await OpenLaporanMenuAsync();
                pageHost.Content = view;
                await view.ReloadAsync();
                break;
            }
            case Modules.Laporan.LaporanAction.Pendapatan:
            {
                var view = new Modules.Laporan.LaporanPendapatanView();
                view.BackRequested += async (_, _) => await OpenLaporanMenuAsync();
                pageHost.Content = view;
                await view.ReloadAsync();
                break;
            }
            default:
            {
                var view = new Modules.Laporan.LaporanPenjualanFarmasiView();
                view.BackRequested += async (_, _) => await OpenLaporanMenuAsync();
                pageHost.Content = view;
                await view.ReloadAsync();
                break;
            }
        }

        ShowPage(Page.Feature);
    }

    private async System.Threading.Tasks.Task OpenPasienAsync()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.Pasien.PasienView view)
        {
            view = new Modules.Pasien.PasienView();
            view.BackRequested += (_, _) => ShowPage(Page.Menu);
            view.PatientMenuRequested += async (_, request) => await HandlePatientMenuAsync(request);
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenKasirAsync()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.Kasir.KasirView view)
        {
            view = new Modules.Kasir.KasirView();
            view.BackRequested += (_, _) => ShowPage(Page.Menu);
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenPengaturanAsync()
    {
        // Defense in depth: Setup Aplikasi is already hidden for non-admins
        // (LegacyTilePermissions.AdminOnlyTiles), re-check in case it is reachable another way.
        if (_user is null || !_user.IsAdminUtama)
        {
            await ShowNotImplementedAsync("Pengaturan (akses ditolak, khusus admin)");
            return;
        }

        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.Pengaturan.PengaturanView view)
        {
            view = new Modules.Pengaturan.PengaturanView();
            view.BackRequested += (_, _) => ShowPage(Page.Menu);
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async void OnFeatureShortcutClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var label = (sender as Button)?.Tag as string ?? "Fitur";

        switch (label)
        {
            case "Registrasi":
                // Legacy DlgReg — registration list/input.
                await OpenRegistrasiAsync();
                return;

            case "Rawat Jalan":
                // Legacy DlgRawatJalan — "Perawatan/Tindakan Rawat Jalan", a
                // different screen from Registrasi. Its "Pemeriksaan" button
                // leads to the vitals/exam form (RawatJalanView).
                await OpenTindakanRalanAsync();
                return;

            case "Rawat Inap":
                await OpenRawatInapAsync();
                return;

            case "IGD/UGD":
                await OpenIgdAsync();
                return;

            case "Laboratorium":
                await OpenLabMenuAsync();
                return;

            case "Radiologi":
                await OpenRadiologiMenuAsync();
                return;

            case "Farmasi":
                await OpenFarmasiMenuAsync();
                return;
        }

        _ = ShowNotImplementedAsync(label);
    }

    private async System.Threading.Tasks.Task OpenFarmasiMenuAsync()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.Farmasi.FarmasiMenuView view)
        {
            view = new Modules.Farmasi.FarmasiMenuView();
            view.BackRequested += (_, _) => ShowPage(Page.Menu);
            view.TileClicked += async (_, action) => await OpenFarmasiTileAsync(action);
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
    }

    private async System.Threading.Tasks.Task OpenFarmasiTileAsync(Modules.Farmasi.FarmasiAction action)
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        switch (action)
        {
            case Modules.Farmasi.FarmasiAction.InputPenjualan:
            {
                var view = new Modules.Farmasi.InputPenjualanView();
                view.BackRequested += async (_, _) => await OpenFarmasiMenuAsync();
                pageHost.Content = view;
                await view.ReloadAsync();
                break;
            }
            case Modules.Farmasi.FarmasiAction.DataPenjualan:
            {
                var view = new Modules.Farmasi.DataPenjualanView();
                view.BackRequested += async (_, _) => await OpenFarmasiMenuAsync();
                pageHost.Content = view;
                await view.ReloadAsync();
                break;
            }
            case Modules.Farmasi.FarmasiAction.DataPenyerahanDarah:
            {
                var spec = SimrsGramedika.Data.Master.MenuNRSpecs.Reports["btnUTDPenyerahanDarah"]
                    with { Title = "Data Penyerahan Darah" };
                var view = new Modules.Shared.ReportView(spec);
                view.BackRequested += async (_, _) => await OpenFarmasiMenuAsync();
                pageHost.Content = view;
                await view.ReloadAsync();
                break;
            }
            case Modules.Farmasi.FarmasiAction.DaftarResepDokter:
            {
                var view = new Modules.Farmasi.DaftarResepView();
                view.BackRequested += async (_, _) => await OpenFarmasiMenuAsync();
                pageHost.Content = view;
                await view.ReloadAsync();
                break;
            }
            case Modules.Farmasi.FarmasiAction.ResepPulang:
            {
                if (_user?.HasPermission(SimrsGramedika.Data.MenuA.ResepPulangRepository.IzinFarmasi) != true) return;
                var view = new Modules.Informasi.MenuAView(SimrsGramedika.Data.MenuA.MenuASpecs.ResepPulang);
                view.BackRequested += async (_, _) => await OpenFarmasiMenuAsync();
                pageHost.Content = view;
                await view.ReloadAsync();
                break;
            }
            case Modules.Farmasi.FarmasiAction.NoResep:
            {
                var view = new Modules.Farmasi.NoResepView();
                view.BackRequested += async (_, _) => await OpenFarmasiMenuAsync();
                pageHost.Content = view;
                await view.LoadDokterAsync();
                await view.ReloadAsync();
                break;
            }
            default:
                await ShowNotImplementedAsync($"Farmasi ({action})");
                return;
        }

        ShowPage(Page.Feature);
    }

    private async System.Threading.Tasks.Task OpenLabMenuAsync()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.Laboratorium.LabMenuView view)
        {
            view = new Modules.Laboratorium.LabMenuView();
            view.BackRequested += (_, _) => ShowPage(Page.Menu);
            view.TileClicked += async (_, action) => await OpenLabTileAsync(action);
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
    }

    private static SimrsGramedika.Data.LabCategory LabCategoryFor(Modules.Laboratorium.LabAction action) => action switch
    {
        Modules.Laboratorium.LabAction.PermintaanPa or Modules.Laboratorium.LabAction.PeriksaPa => SimrsGramedika.Data.LabCategory.PA,
        Modules.Laboratorium.LabAction.PermintaanMb or Modules.Laboratorium.LabAction.PeriksaMb => SimrsGramedika.Data.LabCategory.MB,
        _ => SimrsGramedika.Data.LabCategory.PK,
    };

    private async System.Threading.Tasks.Task OpenLabTileAsync(Modules.Laboratorium.LabAction action)
    {
        var category = LabCategoryFor(action);
        if (Modules.Laboratorium.LabMenuView.IsPermintaan(action)) await OpenPermintaanLabAsync(category);
        else await OpenPeriksaLabAsync(category);
    }

    private async System.Threading.Tasks.Task OpenPermintaanLabAsync(SimrsGramedika.Data.LabCategory category)
    {
        var view = new Modules.Laboratorium.PermintaanLabListView(category)
        {
            IsAdminUtama = _user?.IsAdminUtama == true,
        };
        view.BackRequested += (_, _) => ShowPage(Page.Menu);
        view.PatientMenuRequested += async (_, request) => await HandlePatientMenuAsync(request);
        view.HasilRequested += async (_, req) =>
            await OpenPeriksaLabFormAsync(req.Category, req.NoRawat, req.NoOrder, () => OpenPermintaanLabAsync(req.Category), req.AmbilDari);

        this.FindControl<ContentControl>("PageHost")!.Content = view;
        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenPeriksaLabAsync(SimrsGramedika.Data.LabCategory category)
    {
        var view = new Modules.Laboratorium.PeriksaLabListView(category);
        view.BackRequested += (_, _) => ShowPage(Page.Menu);
        view.PatientMenuRequested += async (_, request) => await HandlePatientMenuAsync(request);
        view.InputRequested += async (_, noRawat) =>
            await OpenPeriksaLabFormAsync(category, noRawat, null, () => OpenPeriksaLabAsync(category));

        this.FindControl<ContentControl>("PageHost")!.Content = view;
        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenPeriksaLabFormAsync(
        SimrsGramedika.Data.LabCategory category, string? noRawat, string? noOrder, Func<System.Threading.Tasks.Task> back,
        SimrsGramedika.Data.Bridging.Lis? ambilDari = null)
    {
        var view = new Modules.Laboratorium.PeriksaLabFormView(category);
        view.BackRequested += async (_, _) => await back();
        view.SavedRequested += async (_, _) => await OpenPeriksaLabAsync(category);

        this.FindControl<ContentControl>("PageHost")!.Content = view;
        ShowPage(Page.Feature);
        if (noRawat is not null) await view.PrefillAsync(noRawat, noOrder);
        else await view.ReloadAsync();
        if (ambilDari is { } lis && noOrder is not null) await view.IsiDariLisAsync(lis, noOrder);
    }

    private async System.Threading.Tasks.Task OpenRadiologiMenuAsync()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.Radiologi.RadiologiMenuView view)
        {
            view = new Modules.Radiologi.RadiologiMenuView();
            view.BackRequested += (_, _) => ShowPage(Page.Menu);
            view.TileClicked += async (_, action) => await OpenRadiologiTileAsync(action);
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
    }

    private async System.Threading.Tasks.Task OpenRadiologiTileAsync(Modules.Radiologi.RadiologiAction action)
    {
        if (action == Modules.Radiologi.RadiologiAction.Permintaan) await OpenPermintaanRadiologiAsync();
        else await OpenPeriksaRadiologiAsync();
    }

    private async System.Threading.Tasks.Task OpenPermintaanRadiologiAsync()
    {
        var view = new Modules.Radiologi.PermintaanRadiologiListView
        {
            IsAdminUtama = _user?.IsAdminUtama == true,
        };
        view.BackRequested += (_, _) => ShowPage(Page.Menu);
        view.PatientMenuRequested += async (_, request) => await HandlePatientMenuAsync(request);
        view.HasilRequested += async (_, req) =>
            await OpenPeriksaRadiologiFormAsync(req.NoRawat, req.NoOrder, OpenPermintaanRadiologiAsync, req.DariFuji);

        this.FindControl<ContentControl>("PageHost")!.Content = view;
        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenPeriksaRadiologiAsync()
    {
        var view = new Modules.Radiologi.PeriksaRadiologiListView();
        view.BackRequested += (_, _) => ShowPage(Page.Menu);
        view.PatientMenuRequested += async (_, request) => await HandlePatientMenuAsync(request);
        view.InputRequested += async (_, noRawat) =>
            await OpenPeriksaRadiologiFormAsync(noRawat, null, OpenPeriksaRadiologiAsync);

        this.FindControl<ContentControl>("PageHost")!.Content = view;
        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenPeriksaRadiologiFormAsync(
        string? noRawat, string? noOrder, Func<System.Threading.Tasks.Task> back, bool dariFuji = false)
    {
        var view = new Modules.Radiologi.PeriksaRadiologiFormView();
        view.BackRequested += async (_, _) => await back();
        view.SavedRequested += async (_, _) => await OpenPeriksaRadiologiAsync();

        this.FindControl<ContentControl>("PageHost")!.Content = view;
        ShowPage(Page.Feature);
        if (noRawat is not null) await view.PrefillAsync(noRawat, noOrder);
        else await view.ReloadAsync();
        if (dariFuji && noOrder is not null) await view.IsiDariFujiAsync(noOrder);
    }

    private async System.Threading.Tasks.Task OpenIgdAsync()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.Igd.IgdView view)
        {
            view = new Modules.Igd.IgdView();
            view.BackRequested += (_, _) => ShowPage(Page.Menu);
            view.TriaseRequested += async (_, _) => await OpenIgdTriaseAsync();
            view.PatientMenuRequested += async (_, request) => await HandlePatientMenuAsync(request);
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenIgdTriaseAsync()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        var view = new Modules.Igd.IgdTriaseView();
        view.BackRequested += async (_, _) => await OpenIgdAsync();
        view.PatientMenuRequested += async (_, request) => await HandlePatientMenuAsync(request);
        pageHost.Content = view;

        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenRawatInapAsync()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.RawatInap.RawatInapView view)
        {
            view = new Modules.RawatInap.RawatInapView();
            view.BackRequested += (_, _) => ShowPage(Page.Menu);
            view.PatientMenuRequested += async (_, request) => await HandlePatientMenuAsync(request);
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenRegistrasiAsync()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.Registrasi.RegistrasiView view)
        {
            view = new Modules.Registrasi.RegistrasiView();
            view.BackRequested += (_, _) => ShowPage(Page.Menu);
            view.PeriksaRequested += async (_, _) => { _pemeriksaanFromTindakan = false; await OpenRawatJalanAsync(); };
            view.PatientMenuRequested += async (_, request) => await HandlePatientMenuAsync(request);
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenTindakanRalanAsync()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.RawatJalan.TindakanRalanView view)
        {
            view = new Modules.RawatJalan.TindakanRalanView();
            view.BackRequested += (_, _) => ShowPage(Page.Menu);
            view.PatientMenuRequested += async (_, request) => await HandlePatientMenuAsync(request);
            view.PemeriksaanRequested += async (_, _) => { _pemeriksaanFromTindakan = true; await OpenRawatJalanAsync(); };
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private async System.Threading.Tasks.Task OpenRawatJalanAsync()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.RawatJalan.RawatJalanView view)
        {
            view = new Modules.RawatJalan.RawatJalanView();
            view.TampilkanAlurKunjungan();
            // "Kembali" from the exam form returns to the patient list it was
            // opened from, not all the way home — matches how "🩺 Periksa" got here.
            view.BackRequested += async (_, _) => { if (_pemeriksaanFromTindakan) await OpenTindakanRalanAsync(); else await OpenRegistrasiAsync(); };
            view.PatientMenuRequested += async (_, request) => await HandlePatientMenuAsync(request);
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
        await view.ReloadAsync();
    }

    private void OnTopShortcutClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var label = (sender as Button)?.Content?.ToString() ?? "Fitur";

        switch (label)
        {
            case "Presensi Pegawai":
                if (sender is Control presensiAnchor) ShowPresensiMenu(presensiAnchor);
                return;

            case "Informasi":
                if (sender is Control informasiAnchor) ShowInformasiMenu(informasiAnchor);
                return;

            case "Tentang Program":
                OpenAbout();
                return;

            case "Anjungan & Antrian":
                if (sender is Control anchor) ShowAntrianMenu(anchor);
                return;

            case "Program":
                if (sender is Control programAnchor) ShowProgramMenu(programAnchor);
                return;
        }

        _ = ShowNotImplementedAsync(label);
    }

    private void ShowPresensiMenu(Control anchor) => OpenTopbarMenu(anchor, BuildPresensiMenu());

    private ContextMenu BuildPresensiMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(TopbarItem("Presensi Pegawai", () => _ = OpenPageAsync(new Modules.Kepegawaian.PresensiPegawaiView())));
        menu.Items.Add(TopbarItem("Input Presensi (Portal Khanza sementara)", () => _ = OpenKhanzaWebAsync("Presensi Pegawai", "presensi")));
        menu.Items.Add(TopbarItem("Belum Datang", () => _ = OpenPageAsync(new ReportView(PresensiTopbarSpecs.BelumDatang))));
        menu.Items.Add(TopbarItem("Sudah Pulang", () => _ = OpenPageAsync(new ReportView(PresensiTopbarSpecs.SudahPulang))));
        var bulanan = MenuCSpecs.Masters["btnRekapBulanan"];
        var bulananItem = TopbarItem("Rekap Bulanan", () => _ = OpenPageAsync(new ReportView(
            new ReportSpec("Rekap Bulanan", bulanan.ListSql, bulanan.Display, ReportPeriod.Month))));
        bulananItem.IsEnabled = _user is not null && LegacyTilePermissions.CanSeeTile(_user, "btnRekapBulanan");
        menu.Items.Add(bulananItem);
        var kehadiran = TopbarItem("Rekap Kehadiran", () => OnLegacyTileClick("btnRekapPresensi", "Rekap Kehadiran"));
        kehadiran.IsEnabled = _user is not null && LegacyTilePermissions.CanSeeTile(_user, "btnRekapPresensi");
        menu.Items.Add(kehadiran);
        var pegawai = _user is { IsAdminUtama: false } user ? user.UserId : "";
        var cuti = TopbarItem("Pengajuan Cuti", () => _ = OpenPageAsync(new MasterView(PresensiTopbarSpecs.PengajuanSendiri(pegawai))));
        cuti.IsEnabled = !string.IsNullOrWhiteSpace(pegawai);
        menu.Items.Add(cuti);
        return menu;
    }

    private void ShowInformasiMenu(Control anchor) => OpenTopbarMenu(anchor, BuildInformasiMenu());

    private ContextMenu BuildInformasiMenu()
    {
        var menu = new ContextMenu();
        var labels = new[] { "Pasien Kamar Inap", "Telusur Kunjungan Pasien", "Penggunaan Kamar Inap", "Ketersediaan Stok Darah UTD" };
        for (var i = 0; i < labels.Length; i++)
        {
            var index = i;
            menu.Items.Add(TopbarItem(labels[i], () => _ = OpenInformasiAsync(index)));
        }
        menu.Items.Add(new Separator());
        var tarif = new MenuItem { Header = "Tarif" };
        foreach (var (label, spec) in new[]
                 {
                     ("Kamar", MenuKSpecs.Masters["btnKamar"]),
                     ("Laboratorium", MenuKSpecs.Masters["btnTarifLab"]),
                     ("Radiologi", MenuKExtraSpecs.Masters["btnTarifRadiologi"]),
                     ("Operasi & VK", MenuKExtraSpecs.Masters["btnPaketOperasi"]),
                     ("Rawat Jalan", MenuKSpecs.Masters["btnTindakanRalan"]),
                     ("Rawat Inap", MenuKSpecs.Masters["btnTindakanRanap"]),
                 })
            tarif.Items.Add(TopbarItem(label, () => _ = OpenTopbarReportAsync(label, spec)));
        menu.Items.Add(tarif);

        var dashboard = new MenuItem { Header = "Dashboard" };
        dashboard.Items.Add(TopbarItem("Jadwal Praktek Dokter", () => _ = OpenMenuAInformasiAsync(true)));
        if (_user is not null && LegacyTilePermissions.CanSeeTile(_user, "btnRegistrasi"))
            dashboard.Items.Add(TopbarItem("Perjalanan Pasien Hari Ini + Ranap Aktif", () =>
                _ = OpenDashboardInfoAsync("Perjalanan Pasien", DashboardSpecs.PerjalananPasien)));
        dashboard.Items.Add(TopbarItem("Info Bed 1", () => _ = OpenDashboardInfoAsync("Info Bed per Bangsal", DashboardSpecs.BedBangsal)));
        dashboard.Items.Add(TopbarItem("Info Bed 2", () => _ = OpenDashboardInfoAsync("Info Bed per Kelas", DashboardSpecs.BedKelas)));
        dashboard.Items.Add(TopbarItem("Info Jadwal Dokter", () => _ = OpenDashboardInfoAsync("Info Jadwal Dokter", DashboardSpecs.JadwalDokter)));
        dashboard.Items.Add(TopbarItem("Info Bed & Jadwal Dokter", () => _ = OpenDashboardInfoAsync(
            "Info Bed & Jadwal Dokter", DashboardSpecs.BedKelas, DashboardSpecs.JadwalDokter)));
        if (_user?.HasPermission("booking_operasi") == true)
            dashboard.Items.Add(TopbarItem("Jadwal Operasi", () => _ = OpenDashboardInfoAsync("Jadwal Operasi", DashboardSpecs.JadwalOperasi)));
        if (_user?.HasPermission("referensi_mobilejkn_bpjs") == true)
            dashboard.Items.Add(TopbarItem("Info Pasien Mobile JKN", () => _ = OpenDashboardInfoAsync("Antrean Mobile JKN", DashboardSpecs.AntreanMobileJkn)));
        menu.Items.Add(dashboard);
        menu.Items.Add(new Separator());
        menu.Items.Add(TopbarItem("Koleksi Penelitian", () => _ = OpenTopbarReportAsync(
            "Koleksi Penelitian", MenuQSpecs.Masters["btnPenelitianPerpustakaan"])));
        menu.Items.Add(TopbarItem("Cari Koleksi Ebook", () => _ = OpenPageAsync(new ReportView(MenuQSpecs.Reports["btnCariEbook"]))));
        menu.Items.Add(TopbarItem("Cari Inventaris Perpustakaan", () => _ = OpenPageAsync(new ReportView(MenuQSpecs.Reports["btnCariInventarisPerpustakaan"]))));
        return menu;
    }

    private Task OpenTopbarReportAsync(string title, MasterSpec spec) =>
        OpenPageAsync(new ReportView(new ReportSpec(title, spec.ListSql, spec.Display, ReportPeriod.None)));

    private Task OpenDashboardInfoAsync(string title, params ReportSpec[] specs) =>
        OpenPageAsync(new Modules.Informasi.DashboardInformasiView(title, specs));

    private async Task OpenKhanzaWebAsync(string title, string path)
    {
        try
        {
            if (!Uri.TryCreate(DatabaseSettings.Load().WebBase + "/" + path, UriKind.Absolute, out var url)
                || url.Scheme is not ("http" or "https") || !await Launcher.LaunchUriAsync(url))
                await Dialogs.InfoAsync(this, title, "Alamat web Khanza tidak dapat dibuka. Periksa URL Web di Pengaturan.");
        }
        catch (Exception ex)
        {
            await Dialogs.InfoAsync(this, title, $"Gagal membuka web Khanza. {ex.Message}");
        }
    }

    private static MenuItem TopbarItem(string label, Action action)
    {
        var item = new MenuItem { Header = label };
        item.Click += (_, _) => action();
        return item;
    }

    private static void OpenTopbarMenu(Control anchor, ContextMenu menu)
    {
        menu.Placement = PlacementMode.BottomEdgeAlignedLeft;
        anchor.ContextMenu = menu;
        menu.Open(anchor);
    }

    /// <summary>Legacy "Program" menu: Ganti Password, Hak Akses Saya, Log Out, Keluar.</summary>
    private void ShowProgramMenu(Control anchor) => OpenTopbarMenu(anchor, BuildProgramMenu());

    private ContextMenu BuildProgramMenu()
    {
        MenuItem Item(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => action();
            return item;
        }

        var menu = new ContextMenu();
        menu.Items.Add(Item("🔑 Ganti Password", () =>
        {
            if (_user is not null) _ = new Modules.Akun.GantiPasswordWindow(_user).ShowDialog(this);
        }));
        menu.Items.Add(Item("🛡 Hak Akses Saya", () => _ = ShowHakAksesSayaAsync()));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("↩ Log Out", () => OnExitClick(null, new Avalonia.Interactivity.RoutedEventArgs())));
        menu.Items.Add(Item("✕ Keluar Aplikasi", Close));
        return menu;
    }

    private async System.Threading.Tasks.Task ShowHakAksesSayaAsync()
    {
        if (_user is null) return;
        var lines = new List<string>();
        for (var c = 0; c < LegacyMenuCatalog.Tiles.Length; c++)
        {
            var tiles = LegacyMenuCatalog.Tiles[c].Where(t => LegacyTilePermissions.CanSeeTile(_user, t.Key)).Select(t => t.Label).ToList();
            if (tiles.Count > 0) lines.Add($"{LegacyMenuCatalog.Categories[c]}  ({tiles.Count})\n   " + string.Join(", ", tiles));
        }
        var total = LegacyMenuCatalog.Tiles.Sum(t => t.Count(x => LegacyTilePermissions.CanSeeTile(_user, x.Key)));
        var win = new GramedikaWindow
        {
            Title = "Hak Akses Saya",
            Width = 760, Height = 560,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new DockPanel
            {
                Margin = new Thickness(12),
                Children =
                {
                    new TextBlock
                    {
                        [DockPanel.DockProperty] = Dock.Top, Margin = new Thickness(0, 0, 0, 8), FontWeight = FontWeight.Medium,
                        Text = $"{_user.DisplayName} - {(_user.IsAdminUtama ? "Admin Utama (semua akses)" : "Pegawai")} - {total} menu",
                    },
                    new ScrollViewer
                    {
                        Content = new SelectableTextBlock { Text = string.Join("\n\n", lines), TextWrapping = TextWrapping.Wrap },
                    },
                },
            },
        };
        await win.ShowDialog(this);
    }

    /// <summary>Mirrors the legacy "Anjungan & Antrian" dropdown; entries without a native version yet say so.</summary>
    private void ShowAntrianMenu(Control anchor) => OpenTopbarMenu(anchor, BuildAntrianMenu());

    private ContextMenu BuildAntrianMenu()
    {
        MenuItem Item(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => action();
            return item;
        }

        void Pending(string name) => _ = ShowNotImplementedAsync(name);
        void Board(SimrsGramedika.Data.AntrianBoardKind kind) => Modules.Antrian.AntrianBoards.Open(kind);

        var apotek = new MenuItem { Header = "Antrian Apotek" };
        apotek.Items.Add(Item("Antrian Apotek", Modules.Antrian.AntrianBoards.OpenApotek));
        apotek.Items.Add(Item("Antrian Apotek 2", () => Board(SimrsGramedika.Data.AntrianBoardKind.Apotek2)));
        apotek.Items.Add(Item("Antrian Apotek 2 Racikan", () => Board(SimrsGramedika.Data.AntrianBoardKind.Apotek2Racikan)));
        apotek.Items.Add(Item("Antrian Apotek 2 Non Racikan", () => Board(SimrsGramedika.Data.AntrianBoardKind.Apotek2NonRacikan)));

        var laborat = new MenuItem { Header = "Antrian Laborat" };
        laborat.Items.Add(Item("Laborat Patologi Klinis", () => Board(SimrsGramedika.Data.AntrianBoardKind.LabPk)));
        laborat.Items.Add(Item("Laborat Patologi Anatomi", () => Board(SimrsGramedika.Data.AntrianBoardKind.LabPa)));
        laborat.Items.Add(Item("Laborat Mikrobiologi & Bio Molekuler", () => Board(SimrsGramedika.Data.AntrianBoardKind.LabMb)));

        var menu = new ContextMenu();
        menu.Items.Add(Item("Anjungan Registrasi Mandiri", () => Pending("Anjungan Registrasi Mandiri")));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Cetak Antrian Loket", Modules.Antrian.AntrianBoards.OpenTiketLoket));
        menu.Items.Add(Item("Antrian Loket", Modules.Antrian.AntrianBoards.OpenLoket));
        menu.Items.Add(Item("Antrian Loket 2", Modules.Antrian.AntrianBoards.OpenLoket2));
        menu.Items.Add(Item("Antrian Unit/Poliklinik", () => SimrsGramedika.UI.Modules.Antrian.AntrianBoards.OpenUnit()));
        menu.Items.Add(Item("Antrian Unit/Poliklinik 2", () => Board(SimrsGramedika.Data.AntrianBoardKind.JadwalPoli)));
        menu.Items.Add(apotek);
        menu.Items.Add(laborat);
        menu.Items.Add(Item("Antrian Radiologi", () => Board(SimrsGramedika.Data.AntrianBoardKind.Radiologi)));
        if (FormKlinisUntuk("btnLayananKedokteranFisikRehabilitasi") is not null)
            menu.Items.Add(Item("Antrean Foto KFR", () => _ = OpenAntreanFotoKfrAsync()));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Verifikasi Digital Klaim", () => Pending("Verifikasi Digital Klaim")));

        return menu;
    }

    private async Task OpenAntreanFotoKfrAsync()
    {
        if (FormKlinisUntuk("btnLayananKedokteranFisikRehabilitasi") is not { } form || _user is not { } user) return;
        try
        {
            var kamera = new SimrsGramedika.Data.RekamMedis.KameraKfrService(DatabaseSettings.Load(), user);
            var noRawat = await kamera.KunjunganAntreanAsync();
            if (noRawat.Length == 0)
            {
                await Dialogs.InfoAsync(this, "Antrean Foto KFR", "Belum ada kunjungan di antrean foto.");
                return;
            }
            await OpenFormKlinisAsync(form, noRawat, () => { ShowPage(Page.Menu); return Task.CompletedTask; });
        }
        catch (Exception ex) { await Dialogs.InfoAsync(this, "Antrean Foto KFR", ex.Message); }
    }

    private async System.Threading.Tasks.Task OpenInformasiAsync(int tab = 0)
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.Informasi.InformasiView view)
        {
            view = new Modules.Informasi.InformasiView();
            view.BackRequested += (_, _) => ShowPage(Page.Menu);
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
        view.FindControl<TabControl>("InformasiTabs")!.SelectedIndex = tab;
        await view.ReloadAsync();
    }

    private void OpenAbout()
    {
        var pageHost = this.FindControl<ContentControl>("PageHost")!;

        if (pageHost.Content is not Modules.About.AboutView view)
        {
            view = new Modules.About.AboutView();
            view.BackRequested += (_, _) => ShowPage(Page.Menu);
            pageHost.Content = view;
        }

        ShowPage(Page.Feature);
    }

    /// <summary>Raised by the toolbar "Keluar" button — App swaps in the login window instead of quitting.</summary>
    public event EventHandler? LogoutRequested;

    private void OnExitClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (LogoutRequested is null) Close();
        else LogoutRequested.Invoke(this, EventArgs.Empty);
    }


    private async Task BukaBillingParsialRegistrasiAsync(AuthenticatedUser user, string noRawat)
    {
        try
        {
            var transaksi = new BillingParsialTransaksi(DatabaseSettings.Load(), user);
            var tunggakan = await transaksi.PeriksaPembukaanRegistrasiAsync(noRawat);
            if (tunggakan is not null)
            {
                if (user.HasPermission(SimrsGramedika.Data.PiutangPasienService.Izin))
                {
                    if (await Dialogs.ConfirmAsync(this, "Tunggakan Pasien",
                        "Pasien masih memiliki tunggakan. Bayar piutang tertua sekarang?", "Lanjut Billing Parsial"))
                    {
                        await new Modules.Kasir.PiutangWindow(user, tunggakan, batasiKunjungan: true).ShowDialog(this);
                        return;
                    }
                }
                else
                {
                    await Dialogs.InfoAsync(this, "Tunggakan Pasien",
                        "Pasien masih memiliki tunggakan. Pembayaran tunggakan memerlukan hak Bayar Piutang.");
                }
            }

            await new Modules.Kasir.BillingParsialWindow(user, noRawat).ShowDialog(this);
        }
        catch (Exception ex)
        {
            await Dialogs.InfoAsync(this, "Billing Parsial", ex.Message);
        }
    }

    private async Task HandlePatientMenuAsync(PatientMenuRequest request)
    {
        var host = this.FindControl<ContentControl>("PageHost")!;
        var source = host.Content;
        void Back(object? sender, EventArgs e)
        {
            host.Content = source;
            ShowPage(Page.Feature);
        }

        if (SimrsGramedika.Data.KomunikasiKatalog.Cari(request.TileKey) is { } komunikasi &&
            !string.IsNullOrWhiteSpace(request.NoRawat) && _user is { } pengguna &&
            (pengguna.HasPermission(komunikasi.Izin) || pengguna.HasPermission(komunikasi.IzinJawab)))
        {
            var layar = new Modules.RekamMedis.KomunikasiView(komunikasi, pengguna, request.NoRawat);
            layar.BackRequested += Back;
            await OpenFeatureAsync(layar, layar.ReloadAsync);
            return;
        }

        if (request.TileKey == "btnSKDPBPJS" && !string.IsNullOrWhiteSpace(request.NoRekamMedis) && _user is { } dokterKontrol &&
            dokterKontrol.HasPermission(SimrsGramedika.Data.SuratKontrolService.Izin))
        {
            var kontrol = new Modules.RekamMedis.SuratKontrolView(dokterKontrol, request.NoRekamMedis);
            kontrol.BackRequested += Back;
            await OpenFeatureAsync(kontrol, kontrol.ReloadAsync);
            return;
        }

        if (request.TileKey == "btnRekonsiliasiObat" && !string.IsNullOrWhiteSpace(request.NoRawat) && _user is { } apoteker &&
            (apoteker.HasPermission(SimrsGramedika.Data.RekonsiliasiObatService.Izin) || apoteker.HasPermission(SimrsGramedika.Data.RekonsiliasiObatService.IzinKonfirmasi)))
        {
            var rekon = new Modules.RekamMedis.RekonsiliasiObatView(apoteker, request.NoRawat);
            rekon.BackRequested += Back;
            await OpenFeatureAsync(rekon, rekon.ReloadAsync);
            return;
        }

        // Formulir yang sudah bisa diisi menggantikan laporan baca-saja untuk kunjungan yang diklik.
        if (request.Action is PatientMenuAction.Report or PatientMenuAction.Skrining &&
            !string.IsNullOrWhiteSpace(request.NoRawat) && FormKlinisUntuk(request.TileKey) is { } isian)
        {
            await OpenFormKlinisAsync(isian, request.NoRawat, () =>
            {
                Back(this, EventArgs.Empty);
                return Task.CompletedTask;
            });
            return;
        }

        switch (request.Action)
        {
            case PatientMenuAction.OperasiRalan when _user is { } operatorUser && operatorUser.HasPermission(SimrsGramedika.Data.OperasiService.Izin) &&
                !request.Ranap && !string.IsNullOrWhiteSpace(request.NoRawat):
                await new Modules.RawatInap.OperasiWindow(request.NoRawat, request.NoRekamMedis, request.NamaPasien,
                    operatorUser, ranap: false).ShowDialog(this);
                return;

            case PatientMenuAction.JadwalOperasi when _user?.HasPermission("booking_operasi") == true &&
                !request.Ranap && !string.IsNullOrWhiteSpace(request.NoRawat):
            case PatientMenuAction.PermintaanRanap when _user?.HasPermission("permintaan_ranap") == true &&
                !request.Ranap && !string.IsNullOrWhiteSpace(request.NoRawat):
                var spec = request.Action == PatientMenuAction.JadwalOperasi
                    ? SimrsGramedika.Data.MenuA.MenuASpecs.JadwalOperasi
                    : SimrsGramedika.Data.MenuA.MenuASpecs.PermintaanRanap;
                var booking = new Modules.Shared.MasterView(spec, noRawat: request.NoRawat);
                booking.BackRequested += Back;
                await OpenFeatureAsync(booking, booking.ReloadAsync);
                return;

            case PatientMenuAction.PemberianObat when _user?.HasPermission("beri_obat") == true &&
                !request.Ranap && !string.IsNullOrWhiteSpace(request.NoRawat):
                var pemberian = new Modules.Farmasi.DaftarResepView(request.NoRawat);
                pemberian.BackRequested += Back;
                await OpenFeatureAsync(pemberian, pemberian.ReloadAsync);
                return;

            case PatientMenuAction.PemberianObatRanap when _user?.HasPermission("beri_obat") == true &&
                request.Ranap && !string.IsNullOrWhiteSpace(request.NoRawat):
                var udd = new Modules.Farmasi.PemberianObatRanapView(request.NoRawat, _user);
                udd.BackRequested += Back;
                await OpenFeatureAsync(udd, udd.ReloadAsync);
                return;

            case PatientMenuAction.NoResep when _user?.HasPermission("resep_obat") == true &&
                !request.Ranap && !string.IsNullOrWhiteSpace(request.NoRawat):
                var noResepView = new Modules.Farmasi.NoResepView(request.NoRawat);
                noResepView.BackRequested += Back;
                await OpenFeatureAsync(noResepView, async () =>
                {
                    await noResepView.LoadDokterAsync();
                    await noResepView.ReloadAsync();
                });
                return;

            case PatientMenuAction.SepBpjs when _user?.HasPermission(SepBpjsReport.Izin) == true &&
                !string.IsNullOrWhiteSpace(request.NoRawat):
                var sep = new Modules.Bridging.SepView(_user, request.NoRawat, request.Ranap);
                sep.BackRequested += Back;
                await OpenFeatureAsync(sep, sep.ReloadAsync);
                return;
            case PatientMenuAction.SuratKontrolBpjs when _user?.HasPermission(SepBpjsReport.IzinKontrol) == true &&
                !string.IsNullOrWhiteSpace(request.NoRawat):
                var surat = new Modules.Bridging.SuratBpjsView(_user, spri: false, request.NoRawat);
                surat.BackRequested += Back;
                await OpenFeatureAsync(surat, surat.ReloadAsync);
                return;
            case PatientMenuAction.RujukanKeluarBpjs when _user?.HasPermission(SepBpjsReport.IzinRujukan) == true &&
                !string.IsNullOrWhiteSpace(request.NoRawat):
                var rujukan = new Modules.Bridging.RujukanKeluarView(_user, request.NoRawat);
                rujukan.BackRequested += Back;
                await OpenFeatureAsync(rujukan, rujukan.ReloadAsync);
                return;
            case PatientMenuAction.Report when request.TileKey is { } reportKey && _user is { } reportUser &&
                LegacyTilePermissions.CanSeeTile(reportUser, reportKey) &&
                Modules.Shared.ContextReports.TryGet(reportKey, out var contextReport):
                var reportView = new Modules.Shared.ReportView(contextReport,
                    contextReport.VisitSql is null || string.IsNullOrWhiteSpace(request.NoRawat) ? null : request.NoRawat,
                    Modules.Shared.ContextReports.IsPatientReport(reportKey) ? request.NoRekamMedis : null);
                reportView.BackRequested += Back;
                await OpenFeatureAsync(reportView, reportView.ReloadAsync);
                return;

            case PatientMenuAction.CatatanPasien when _user?.HasPermission("catatan_pasien") == true:
                await new Modules.Pasien.CatatanPasienWindow(request, _user).ShowDialog(this);
                return;

            case PatientMenuAction.DataRekamMedis when _user?.HasPermission("pasien") == true:
                var pasien = new Modules.Pasien.PasienView();
                pasien.BackRequested += Back;
                pasien.PatientMenuRequested += async (_, next) => await HandlePatientMenuAsync(next);
                await OpenFeatureAsync(pasien, () => pasien.SearchForAsync(request.NoRekamMedis));
                return;

            case PatientMenuAction.RiwayatPerawatan when _user?.HasPermission("resume_pasien") == true:
                await new Modules.Pasien.PatientHistoryWindow(request).ShowDialog(this);
                return;

            case PatientMenuAction.KamarInap when _user?.HasPermission("kamar_inap") == true:
                var ranap = new Modules.RawatInap.RawatInapView();
                ranap.BackRequested += Back;
                ranap.PatientMenuRequested += async (_, next) => await HandlePatientMenuAsync(next);
                await OpenFeatureAsync(ranap, async () =>
                {
                    await ranap.PrefillAdmitAsync(request.NoRawat);
                    await ranap.ReloadAsync();
                });
                return;

            case PatientMenuAction.TindakanRawatJalan when _user is { } user && user.HasPermission("tindakan_ralan"):
                var klinis = new Modules.RawatJalan.RawatJalanKunjunganView(request, user);
                klinis.BackRequested += Back;
                await OpenFeatureAsync(klinis, klinis.LoadAsync);
                return;

            case PatientMenuAction.TindakanDanPemeriksaan when _user?.HasPermission("tindakan_ralan") == true:
                var ralan = new Modules.RawatJalan.RawatJalanView();
                ralan.TampilkanAlurKunjungan();
                ralan.BackRequested += Back;
                ralan.PatientMenuRequested += async (_, next) => await HandlePatientMenuAsync(next);
                await OpenFeatureAsync(ralan, () => ralan.SelectVisitAsync(request.NoRawat));
                return;

            case PatientMenuAction.BillingParsial when _user is { } parsialUser && !request.Ranap &&
                !string.IsNullOrWhiteSpace(request.NoRawat):
                await BukaBillingParsialRegistrasiAsync(parsialUser, request.NoRawat);
                return;

            case PatientMenuAction.BillingPembayaran:
                var kasir = new Modules.Kasir.KasirView();
                kasir.BackRequested += Back;
                await OpenFeatureAsync(kasir, () => kasir.SearchForAsync(request.NoRawat));
                return;

            case PatientMenuAction.PeriksaLaboratorium when _user?.HasPermission("periksa_lab") == true &&
                !string.IsNullOrWhiteSpace(request.NoRawat):
                await OpenRegistrationLabAsync(SimrsGramedika.Data.LabCategory.PK, request.NoRawat, Back);
                return;

            case PatientMenuAction.PeriksaLaboratoriumPa when _user?.HasPermission("pemeriksaan_lab_pa") == true &&
                !string.IsNullOrWhiteSpace(request.NoRawat):
                await OpenRegistrationLabAsync(SimrsGramedika.Data.LabCategory.PA, request.NoRawat, Back);
                return;

            case PatientMenuAction.PeriksaLaboratoriumMb when _user?.HasPermission("pemeriksaan_lab_mb") == true &&
                !string.IsNullOrWhiteSpace(request.NoRawat):
                await OpenRegistrationLabAsync(SimrsGramedika.Data.LabCategory.MB, request.NoRawat, Back);
                return;

            case PatientMenuAction.PeriksaRadiologi when _user?.HasPermission("periksa_radiologi") == true &&
                !string.IsNullOrWhiteSpace(request.NoRawat):
                var radiologi = new Modules.Radiologi.PeriksaRadiologiFormView();
                radiologi.BackRequested += Back;
                radiologi.SavedRequested += Back;
                await OpenFeatureAsync(radiologi, () => radiologi.PrefillAsync(request.NoRawat, null));
                return;

            case PatientMenuAction.PermintaanLab when _user is { } labUser && labUser.HasPermission("permintaan_lab") &&
                !string.IsNullOrWhiteSpace(request.NoRawat):
                await ShowRegistrationOrderAsync(request, labUser, SimrsGramedika.Data.JenisOrderRalan.LabPk, "Permintaan Laboratorium");
                return;

            case PatientMenuAction.PermintaanRadiologi when _user is { } radUser && radUser.HasPermission("permintaan_radiologi") &&
                !string.IsNullOrWhiteSpace(request.NoRawat):
                await ShowRegistrationOrderAsync(request, radUser, SimrsGramedika.Data.JenisOrderRalan.Radiologi, "Permintaan Radiologi");
                return;

            case PatientMenuAction.ResepDokter when _user is { } resepUser && resepUser.HasPermission("resep_dokter") &&
                !string.IsNullOrWhiteSpace(request.NoRawat):
                await ShowRegistrationOrderAsync(request, resepUser, SimrsGramedika.Data.JenisOrderRalan.Resep, "Input Resep Dokter");
                return;

            case PatientMenuAction.CopyResep when _user is { } salinUser && salinUser.HasPermission("resep_dokter") &&
                !request.Ranap && !string.IsNullOrWhiteSpace(request.NoRawat):
                await ShowRegistrationOrderAsync(request, salinUser, SimrsGramedika.Data.JenisOrderRalan.Resep, "Copy Resep", salinResep: true);
                return;
        }
    }

    private Task OpenRegistrationLabAsync(SimrsGramedika.Data.LabCategory category, string noRawat, EventHandler back)
    {
        var form = new Modules.Laboratorium.PeriksaLabFormView(category);
        form.BackRequested += back;
        form.SavedRequested += back;
        return OpenFeatureAsync(form, () => form.PrefillAsync(noRawat, null));
    }

    private Task ShowRegistrationOrderAsync(PatientMenuRequest request, AuthenticatedUser user,
        SimrsGramedika.Data.JenisOrderRalan jenis, string title, bool salinResep = false)
    {
        var header = new TextBlock
        {
            Text = $"{request.NamaPasien}  ·  No. RM {request.NoRekamMedis}  ·  No. Rawat {request.NoRawat}" +
                (request.Ranap ? "  ·  Rawat Inap" : ""),
            Classes = { "pageSubtitle" },
            Margin = new Avalonia.Thickness(10, 10, 10, 0),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        };
        DockPanel.SetDock(header, Dock.Top);
        var window = new GramedikaWindow
        {
            Title = request.Ranap ? $"{title} Rawat Inap" : title,
            Width = 980,
            Height = 710,
            MinWidth = 670,
            MinHeight = 530,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new ContentControl
            {
                Classes = { "biruTegas" },
                HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Stretch,
                Content = new DockPanel
                {
                    Children = { header, new Modules.RawatJalan.OrderRalanView(request.NoRawat, request.NoRekamMedis, user, jenis, request.Ranap, salinResep) },
                },
            },
        };
        return window.ShowDialog(this);
    }

    private async System.Threading.Tasks.Task ShowNotImplementedAsync(string label)
    {
        var dialog = new GramedikaWindow
        {
            Width = 320,
            Height = 140,
            Title = label,
            Content = new TextBlock
            {
                Text = $"\"{label}\" belum diimplementasikan di tahap scaffold ini.",
                Margin = new Thickness(16),
                TextWrapping = TextWrapping.Wrap,
            }
        };
        await dialog.ShowDialog(this);
    }
}
