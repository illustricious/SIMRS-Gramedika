using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Kepegawaian;
using SimrsGramedika.UI.Modules.Kepegawaian;
using SimrsGramedika.UI.Modules.RawatJalan;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.Tests;

/// <summary>
/// Builds every menu [C] screen in a headless Avalonia app (catches runtime layout/constructor errors).
/// With SIMRS_DB_SMOKE=1 the screens also load data; SIMRS_SCREENSHOT_DIR saves a PNG per screen.
/// </summary>
[Collection("DatabaseSettingsStore")] // screens read the saved profile; don't overlap with the store tests
public class MenuCScreensTests
{
    [Fact]
    public void AllMenuCScreens_Build()
    {
        var errors = new List<string>();
        var thread = new Thread(() =>
        {
            AppBuilder.Configure<SimrsGramedika.UI.App>()
                .UseSkia()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
                .SetupWithoutStarting();

            var withDb = Environment.GetEnvironmentVariable("SIMRS_DB_SMOKE") == "1";
            var shots = Environment.GetEnvironmentVariable("SIMRS_SCREENSHOT_DIR");
            var screens = SimrsGramedika.Data.MenuA.MenuASpecs.Tiles
                .Select(kv => ("A_" + kv.Key, (PageView)new SimrsGramedika.UI.Modules.Informasi.MenuAView(kv.Value)))
                .Append(("A_sesiKfr", new SimrsGramedika.UI.Modules.Informasi.MenuAView(SimrsGramedika.Data.MenuA.MenuASpecs.SesiKfr)))
                .Concat(MenuCSpecs.Masters.Select(kv => (kv.Key, (PageView)new MasterView(kv.Value))))
                .Concat(MenuCSpecs.Reports.Select(kv => (kv.Key, (PageView)new ReportView(kv.Value))))
                .Append(("btnPenggajian", new PenggajianView()))
                .Append(("Dashboard_BedJadwal", (PageView)new SimrsGramedika.UI.Modules.Informasi.DashboardInformasiView(
                    "Info Bed & Jadwal Dokter", [SimrsGramedika.Data.Master.DashboardSpecs.BedKelas, SimrsGramedika.Data.Master.DashboardSpecs.JadwalDokter])))
                .Append(("Dashboard_MobileJkn", (PageView)new SimrsGramedika.UI.Modules.Informasi.DashboardInformasiView(
                    "Antrean Mobile JKN", [SimrsGramedika.Data.Master.DashboardSpecs.AntreanMobileJkn])))
                .Append(("btnSKPPenilaianPegawai", new SkpPenilaianView()))
                .Append(("btnSKPRekapitulasiPenilaian", new SkpRekapView()))
                .Concat(SimrsGramedika.Data.Farmasi.MenuDSpecs.Masters.Select(kv => ("D_" + kv.Key, (PageView)new MasterView(kv.Value))))
                .Concat(SimrsGramedika.Data.Farmasi.MenuDSpecs.Reports.Select(kv => ("D_" + kv.Key, (PageView)new ReportView(kv.Value))))
                .Append(("D_DaftarResep", (PageView)new SimrsGramedika.UI.Modules.Farmasi.DaftarResepView()))
                .Append(("D_btnPemesanan", (PageView)new SimrsGramedika.UI.Modules.Farmasi.PenerimaanView()))
                .Append(("D_btnPembelian", (PageView)new SimrsGramedika.UI.Modules.Farmasi.PembelianView()))
                .Append(("D_btnReturBeli", (PageView)new SimrsGramedika.UI.Modules.Farmasi.ReturBeliView()))
                .Append(("D_btnReturJual", (PageView)new SimrsGramedika.UI.Modules.Farmasi.ReturJualView()))
                .Append(("D_btnPiutang", (PageView)new SimrsGramedika.UI.Modules.Farmasi.PiutangObatView()))
                .Append(("U_DatabaseBackup", (PageView)new SimrsGramedika.UI.Modules.Pengaturan.DatabaseBackupView()))
                .Append(("M_btnLahir", (PageView)new SimrsGramedika.UI.Modules.RekamMedis.KelahiranBayiView()))
                .Append(("M_MasterSekolah", (PageView)new SimrsGramedika.UI.Modules.RekamMedis.MasterSekolahView(new SimrsGramedika.Config.DatabaseSettings())))
                .Append(("M_SkriningMerokokSekolah", (PageView)new SimrsGramedika.UI.Modules.RekamMedis.FormKlinisView(
                    SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Cari("btnSkriningMerokokUsiaSekolah")!, "R1",
                    new AuthenticatedUser { IsAdminUtama = true })))
                .Append(("M_CatatanMpp", (PageView)new SimrsGramedika.UI.Modules.RekamMedis.FormKlinisView(
                    SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Cari("btnSkriningMPPFormB")!, "R1",
                    new AuthenticatedUser { IsAdminUtama = true })))
                .Append(("M_PengkajianPaskaOperasi", (PageView)new SimrsGramedika.UI.Modules.RekamMedis.FormKlinisView(
                    SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Cari("btnCatatanPengkajianPaskaOperasi")!, "R1",
                    new AuthenticatedUser { IsAdminUtama = true })))
                .Append(("M_KeperawatanGeriatri", (PageView)new SimrsGramedika.UI.Modules.RekamMedis.FormKlinisView(
                    SimrsGramedika.Data.RekamMedis.FormKeperawatanGeriatri.PenilaianAwal, "R1",
                    new AuthenticatedUser { IsAdminUtama = true })))
                .Append(("M_EdukasiPasienKeluargaRJ", (PageView)new SimrsGramedika.UI.Modules.RekamMedis.FormKlinisView(
                    SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Cari("btnEdukasiPasienKeluargaRJ")!, "R1",
                    new AuthenticatedUser { IsAdminUtama = true })))
                .Append(("M_PenilaianUlangNyeri", (PageView)new SimrsGramedika.UI.Modules.RekamMedis.FormKlinisView(
                    SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Cari("btnPenilaianUlangNyeri")!, "R1",
                    new AuthenticatedUser { IsAdminUtama = true })))
                .Append(("M_LaporanTindakan", (PageView)new SimrsGramedika.UI.Modules.RekamMedis.FormKlinisView(
                    SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Cari("btnLaporanTindakan")!, "R1",
                    new AuthenticatedUser { IsAdminUtama = true })))
                .Append(("M_LayananKfr", (PageView)new SimrsGramedika.UI.Modules.RekamMedis.FormKlinisView(
                    SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Cari("btnLayananKedokteranFisikRehabilitasi")!, "R1",
                    new AuthenticatedUser { IsAdminUtama = true })))
                .Append(("M_AdmisiSkoringTolac", (PageView)new SimrsGramedika.UI.Modules.RekamMedis.FormKlinisView(
                    SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Cari("btnAdmisiSkoringTOLAC")!, "R1",
                    new AuthenticatedUser { IsAdminUtama = true })))
                .Append(("M_HasilPersalinanTolac", (PageView)new SimrsGramedika.UI.Modules.RekamMedis.FormKlinisView(
                    SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Cari("btnHasilPersalinanTOLAC")!, "R1",
                    new AuthenticatedUser { IsAdminUtama = true })))
                .Append(("M_DaftarAdmisiTolac", (PageView)new ReportView(
                    SimrsGramedika.Data.Master.MenuMSpecs.Reports["btnAdmisiSkoringTOLAC"])))
                .Append(("M_DaftarHasilTolac", (PageView)new ReportView(
                    SimrsGramedika.Data.Master.MenuMSpecs.Reports["btnHasilPersalinanTOLAC"])))
                .Append(("M_ChecklistPreOperasi", (PageView)new SimrsGramedika.UI.Modules.RekamMedis.FormKlinisView(
                    SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Cari("btnChecklistPreOperasi")!, "R1",
                    new AuthenticatedUser { IsAdminUtama = true })))
                .Concat(SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Semua
                    .Where(f => f.Tile is "btnHemodialisa" or "btnChecklistKesiapanAnestesi" or "btnSkorAldrettePascaAnestesi"
                        or "btnSkorStewardPascaAnestesi" or "btnSkorBromagePascaAnestesi"
                        or "btnTimeOutSebelumInsisi" or "btnSignOutSebelumMenutupLuka" or "btnCatatanPersalinan"
                        or "btnDokumentasiTindakanESWL" or "btnPenilaianAwalMedisRalanRehabMedik")
                    .Select(f => ("M_" + f.Tile, (PageView)new SimrsGramedika.UI.Modules.RekamMedis.FormKlinisView(
                        f, "R1", new AuthenticatedUser { IsAdminUtama = true }))))
                .Append(("D_btnPermintaanStokObatPasien", (PageView)new SimrsGramedika.UI.Modules.Farmasi.PermintaanStokPasienView()))
                .Concat(SimrsGramedika.Data.Farmasi.MenuDLists.Masters.Select(kv => ("D_" + kv.Key, (PageView)new MasterView(kv.Value))))
                .Concat(SimrsGramedika.Data.Farmasi.MenuDLists.Reports.Select(kv => ("D_" + kv.Key, (PageView)new ReportView(kv.Value))))
                .Concat(SimrsGramedika.Data.Inventaris.MenuESpecs.Masters.Select(kv => ("E_" + kv.Key, (PageView)new MasterView(kv.Value))))
                .Concat(SimrsGramedika.Data.Inventaris.MenuESpecs.Reports.Select(kv => ("E_" + kv.Key, (PageView)new ReportView(kv.Value))))
                .Concat(SimrsGramedika.Data.Inventaris.MenuFSpecs.Masters.Select(kv => ("F_" + kv.Key, (PageView)new MasterView(kv.Value))))
                .Concat(SimrsGramedika.Data.Inventaris.MenuFSpecs.Reports.Select(kv => ("F_" + kv.Key, (PageView)new ReportView(kv.Value))))
                .Concat(SimrsGramedika.Data.Inventaris.MenuGSpecs.Masters.Select(kv => ("G_" + kv.Key, (PageView)new MasterView(kv.Value))))
                .Concat(SimrsGramedika.Data.Inventaris.MenuGSpecs.Reports.Select(kv => ("G_" + kv.Key, (PageView)new ReportView(kv.Value))))
                .Concat(SimrsGramedika.Data.Parkir.MenuHSpecs.Masters.Select(kv => ("H_" + kv.Key, (PageView)(
                    kv.Key == SimrsGramedika.Data.Parkir.MenuHSpecs.JenisParkirKey
                        ? new SimrsGramedika.UI.Modules.Parkir.JenisParkirView()
                        : new MasterView(kv.Value)))))
                .Append(("H_btnParkirMasuk", (PageView)new SimrsGramedika.UI.Modules.Parkir.ParkirMasukView()))
                .Concat(SimrsGramedika.Data.Inventaris.MenuSSpecs.Masters.Select(kv => ("S_" + kv.Key, (PageView)new MasterView(kv.Value))))
                .Concat(SimrsGramedika.Data.Inventaris.MenuSSpecs.Reports.Select(kv => ("S_" + kv.Key, (PageView)new ReportView(kv.Value))))
                .Concat(SimrsGramedika.Data.Master.MenuKSpecs.Masters.Select(kv => ("K_" + kv.Key, (PageView)new MasterView(kv.Value))))
                .Concat(SimrsGramedika.Data.Master.MenuKSpecs.Reports.Select(kv => ("K_" + kv.Key, (PageView)new ReportView(kv.Value))))
                .Concat(SimrsGramedika.Data.Master.MenuKExtraSpecs.Masters.Select(kv => ("K2_" + kv.Key, (PageView)new MasterView(kv.Value))))
                .Concat(SimrsGramedika.Data.Master.MenuKPayablesSpecs.Reports.Select(kv => ("K2_" + kv.Key, (PageView)new ReportView(kv.Value))))
                .Concat(SimrsGramedika.Data.Master.MenuKFinanceSpecs.Reports.Select(kv => ("K3_" + kv.Key, (PageView)new ReportView(kv.Value))))
                .Append(("K3_btnPostingJurnal", (PageView)new SimrsGramedika.UI.Modules.Keuangan.PostingJurnalView()))
                .Concat(SimrsGramedika.Data.Master.MenuNRSpecs.Masters.Select(kv => ("NR_" + kv.Key, (PageView)new MasterView(kv.Value))))
                .Concat(SimrsGramedika.Data.Master.MenuNRSpecs.Reports.Select(kv => ("NR_" + kv.Key, (PageView)new ReportView(kv.Value))))
                .Concat(SimrsGramedika.Data.Master.MenuQSpecs.Masters.Select(kv => ("Q_" + kv.Key, (PageView)new MasterView(kv.Value))))
                .Concat(SimrsGramedika.Data.Master.MenuQSpecs.Reports.Select(kv => ("Q_" + kv.Key, (PageView)new ReportView(kv.Value))))
                .Concat(SimrsGramedika.Data.Master.MenuPSpecs.Masters.Select(kv => ("P_" + kv.Key, (PageView)new MasterView(kv.Value))))
                .Concat(SimrsGramedika.Data.Master.MenuPSpecs.Reports.Select(kv => ("P_" + kv.Key, (PageView)new ReportView(kv.Value))))
                .Concat(SimrsGramedika.Data.Master.MenuOSpecs.Reports.Select(kv => ("O_" + kv.Key, (PageView)new ReportView(kv.Value))))
                .Concat(Enum.GetValues<SimrsGramedika.Data.Farmasi.StokMode>()
                    .Select(m => ("D_" + m, (PageView)new SimrsGramedika.UI.Modules.Farmasi.StokTransaksiView(m))));

            foreach (var (key, view) in screens)
            {
                try
                {
                    var w = new Window { Width = 1400, Height = 820, Content = view };
                    w.Show();
                    if (key == "M_KeperawatanGeriatri")
                    {
                        var kosongkan = w.GetVisualDescendants().OfType<Button>()
                            .Single(b => b.Content?.ToString() == "Kosongkan");
                        kosongkan.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                    if (withDb)
                    {
                        var t = view.ReloadAsync();
                        var until = DateTime.Now.AddSeconds(20);
                        while (!t.IsCompleted && DateTime.Now < until) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(5); }
                        t.GetAwaiter().GetResult();
                    }
                    Dispatcher.UIThread.RunJobs();
                    if (shots is { Length: > 0 })
                    {
                        Directory.CreateDirectory(shots);
                        w.CaptureRenderedFrame()?.Save(Path.Combine(shots, key + ".png"));
                    }
                    w.Close();
                }
                catch (Exception ex) { errors.Add($"{key}: {ex.GetType().Name}: {ex.Message}"); }
            }

            try { VerifyKasirDoubleClick(); }
            catch (Exception ex) { errors.Add($"Kasir double click: {ex}"); }
            try { VerifyPatientContextMenu(); }
            catch (Exception ex) { errors.Add($"Patient context menu: {ex}"); }
            try { VerifyRegistrasiPatientPicker(); }
            catch (Exception ex) { errors.Add($"Registrasi patient picker: {ex}"); }
            try { VerifyServiceFooters(); }
            catch (Exception ex) { errors.Add($"Bilah bawah layanan: {ex}"); }
            try { VerifyTopbarMenus(); }
            catch (Exception ex) { errors.Add($"Topbar: {ex}"); }
            try { VerifyLogoutAntrean(); }
            catch (Exception ex) { errors.Add($"Logout antrean: {ex}"); }
            try { VerifySecondaryChrome(); }
            catch (Exception ex) { errors.Add($"Bilah judul dialog: {ex}"); }
            try { VerifyLoginTheme(); }
            catch (Exception ex) { errors.Add($"Tema login: {ex}"); }
        });
        thread.Start();
        thread.Join();
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }

