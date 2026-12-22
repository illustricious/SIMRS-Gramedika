using Avalonia.Controls;
using Avalonia.Interactivity;
using SimrsGramedika.Config;
using SimrsGramedika.Data;

namespace SimrsGramedika.UI.Modules.Informasi;

public partial class BookingMenuAView : UserControl
{
    private readonly string _jenis;
    public event EventHandler? BackRequested;
    public BookingMenuAView(string jenis)
    {
        InitializeComponent(); _jenis = jenis;
        this.FindControl<TextBlock>("Judul")!.Text = $"{jenis}";
        this.FindControl<CalendarDatePicker>("Dari")!.SelectedDate = DateTime.Today;
        this.FindControl<CalendarDatePicker>("Sampai")!.SelectedDate = DateTime.Today;
        // Balas, tolak, terima dan hapus booking lewat jendela tersendiri, seperti DlgBookingPeriksa.
        if (jenis == "Booking Periksa" && this.FindControl<TextBlock>("Status")!.Parent is Panel bar)
            foreach (var spec in SimrsGramedika.Data.Master.ReferensiTerkait.Tiles["btnBookingPeriksa"])
                bar.Children.Insert(bar.Children.Count - 1, Shared.ReferensiDialog.Tombol(this, spec, ReloadAsync));
        // Registrasi, status hasil dan pasien baru MCU perusahaan.
        if (jenis == "Booking MCU Perusahaan" && this.FindControl<TextBlock>("Status")! is { Parent: Panel mcu } status)
            foreach (var tombol in BookingMcuAksi.Tombol(this, this.FindControl<DataGrid>("Tabel")!, status, ReloadAsync))
                mcu.Children.Insert(mcu.Children.Count - 1, tombol);
    }
    public async Task ReloadAsync()
    {
        var status = this.FindControl<TextBlock>("Status")!;
        var from = this.FindControl<CalendarDatePicker>("Dari")!.SelectedDate;
        var to = this.FindControl<CalendarDatePicker>("Sampai")!.SelectedDate;
        if (from is null || to is null || from.Value.Date > to.Value.Date) { status.Text = "Periksa periode tanggal."; return; }
        try
        {
            using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
            var repo = new MenuARepository(db);
            var keyword = this.FindControl<TextBox>("KataKunci")!.Text?.Trim() ?? "";
            var grid = this.FindControl<DataGrid>("Tabel")!;
            if (_jenis == "Booking Periksa") { var rows = await repo.BookingPeriksaAsync(from.Value,to.Value,keyword); grid.ItemsSource=rows; status.Text=$"Record: {rows.Count}"; }
            else if (_jenis == "Booking Registrasi") { var rows = await repo.BookingRegistrasiAsync(from.Value,to.Value,keyword); grid.ItemsSource=rows; status.Text=$"Record: {rows.Count}"; }
            else { var rows = await repo.BookingMcuAsync(from.Value,to.Value,keyword); grid.ItemsSource=rows; status.Text=$"Record: {rows.Count}"; }
        }
        catch (Exception ex) { status.Text = $"Gagal memuat: {ex.Message}"; }
    }
    private async void OnCari(object? sender, RoutedEventArgs e) => await ReloadAsync();
    private void OnBack(object? sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
}
