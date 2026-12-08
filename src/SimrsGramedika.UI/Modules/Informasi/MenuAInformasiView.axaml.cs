using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using SimrsGramedika.UI.Modules.Shared;
using SimrsGramedika.Config;
using SimrsGramedika.Data;
using SimrsGramedika.Core.Entities;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.UI.Modules.Informasi;

public partial class MenuAInformasiView : UserControl
{
    private readonly bool _jadwal;
    public event EventHandler? BackRequested;
    public MenuAInformasiView(bool jadwal)
    {
        InitializeComponent();
        _jadwal = jadwal;
        this.FindControl<WrapPanel>("FormJadwal")!.IsVisible = jadwal;
        CetakJadwal.IsVisible = jadwal;
        this.FindControl<TextBlock>("Judul")!.Text = jadwal ? "Jadwal Praktek" : "Informasi Kamar";
    }
    public async Task ReloadAsync()
    {
        try
        {
            using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
            var repo = new MenuARepository(db);
            if (_jadwal && this.FindControl<ComboBox>("Dokter")!.ItemsSource is null)
            {
                var lookup = new RegistrasiRepository(db);
                var dokter = this.FindControl<ComboBox>("Dokter")!;
                dokter.ItemsSource = await lookup.GetDokterAsync();
                dokter.DisplayMemberBinding = new Avalonia.Data.Binding(nameof(SimrsGramedika.Core.Entities.Dokter.NamaDokter));
                var poli = this.FindControl<ComboBox>("Poli")!;
                poli.ItemsSource = await lookup.GetPoliklinikAsync();
                poli.DisplayMemberBinding = new Avalonia.Data.Binding(nameof(Poliklinik.NamaPoli));
            }
            var keyword = this.FindControl<TextBox>("KataKunci")!.Text?.Trim() ?? "";
            var grid = this.FindControl<DataGrid>("Tabel")!;
            if (_jadwal) { var rows = await repo.JadwalAsync(keyword); grid.ItemsSource = rows; this.FindControl<TextBlock>("Status")!.Text = $"Record: {rows.Count}"; }
            else { var rows = await repo.KamarAsync(keyword); grid.ItemsSource = rows; this.FindControl<TextBlock>("Status")!.Text = $"Record: {rows.Count}; Isi: {rows.Count(x => x.Status == "ISI")}; Kosong: {rows.Count(x => x.Status == "KOSONG")}"; }
        }
        catch (Exception ex) { this.FindControl<TextBlock>("Status")!.Text = $"Gagal memuat: {ex.Message}"; }
    }
    private async void OnCari(object? sender, RoutedEventArgs e) => await ReloadAsync();
    private async void OnCetakJadwal(object? sender, RoutedEventArgs e)
    {
        CetakJadwal.IsEnabled = false;
        string? path = null;
        try
        {
            var keyword = KataKunci.Text?.Trim() ?? "";
            var settings = DatabaseSettings.Load();
            using var db = SimrsGramedikaDbContextFactory.Create(settings);
            var jadwal = await new MenuARepository(db).JadwalAsync(keyword);
            if (jadwal.Count == 0) { Status.Text = "Tidak ada jadwal untuk dicetak."; return; }
            if (jadwal.Count > ReportPdf.BatasBaris) { Status.Text = "Terlalu banyak jadwal; persempit pencarian."; return; }
            if (TopLevel.GetTopLevel(this) is not { } top) return;
            var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Simpan Jadwal Praktik",
                SuggestedFileName = "Jadwal Praktik Dokter.pdf",
                DefaultExtension = "pdf",
                FileTypeChoices = [new FilePickerFileType("PDF") { Patterns = ["*.pdf"] }],
            });
            if (file is null) return;
            var columns = new[] { new Col("kode", "Kode Dokter"), new Col("dokter", "Dokter"), new Col("poli", "Poliklinik"), new Col("hari", "Hari"), new Col("mulai", "Mulai"), new Col("selesai", "Selesai"), new Col("kuota", "Kuota") };
            var rows = jadwal.Select(j => new Row(new Dictionary<string, object?>
            {
                ["kode"] = j.KodeDokter, ["dokter"] = j.Dokter, ["poli"] = j.Poli, ["hari"] = j.Hari,
                ["mulai"] = j.Mulai.ToString(@"hh\:mm"), ["selesai"] = j.Selesai?.ToString(@"hh\:mm") ?? "", ["kuota"] = j.Kuota,
            })).ToArray();
            path = ReportPdf.GeneratePdf("Jadwal Praktik Dokter", keyword.Length == 0 ? "" : $"Pencarian: {keyword}", columns, rows, [], await KopInstansi.MuatAsync(settings));
            await using var source = File.OpenRead(path);
            await using var target = await file.OpenWriteAsync();
            if (target.CanSeek) target.SetLength(0);
            await source.CopyToAsync(target);
            Status.Text = $"PDF jadwal tersimpan: {rows.Length} baris.";
        }
        catch (Exception ex) { Status.Text = $"Gagal menyimpan PDF jadwal: {ex.Message}"; }
        finally
        {
            if (path is not null) { try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            CetakJadwal.IsEnabled = true;
        }
    }
    private async void OnSimpan(object? sender, RoutedEventArgs e)
    {
        if (!TryBacaInput(out var dokter, out var poli, out var hari, out var mulai, out var selesai, out var kuota)) return;
        try
        {
            using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
            await new MenuARepository(db).TambahJadwalAsync(dokter.KodeDokter, hari, mulai, selesai, poli.KodePoli, kuota);
            await ReloadAsync(); this.FindControl<TextBlock>("Status")!.Text = "Jadwal berhasil ditambahkan.";
        }
        catch (Exception ex) { this.FindControl<TextBlock>("Status")!.Text = $"Gagal menambah jadwal: {ex.Message}"; }
    }
    private async void OnUbah(object? sender, RoutedEventArgs e)
    {
        if (Tabel.SelectedItem is not JadwalPraktekItem lama) { Status.Text = "Pilih jadwal yang akan diubah."; return; }
        if (!TryBacaInput(out var dokter, out var poli, out var hari, out var mulai, out var selesai, out var kuota)) return;
        try
        {
            using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
            var affected = await new MenuARepository(db).UbahJadwalAsync(lama, dokter.KodeDokter, hari, mulai, selesai, poli.KodePoli, kuota);
            await ReloadAsync(); this.FindControl<TextBlock>("Status")!.Text = affected == 1 ? "Jadwal berhasil diubah." : "Tidak ada perubahan atau jadwal sudah berubah/hilang. Daftar dimuat ulang.";
        }
        catch (Exception ex) { this.FindControl<TextBlock>("Status")!.Text = $"Gagal mengubah jadwal: {ex.Message}"; }
    }
    private async void OnHapus(object? sender, RoutedEventArgs e)
    {
        if (Tabel.SelectedItem is not JadwalPraktekItem jadwal) { Status.Text = "Pilih jadwal yang akan dihapus."; return; }
        if (!await Dialogs.ConfirmAsync(this, "Hapus jadwal praktik", $"Hapus jadwal {jadwal.Dokter}, {jadwal.Hari} {jadwal.Mulai:hh\\:mm} di {jadwal.Poli}?")) return;
        try
        {
            using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
            var affected = await new MenuARepository(db).HapusJadwalAsync(jadwal);
            await ReloadAsync(); this.FindControl<TextBlock>("Status")!.Text = affected == 1 ? "Jadwal berhasil dihapus." : "Jadwal tidak ditemukan; daftar dimuat ulang.";
        }
        catch (Exception ex) { this.FindControl<TextBlock>("Status")!.Text = $"Gagal menghapus jadwal: {ex.Message}"; }
    }
    private bool TryBacaInput(out Dokter dokter, out Poliklinik poli, out string hari, out TimeSpan mulai, out TimeSpan selesai, out int kuota)
    {
        var status = this.FindControl<TextBlock>("Status")!;
        dokter = (this.FindControl<ComboBox>("Dokter")!.SelectedItem as Dokter)!;
        poli = (this.FindControl<ComboBox>("Poli")!.SelectedItem as Poliklinik)!;
        hari = (this.FindControl<ComboBox>("Hari")!.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "";
        var mulaiValid = TimeSpan.TryParse(this.FindControl<TextBox>("Mulai")!.Text, out mulai);
        var selesaiValid = TimeSpan.TryParse(this.FindControl<TextBox>("Selesai")!.Text, out selesai);
        var kuotaValid = int.TryParse(this.FindControl<TextBox>("Kuota")!.Text, out kuota);
        if (dokter is null || poli is null || hari.Length == 0 || !mulaiValid || !selesaiValid || mulai < TimeSpan.Zero || selesai < TimeSpan.Zero || mulai >= TimeSpan.FromDays(1) || selesai >= TimeSpan.FromDays(1) || !kuotaValid || kuota < 0)
        { status.Text = "Lengkapi dokter, poli, hari, jam dan kuota yang valid."; return false; }
        return true;
    }
    private void OnPilihanJadwal(object? sender, SelectionChangedEventArgs e)
    {
        if (!_jadwal || this.FindControl<DataGrid>("Tabel")!.SelectedItem is not JadwalPraktekItem row) return;
        this.FindControl<ComboBox>("Dokter")!.SelectedItem = (this.FindControl<ComboBox>("Dokter")!.ItemsSource as IEnumerable<Dokter>)?.FirstOrDefault(x => x.KodeDokter == row.KodeDokter);
        this.FindControl<ComboBox>("Poli")!.SelectedItem = (this.FindControl<ComboBox>("Poli")!.ItemsSource as IEnumerable<Poliklinik>)?.FirstOrDefault(x => x.KodePoli == row.KodePoli);
        this.FindControl<ComboBox>("Hari")!.SelectedItem = (this.FindControl<ComboBox>("Hari")!.Items as System.Collections.IEnumerable)?.Cast<ComboBoxItem>().FirstOrDefault(x => x.Content?.ToString() == row.Hari);
        this.FindControl<TextBox>("Mulai")!.Text = row.Mulai.ToString(@"hh\:mm");
        this.FindControl<TextBox>("Selesai")!.Text = row.Selesai?.ToString(@"hh\:mm") ?? "";
        this.FindControl<TextBox>("Kuota")!.Text = row.Kuota?.ToString() ?? "0";
    }
    private void OnBack(object? sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
}