    private static void VerifyLogoutAntrean()
    {
        var papan = new Window();
        var operatorWindow = new Window();
        papan.Show(); operatorWindow.Show();
        SimrsGramedika.UI.Modules.Antrian.AntrianBoards.MulaiSesi();
        var aktivitas = SimrsGramedika.UI.Modules.Antrian.AntrianBoards.MulaiAktivitas();
        Assert.NotNull(aktivitas);
        try
        {
            var logout = SimrsGramedika.UI.Modules.Antrian.AntrianBoards.TungguDanTutupAsync([papan, operatorWindow]);
            Assert.False(logout.IsCompleted);
            Assert.False(papan.IsEnabled);
            Assert.False(operatorWindow.IsEnabled);
            Assert.Null(SimrsGramedika.UI.Modules.Antrian.AntrianBoards.MulaiAktivitas());
            aktivitas.Dispose();
            var batas = DateTime.UtcNow.AddSeconds(5);
            while (!logout.IsCompleted && DateTime.UtcNow < batas) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); }
            Assert.True(logout.IsCompletedSuccessfully);
            Assert.False(papan.IsVisible);
            Assert.False(operatorWindow.IsVisible);
            SimrsGramedika.UI.Modules.Antrian.AntrianBoards.MulaiSesi();
            using var setelahLogin = SimrsGramedika.UI.Modules.Antrian.AntrianBoards.MulaiAktivitas();
            Assert.NotNull(setelahLogin);
        }
        finally
        {
            aktivitas.Dispose();
            papan.Close(); operatorWindow.Close();
            SimrsGramedika.UI.Modules.Antrian.AntrianBoards.MulaiSesi();
        }
    }

    private static void VerifySecondaryChrome()
    {
        var owner = new Window { Width = 600, Height = 480 };
        owner.Show();
        try
        {
            var picker = new SimrsGramedika.UI.Controls.SearchPickerDialog();
            var original = picker.Content;
            var modal = picker.ShowDialog(owner);
            Dispatcher.UIThread.RunJobs();
            Assert.Same(original, picker.BodyContent);
            Assert.NotNull(picker.FindControl<ListBox>("ResultsList"));
            if (OperatingSystem.IsMacOS())
            {
                Assert.Empty(picker.GetVisualDescendants().OfType<SimrsGramedika.UI.Controls.WindowButtons>());
                picker.Close();
                Dispatcher.UIThread.RunJobs();
                Assert.True(modal.IsCompletedSuccessfully);
                return;
            }
            var chrome = picker.GetVisualDescendants().OfType<SimrsGramedika.UI.Controls.WindowButtons>().Single();
            var close = chrome.Children.OfType<Button>().Single(b => b.Name == "CloseButton");
            close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.True(modal.IsCompletedSuccessfully);
        }
        finally { owner.Close(); }
    }

    private static void VerifyLoginTheme()
    {
        var app = Application.Current!;
        var previousTheme = app.RequestedThemeVariant;
        try
        {
            app.RequestedThemeVariant = SimrsGramedika.UI.Appearance.Green;
            var login = new SimrsGramedika.UI.LoginWindow { Width = 1240, Height = 760, WindowState = WindowState.Normal };
            login.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                var foto = login.FindControl<Border>("PhotoPanel")!;
                var serverPicker = Assert.Single(login.GetVisualDescendants().OfType<ComboBox>());
                Assert.Equal("ServerBox", serverPicker.Name);
                Assert.True(foto.IsVisible);
                Assert.Equal(SimrsGramedika.UI.Appearance.Green, login.ActualThemeVariant);

                foreach (var (name, theme, color) in new[]
                {
                    ("Biru", Avalonia.Styling.ThemeVariant.Light, "#F1F5FB"),
                    ("Hijau", SimrsGramedika.UI.Appearance.Green, "#EAF5ED"),
                    ("Pink", SimrsGramedika.UI.Appearance.Pink, "#FAEDF3"),
                    ("Gelap", Avalonia.Styling.ThemeVariant.Dark, "#121A25"),
                })
                {
                    app.RequestedThemeVariant = theme;
                    Dispatcher.UIThread.RunJobs();
                    var brush = Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(login.Background);
                    Assert.Equal(Avalonia.Media.Color.Parse(color), brush.Color);
                    Assert.Equal(name != "Gelap", login.FindControl<SimrsGramedika.UI.Controls.WindowButtons>("LoginWindowButtons")!.Terang);
                    AmbilGambar(login, name);
                }
                login.Width = 390;
                Dispatcher.UIThread.RunJobs();
                Assert.False(foto.IsVisible);
                Assert.True(serverPicker.IsVisible);
                Assert.Equal(2, Grid.GetColumnSpan(login.FindControl<Grid>("FormSide")!));
                AmbilGambar(login, "Ringkas");
            }
            finally { login.Close(); }
        }
        finally
        {
            app.RequestedThemeVariant = previousTheme;
        }

        static void AmbilGambar(Window window, string nama)
        {
            if (Environment.GetEnvironmentVariable("SIMRS_LOGIN_SCREENSHOT_DIR") is not { Length: > 0 } dir) return;
            Directory.CreateDirectory(dir);
            using var gambar = window.CaptureRenderedFrame();
            gambar?.Save(Path.Combine(dir, $"login-{nama}.png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        }
    }

    private static void VerifyTopbarMenus()
    {
        var userAwal = AppSession.CurrentUser;
        var window = new SimrsGramedika.UI.MainWindow(new AuthenticatedUser { UserId = "UJI" });
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var native = window.BuildMacMenu();
            Assert.Equal(new[] { "Program", "Presensi Pegawai", "Informasi", "Anjungan & Antrian", "Bantuan", "Tema" },
                native.Items.OfType<NativeMenuItem>().Select(i => i.Header));
            Assert.Contains(native.Items.OfType<NativeMenuItem>().Single(i => i.Header == "Anjungan & Antrian")
                .Menu!.Items.OfType<NativeMenuItem>(), i => i.Header == "Cetak Antrian Loket");
            if (OperatingSystem.IsMacOS()) return;
            var titleBar = window.FindControl<Border>("TitleBar")!;
            foreach (var button in titleBar.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("shortcut")))
            {
                var center = button.TranslatePoint(new Point(0, button.Bounds.Height / 2), titleBar)!.Value;
                Assert.InRange(Math.Abs(center.Y - (titleBar.Bounds.Height - titleBar.BorderThickness.Bottom) / 2), 0, 1);
            }

            ContextMenu Buka(string label)
            {
                var tombol = window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, label));
                tombol.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                var menu = Assert.IsType<ContextMenu>(tombol.ContextMenu);
                Assert.True(menu.IsOpen);
                return menu;
            }

            var presensi = Buka("Presensi Pegawai");
            Assert.Equal(new[] { "Presensi Pegawai", "Input Presensi (Portal Khanza sementara)", "Belum Datang", "Sudah Pulang", "Rekap Bulanan", "Rekap Kehadiran", "Pengajuan Cuti" },
                presensi.Items.OfType<MenuItem>().Select(i => i.Header?.ToString()));
            Assert.True(presensi.Items.OfType<MenuItem>().Last().IsEnabled);
            presensi.Close();
            var informasi = Buka("Informasi");
            Assert.Equal(6, informasi.Items.OfType<MenuItem>().Single(i => Equals(i.Header, "Tarif")).Items.Count);
            var dashboard = informasi.Items.OfType<MenuItem>().Single(i => Equals(i.Header, "Dashboard"));
            Assert.Equal(new[] { "Jadwal Praktek Dokter", "Info Bed 1", "Info Bed 2", "Info Jadwal Dokter", "Info Bed & Jadwal Dokter" },
                dashboard.Items.OfType<MenuItem>().Select(i => i.Header?.ToString()));
            informasi.Close();
            var antrean = Buka("Anjungan & Antrian");
            Assert.Contains(antrean.Items.OfType<MenuItem>(), i => Equals(i.Header, "Antrian Loket 2") && i.IsEnabled);
            Assert.Contains(antrean.Items.OfType<MenuItem>(), i => Equals(i.Header, "Cetak Antrian Loket") && i.IsEnabled);
            var apotek = antrean.Items.OfType<MenuItem>().Single(i => Equals(i.Header, "Antrian Apotek"));
            Assert.Contains(apotek.Items.OfType<MenuItem>(), i => Equals(i.Header, "Antrian Apotek") && i.IsEnabled);
            Assert.Equal("Antrian Apotek", new SimrsGramedika.UI.Modules.Antrian.AntrianLoketWindow(apotek: true).Title);
            antrean.Close();
            Assert.IsType<StackPanel>(new SimrsGramedika.UI.Modules.Antrian.AntrianLoket2Window().Content);
            Assert.IsType<Grid>(new SimrsGramedika.UI.Modules.Antrian.AntreanUnitWindow().Content);
            Assert.IsType<StackPanel>(new SimrsGramedika.UI.Modules.Antrian.TiketLoketWindow().Content);
        }
        finally
        {
            window.Close();
            AppSession.CurrentUser = userAwal;
        }
    }

    private static void VerifyRegistrasiPatientPicker()
    {
        var view = new SimrsGramedika.UI.Modules.Registrasi.RegistrasiView();
        var window = new Window { Content = view, Width = 1400, Height = 900 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var picker = view.FindControl<Button>("PilihPasienButton")!;
            var rm = view.FindControl<TextBox>("InputNoRekamMedisBox")!;
            Assert.False(picker.IsEnabled);
            view.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Baru"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.True(picker.IsEnabled);
            Assert.False(rm.IsReadOnly);
            view.FindControl<TextBox>("InputNamaPasienBox")!.Text = "Pasien sebelumnya";
            view.FindControl<TextBox>("InputPenanggungJawabBox")!.Text = "PJ sebelumnya";
            rm.Text = "RM-BARU";
            Dispatcher.UIThread.RunJobs();
            Assert.True(string.IsNullOrEmpty(view.FindControl<TextBox>("InputNamaPasienBox")!.Text));
            Assert.True(string.IsNullOrEmpty(view.FindControl<TextBox>("InputPenanggungJawabBox")!.Text));
            var tabs = view.FindControl<TabControl>("RegistrasiTabs")!;
            tabs.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            Assert.False(view.FindControl<WrapPanel>("RegistrasiActions")!.IsEnabled);
            Assert.False(view.FindControl<Avalonia.Controls.Primitives.ToggleButton>("InputDataToggle")!.IsEnabled);
        }
        finally { window.Close(); }
    }

    private static void VerifyServiceFooters()
    {
        var userAwal = AppSession.CurrentUser;
        AppSession.CurrentUser = new AuthenticatedUser { IsAdminUtama = true };
        var host = new ContentControl();
        var window = new Window { Content = host, Width = 1100, Height = 760 };
        window.Show();
        try
        {
            var screens = new (UserControl View, string Grid, string? Menu, string? Item)[]
            {
                (new SimrsGramedika.UI.Modules.Registrasi.RegistrasiView(), "RegistrasiGrid", "Lainnya", "Periksa Rawat Jalan"),
                (new SimrsGramedika.UI.Modules.Igd.IgdView(), "IgdGrid", null, null),
                (new TindakanRalanView(), "DokterGrid", null, null),
                (new RawatJalanView(), "QueueGrid", "Lainnya", "5 SOAPIE Ranap"),
                (new SimrsGramedika.UI.Modules.RawatInap.RawatInapView(), "RawatInapGrid", "Lainnya", "Billing / Kasir"),
            };
            foreach (var (view, gridName, menuLabel, itemLabel) in screens)
            {
                host.Content = view;
                Dispatcher.UIThread.RunJobs();
                var grid = view.FindControl<DataGrid>(gridName)!;
                Assert.Equal(26, grid.RowHeight);
                Assert.Equal(12, grid.FontSize);
                Assert.Equal(DataGridGridLinesVisibility.Horizontal, grid.GridLinesVisibility);
                Assert.True(grid.CanUserResizeColumns);
                Assert.True(grid.Bounds.Width > 1000 && grid.Bounds.Height > 450, gridName);

                var buttons = view.GetVisualDescendants().OfType<Button>().ToList();
                Assert.Single(buttons, b => Equals(b.Content, "Keluar"));
                if (menuLabel is null) continue;
                var button = buttons.Single(b => Equals(b.Content, menuLabel));
                var menu = Assert.IsType<MenuFlyout>(button.Flyout);
                menu.ShowAt(button);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(menu.Items.OfType<MenuItem>(), i => Equals(i.Header, itemLabel) && i.IsVisible && i.IsEnabled);
                menu.Hide();
            }

            var embedded = new RawatJalanView(embedded: true);
            host.Content = embedded;
            Dispatcher.UIThread.RunJobs();
            Assert.True(embedded.FindControl<Border>("InputDataPanel")!.IsVisible);
            Assert.False(embedded.FindControl<Border>("QueueArea")!.IsVisible);
        }
        finally
        {
            window.Close();
            AppSession.CurrentUser = userAwal;
        }
    }

    private static void VerifyPopupStyle(ContextMenu menu, MenuItem group, string surface, string highlight, string ink)
    {
        static void Color(Avalonia.Media.IBrush? brush, string expected) =>
            Assert.Equal(Avalonia.Media.Color.Parse(expected), Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(brush).Color);

        Color(menu.Background, surface);
        Assert.InRange(group.Bounds.Height, 25d, 28d);
        group.IsSubMenuOpen = true;
        Dispatcher.UIThread.RunJobs();
        try
        {
            var popup = group.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Popup>()
                .Single(p => p.Name == "PART_Popup");
            var submenu = Assert.IsType<Border>(popup.Child);
            Color(submenu.Background, surface);
            Assert.Equal(new Thickness(3), submenu.Padding);
            var row = group.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_LayoutRoot");
            Color(row.Background, highlight);
            var chevron = group.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single(p => p.Name == "PART_ChevronPath");
            Color(chevron.Fill, ink);
        }
        finally
        {
            group.IsSubMenuOpen = false;
        }
    }


    private static void VerifyKasirDoubleClick()
    {
        var view = new SimrsGramedika.UI.Modules.Kasir.KasirView();
        var window = new Window { Content = view };
        var oldUser = AppSession.CurrentUser;
        AppSession.CurrentUser = new() { Permissions = new HashSet<string> { "kasir_ralan" } };
        try
        {
            var field = view.GetType().GetField("_current", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            field.SetValue(view, new SimrsGramedika.Data.KasirBillItem("UJI", "RM-UJI", "Pasien Uji", 100, 0, 100, "Belum Bayar"));
            var akun = view.FindControl<ComboBox>("AkunBayarBox")!;
            akun.ItemsSource = new[] { "Tunai" };
            akun.SelectedIndex = 0;
            var button = view.FindControl<Button>("BayarButton")!;
            window.Show();
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(button.IsEnabled);
            var dialog = Assert.Single(window.OwnedWindows.OfType<Window>());
            Assert.Equal("Konfirmasi Pelunasan", dialog.Title);
            dialog.Close();
        }
        finally
        {
            window.Close();
            AppSession.CurrentUser = oldUser;
        }
    }

    private static void VerifyPatientContextMenu()
    {
        var first = new PatientMenuTarget("RW-01", "RM-01", "Pasien A");
        var second = new PatientMenuTarget("RW-02", "RM-02", "Pasien B");
        var grid = Ui.Grid();
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Pasien",
            Width = new DataGridLength(250),
            Binding = new Avalonia.Data.Binding(nameof(PatientMenuTarget.NamaPasien)),
        });
        grid.ItemsSource = new[] { first, second };
        PatientMenuRequest? openedFor = null;
        var menu = PatientContextMenu.Attach<PatientMenuTarget>(grid, row => row, request => openedFor = request, PatientMenuKind.Registration);
        var window = new Window { Width = 640, Height = 480, Content = grid };
        var oldUser = AppSession.CurrentUser;
        AppSession.CurrentUser = new() { Permissions = new HashSet<string>
            { "pasien", "tindakan_ralan", "data_resume_pasien", "catatan_observasi_igd", "penilaian_pasien_terminal", "penilaian_derajat_dehidrasi", "uji_fungsi_kfr", "penatalaksanaan_terapi_okupasi", "penilaian_terapi_wicara", "booking_operasi", "permintaan_ranap", "beri_obat", "billing_ralan", "billing_parsial" } };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            grid.SelectedItem = first;
            var secondRow = grid.GetVisualDescendants().OfType<DataGridRow>()
                .Single(row => ReferenceEquals(row.DataContext, second));
            var point = secondRow.TranslatePoint(new Point(30, secondRow.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Right);
            window.MouseUp(point, MouseButton.Right);
            Dispatcher.UIThread.RunJobs();
            Assert.True(menu.IsOpen);
            Assert.Same(second, grid.SelectedItem);

            var record = Assert.IsType<MenuItem>(menu.Items[0]);
            VerifyPopupStyle(menu, record, "#FFFFFF", "#E8F0FC", "#123F8D");
            var identity = record.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Identitas Pasien"));
            Assert.True(identity.IsEnabled);
            var bridging = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Bridging"));
            Assert.Equal(3, bridging.Items.Count);
            Assert.All(bridging.Items.OfType<MenuItem>(), item => Assert.False(item.IsEnabled));
            var pengkajianLain = record.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Pengkajian Lain-lain"));
            var terminal = pengkajianLain.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Pengkajian Pasien Terminal"));
            var psikologi = pengkajianLain.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Pengkajian Psikologi"));
            Assert.False(psikologi.IsEnabled);
            Assert.True(terminal.IsEnabled);
            terminal.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                PatientMenuAction.Skrining, "btnPenilaianPasienTerminal"), openedFor);
            var dehidrasi = pengkajianLain.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Pengkajian Derajat Dehidrasi"));
            Assert.True(dehidrasi.IsEnabled);
            dehidrasi.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                PatientMenuAction.Skrining, "btnPenilaianDerajatDehidrasi"), openedFor);
            var rehab = record.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "RM Rehab Medik"));
            var ujiKfr = rehab.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Uji Fungsi/Prosedur KFR"));
            Assert.True(ujiKfr.IsEnabled);
            ujiKfr.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                PatientMenuAction.Skrining, "btnUjiFungsiKFR"), openedFor);
            var okupasi = rehab.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Penatalaksanaan Terapi Okupasi"));
            Assert.True(okupasi.IsEnabled);
            okupasi.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                PatientMenuAction.Skrining, "btnPenatalaksanaanTerapiOkupasi"), openedFor);
            var wicara = rehab.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Pengkajian Terapi Wicara"));
            Assert.True(wicara.IsEnabled);
            wicara.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                PatientMenuAction.Skrining, "btnPenilaianTerapiWicara"), openedFor);
            var billing = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Billing/Pembayaran Pasien"));
            var billingTotal = billing.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Billing Total"));
            Assert.True(billingTotal.IsEnabled);
            var billingParsial = billing.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Billing Parsial"));
            Assert.True(billingParsial.IsEnabled);
            billingParsial.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                PatientMenuAction.BillingParsial), openedFor);
            var resume = record.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Resume Pasien"));
            Assert.True(resume.IsEnabled);
            resume.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                PatientMenuAction.Report, "btnResumePasien"), openedFor);
            var permintaan = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Permintaan"));
            foreach (var (label, action) in new[]
            {
                ("Jadwal Operasi", PatientMenuAction.JadwalOperasi), ("Permintaan Rawat Inap", PatientMenuAction.PermintaanRanap),
            })
            {
                var pilihan = permintaan.Items.OfType<MenuItem>().Single(item => Equals(item.Header, label));
                Assert.True(pilihan.IsEnabled);
                pilihan.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien, action), openedFor);
            }
            var obat = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Obat"));
            var pemberian = obat.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Pemberian Obat dari Resep"));
            Assert.True(pemberian.IsEnabled);
            pemberian.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(PatientMenuAction.PemberianObat, openedFor?.Action);
            Assert.False(obat.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "No. Resep")).IsEnabled);
            Assert.False(obat.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Copy Resep")).IsEnabled);
            // Formulir rekam medis: hanya yang diizinkan aktif, dan permintaannya membawa kunjungan yang diklik.
            var formulir = record.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Formulir Rekam Medis"));
            var kelompok = formulir.Items.OfType<MenuItem>().ToList();
            var perKelompok = SimrsGramedika.Data.RekamMedis.FormKlinisKatalog.Semua.GroupBy(f => f.Kelompok).ToList();
            Assert.Equal(perKelompok.Select(g => g.Key), kelompok.Select(i => (string)i.Header!));
            var isian = kelompok.SelectMany(i => i.Items.OfType<MenuItem>()).ToList();
            Assert.Equal(perKelompok.SelectMany(g => g).Select(f => f.Judul), isian.Select(i => (string)i.Header!));
            var enabledForms = isian.Where(i => i.IsEnabled).ToList();
            Assert.Equal(new[] { "Catatan Observasi IGD", "Penatalaksanaan Terapi Okupasi", "Pengkajian Derajat Dehidrasi", "Pengkajian Pasien Terminal", "Pengkajian Terapi Wicara", "Uji Fungsi/Prosedur KFR" },
                enabledForms.Select(i => (string)i.Header!).OrderBy(label => label));
            var observasi = Assert.Single(enabledForms, i => Equals(i.Header, "Catatan Observasi IGD"));
            observasi.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                PatientMenuAction.Skrining, "btnCatatanObservasiIGD"), openedFor);
            grid.SelectedItem = first;
            identity.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(second.NoRekamMedis, openedFor?.NoRekamMedis);
            var tindakan = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Tindakan & Pemeriksaan"));
            var ralan = tindakan.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Tindakan Rawat Jalan"));
            Assert.True(ralan.IsEnabled);
            ralan.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                PatientMenuAction.TindakanRawatJalan), openedFor);
            menu.Close();

            var empty = new Point(25, 300);
            window.MouseDown(empty, MouseButton.Right);
            window.MouseUp(empty, MouseButton.Right);
            Dispatcher.UIThread.RunJobs();
            Assert.False(menu.IsOpen);

            window.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
            var izinAwal = AppSession.CurrentUser!.Permissions;
            AppSession.CurrentUser.Permissions = new HashSet<string>(izinAwal)
                {
                    "resep_obat", "resep_dokter", "bpjs_sep", "penilaian_psikologi", "penilaian_psikologi_klinis",
                    "penilaian_pre_induksi", "penilaian_pre_operasi", "checklist_pre_operasi",
                    "checklist_post_operasi", "catatan_pengkajian_paska_operasi", "catatan_observasi_ruang_ok",
                };
            grid.SelectedItem = second;
            grid.RaiseEvent(new ContextRequestedEventArgs { RoutedEvent = InputElement.ContextRequestedEvent });
            Dispatcher.UIThread.RunJobs();
            Assert.True(menu.IsOpen);
            VerifyPopupStyle(menu, Assert.IsType<MenuItem>(menu.Items[0]), "#222E3B", "#2B3D53", "#9AC0F0");
            var operasi = Assert.IsType<MenuItem>(menu.Items[0]).Items.OfType<MenuItem>()
                .Single(item => Equals(item.Header, "RM Operasi"));
            Assert.False(operasi.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Skor Steward Pasca Anestesi")).IsEnabled);
            foreach (var (label, tile) in new[]
            {
                ("Pengkajian Pre Induksi", "btnPenilaianPreInduksi"),
                ("Pengkajian Pre Operasi", "btnPenilaianPreOperasi"),
                ("Check List Pre Operasi", "btnChecklistPreOperasi"),
                ("Check List Post Operasi", "btnChecklistPostOperasi"),
                ("Pengkajian Paska Operasi", "btnCatatanPengkajianPaskaOperasi"),
                ("Observasi Ruang Operasi", "btnCatatanObservasiRuangOperasi"),
            })
            {
                var pilihanOperasi = operasi.Items.OfType<MenuItem>().Single(item => Equals(item.Header, label));
                Assert.True(pilihanOperasi.IsEnabled);
                pilihanOperasi.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                    PatientMenuAction.Skrining, tile), openedFor);
            }
            var psikologiBerizin = Assert.IsType<MenuItem>(menu.Items[0]).Items.OfType<MenuItem>()
                .Single(item => Equals(item.Header, "Pengkajian Lain-lain")).Items.OfType<MenuItem>()
                .Single(item => Equals(item.Header, "Pengkajian Psikologi"));
            Assert.True(psikologiBerizin.IsEnabled);
            psikologiBerizin.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                PatientMenuAction.Skrining, "btnPenilaianPsikologi"), openedFor);
            var psikologiKlinis = Assert.IsType<MenuItem>(menu.Items[0]).Items.OfType<MenuItem>()
                .Single(item => Equals(item.Header, "Pengkajian Lain-lain")).Items.OfType<MenuItem>()
                .Single(item => Equals(item.Header, "Pengkajian Psikologi Klinis"));
            Assert.True(psikologiKlinis.IsEnabled);
            psikologiKlinis.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                PatientMenuAction.Skrining, "btnPenilaianPsikologiKlinis"), openedFor);
            var sep = menu.Items.OfType<MenuItem>().Single(i => Equals(i.Header, "Bridging"))
                .Items.OfType<MenuItem>().Single(i => Equals(i.Header, "SEP BPJS"));
            Assert.True(sep.IsEnabled);
            sep.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                PatientMenuAction.SepBpjs), openedFor);
            var obatDenganIzin = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Obat"));
            Assert.True(obatDenganIzin.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "No. Resep")).IsEnabled);
            var salin = obatDenganIzin.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Copy Resep"));
            Assert.True(salin.IsEnabled);
            salin.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(new PatientMenuRequest(second.NoRawat, second.NoRekamMedis, second.NamaPasien,
                PatientMenuAction.CopyResep), openedFor);
            menu.Close();
            AppSession.CurrentUser.Permissions = izinAwal;

            var visit = new RawatJalanKunjunganView(openedFor!, AppSession.CurrentUser!);
            window.Content = visit;
            Dispatcher.UIThread.RunJobs();
            var labels = visit.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
            Assert.Contains(labels, t => t?.Contains(second.NoRawat) == true);
            Assert.DoesNotContain(labels, t => t?.StartsWith("Input Resep") == true);
            Assert.Contains("Resume Pasien", labels);
            Assert.Contains("Observasi IGD", labels); // formulir aktif, bukan "Belum tersedia"
            var tarif = visit.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Master Tarif Ralan"));
            Assert.False(tarif.IsEnabled); // tanpa hak tarif_ralan
            var tarifUser = new AuthenticatedUser { Permissions = new HashSet<string> { "tarif_ralan" } };
            var visitTarif = new RawatJalanKunjunganView(openedFor!, tarifUser);
            window.Content = visitTarif;
            Dispatcher.UIThread.RunJobs();
            Assert.True(visitTarif.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Master Tarif Ralan")).IsEnabled);
            window.Content = visit;
            Dispatcher.UIThread.RunJobs();
            Assert.DoesNotContain("Riwayat Pasien", labels);
            // Delapan tab seperti DlgRawatJalan, dibuka pada Pemeriksaan.
            var tab = visit.GetVisualDescendants().OfType<TabControl>().First();
            var daftarTab = tab.Items.OfType<TabItem>().ToList();
            Assert.Equal(["Penanganan Dokter", "Penanganan Petugas", "Penanganan Dokter & Petugas", "Pemeriksaan",
                "Pemeriksaan Obstetri", "Pemeriksaan Ginekologi", "Diagnosa", "Catatan Dokter"], daftarTab.Select(t => (string)t.Header!));
            Assert.Equal(3, tab.SelectedIndex);
            var sidebarSearch = visit.GetVisualDescendants().OfType<TextBox>().Single(t => t.PlaceholderText == "Cari menu klinis");
            var sidebar = sidebarSearch.GetVisualAncestors().OfType<Border>().First(b => b.Child is DockPanel);
            Assert.Equal(0, Grid.GetColumn(sidebar));
            Assert.False(daftarTab[6].IsEnabled); // tanpa hak diagnosa_pasien
            Assert.False(daftarTab[7].IsEnabled); // tanpa hak catatan dokter
        }
        finally
        {
            window.Close();
            AppSession.CurrentUser = oldUser;
        }
    }
}
