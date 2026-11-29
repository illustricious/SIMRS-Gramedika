using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Farmasi;

public partial class DataPenjualanView : UserControl
{
    public event EventHandler? BackRequested;
    private bool _verifying;

    public DataPenjualanView()
    {
        InitializeComponent();
        var today = DateTime.Today;
        this.FindControl<CalendarDatePicker>("FromPicker")!.SelectedDate = new DateTime(today.Year, today.Month, 1);
        this.FindControl<CalendarDatePicker>("ToPicker")!.SelectedDate = today;
    }

    public async Task ReloadAsync()
    {
        await LoadAsync();
        if (AppSession.CurrentUser is not { } user || !user.HasPermission(PenjualanTunaiService.IzinVerifikasi)) return;
        try
        {
            var service = new PenjualanTunaiService(DatabaseSettings.Load(), user);
            this.FindControl<ComboBox>("AkunVerifikasi")!.ItemsSource = await service.AkunAsync();
            this.FindControl<WrapPanel>("PanelVerifikasi")!.IsVisible = true;
        }
        catch (Exception ex)
        {
            SetStatus(this.FindControl<TextBlock>("StatusText")!, $"Gagal memuat akun bayar: {ex.Message}", error: true);
        }
    }

    private async void OnVerifikasiClick(object? sender, RoutedEventArgs e)
    {
        if (_verifying || AppSession.CurrentUser is not { } user) return;
        var status = this.FindControl<TextBlock>("StatusText")!;
        if (this.FindControl<DataGrid>("PenjualanGrid")!.SelectedItem is not PenjualanListItem { Status: PenjualanTunaiService.Menunggu } nota ||
            this.FindControl<ComboBox>("AkunVerifikasi")!.SelectedItem is not string akun ||
            !decimal.TryParse(this.FindControl<TextBox>("BayarVerifikasi")!.Text, out var diterima) || diterima <= 0)
        {
            SetStatus(status, "Pilih nota belum dibayar dan akun bayar, lalu isi jumlah diterima.", error: true);
            return;
        }
        _verifying = true;
        var button = this.FindControl<Button>("VerifikasiButton")!;
        button.IsEnabled = false;
        try
        {
            if (!await Dialogs.ConfirmAsync(this, "Verifikasi pembayaran",
                    $"Verifikasi nota {nota.NoKeluar} sebesar Rp {nota.TotalNota:N2} dengan {akun}?")) return;
            await new PenjualanTunaiService(DatabaseSettings.Load(), user).VerifikasiAsync(nota.NoKeluar, akun, diterima, nota.TotalNota);
            this.FindControl<TextBox>("BayarVerifikasi")!.Text = "";
            await LoadAsync();
            SetStatus(status, $"Pembayaran nota {nota.NoKeluar} berhasil diverifikasi.");
        }
        catch (Exception ex)
        {
            SetStatus(status, $"Verifikasi gagal: {ex.Message}", error: true);
        }
        finally { _verifying = false; button.IsEnabled = true; }
    }

    private async void OnTampilkanClick(object? sender, RoutedEventArgs e) => await LoadAsync();

    private async void OnKeywordKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) await LoadAsync();
    }

    private async System.Threading.Tasks.Task LoadAsync()
    {
        var grid = this.FindControl<DataGrid>("PenjualanGrid")!;
        var status = this.FindControl<TextBlock>("StatusText")!;
        var fromPicker = this.FindControl<CalendarDatePicker>("FromPicker")!;
        var toPicker = this.FindControl<CalendarDatePicker>("ToPicker")!;
        var today = DateTime.Today;
        var from = DateOnly.FromDateTime((fromPicker.SelectedDate ?? new DateTime(today.Year, today.Month, 1)).Date);
        var to = DateOnly.FromDateTime((toPicker.SelectedDate ?? today).Date);
        if (from > to)
        {
            grid.ItemsSource = null;
            SetStatus(status, "Periode awal tidak boleh melewati periode akhir.", error: true);
            return;
        }

        grid.ItemsSource = null;
        SetStatus(status, "Memuat data penjualan…");
        try
        {
            using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
            var keyword = this.FindControl<TextBox>("KeywordBox")!.Text?.Trim() ?? "";
            var rows = await new FarmasiRepository(db).GetPenjualanAsync(from, to, keyword: keyword);
            grid.ItemsSource = rows;
            SetStatus(status, $"{rows.Count:N0} baris barang · Total barang: Rp {rows.Sum(row => row.Total):N0}");
        }
        catch (Exception ex)
        {
            grid.ItemsSource = null;
            SetStatus(status, $"Gagal memuat data penjualan: {ex.Message}", error: true);
        }
    }

    private static void SetStatus(TextBlock target, string message, bool error = false)
    {
        target.Text = message;
        target.Classes.Set("error", error);
        target.Classes.Set("success", !error && message.Length > 0 && message != "Memuat data penjualan…");
    }

    private void OnBackClick(object? sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
}
