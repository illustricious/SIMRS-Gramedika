using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Pengaturan;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Pengaturan;

public sealed class DatabaseBackupView : PageView
{
    private readonly DatabaseSettings _settings = DatabaseSettings.Load();
    private readonly AuthenticatedUser? _user = AppSession.CurrentUser;
    private readonly ComboBox _mode = new() { ItemsSource = new[] { "Backup penuh", "Ekspor kunjungan dalam rentang (parsial)" }, SelectedIndex = 0, Width = 320 };
    private readonly CalendarDatePicker _awal = new() { SelectedDate = DateTime.Today.AddMonths(-1), SelectedDateFormat = CalendarDatePickerFormat.Custom, CustomDateFormatString = "dd/MM/yyyy" };
    private readonly CalendarDatePicker _akhir = new() { SelectedDate = DateTime.Today, SelectedDateFormat = CalendarDatePickerFormat.Custom, CustomDateFormatString = "dd/MM/yyyy" };
    private readonly StackPanel _periode = new() { Spacing = 6, IsVisible = false };
    private readonly CheckBox _sanitize = new() { Content = "Format untuk Khanza Sanitize", IsChecked = false };
    private readonly Button _save;
    private readonly Button _cancel;
    private CancellationTokenSource? _backup;

    public DatabaseBackupView()
    {
        _save = Ui.Btn("Simpan Backup SQL", async (_, _) => await SaveAsync());
        _save.IsEnabled = HasActiveSession;
        _cancel = Ui.Btn("Batalkan Backup", (_, _) => _backup?.Cancel());
        _cancel.IsEnabled = false;
        BackRequested += (_, _) => _backup?.Cancel();
        DetachedFromVisualTree += (_, _) => _backup?.Cancel();

        _periode.Children.Add(Ui.Bar(Ui.L("Tanggal awal"), _awal, Ui.L("Tanggal akhir"), _akhir));
        _periode.Children.Add(Ui.Hint("Ekspor parsial mengikuti tanggal registrasi. Data master dan tabel tanpa hubungan kunjungan yang dapat dikenali tidak disertakan; bukan backup untuk memulihkan seluruh sistem. Pulihkan hanya ke database uji kosong: SQL dapat menghapus tabel."));
        _mode.SelectionChanged += (_, _) => _periode.IsVisible = _mode.SelectedIndex == 1;

        Build("Backup Database", new StackPanel
        {
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Left,
            Children =
            {
                Ui.L($"Database aktif: {_settings.Summary}"),
                Ui.L("Jenis ekspor"), _mode, _periode, _sanitize,
                Ui.Hint("Format Khanza Sanitize menyiapkan SQL untuk diproses terpisah; data di file ini belum disamarkan. Trigger, routines dan events tidak disertakan sehingga bukan backup penuh."),
                Ui.Hint("File SQL berisi data SIMRS. Simpan di folder yang hanya dapat diakses petugas berwenang."),
                Ui.Hint("Backup mengikuti koneksi database aktif. Jika server belum memakai TLS, data backup melewati jaringan tanpa enkripsi."),
                Ui.Hint("Untuk tabel MyISAM, hasil backup dapat berubah saat transaksi berjalan. Ekspor periode memakai beberapa pembacaan; lakukan ketika data tidak sedang diubah dan uji pemulihan pada database terisolasi."),
                Ui.Bar(_save, _cancel),
            },
        }, "Ekspor struktur dan isi database aktif ke file SQL.");
    }

    private bool HasActiveSession => _user is not null && ReferenceEquals(_user, AppSession.CurrentUser);

    public override Task ReloadAsync() => Task.CompletedTask;

    private async Task SaveAsync()
    {
        if (_backup is not null || TopLevel.GetTopLevel(this) is not { } top) return;

        using var cancellation = new CancellationTokenSource();
        _backup = cancellation;
        _save.IsEnabled = false;
        _mode.IsEnabled = _periode.IsEnabled = _sanitize.IsEnabled = false;
        try
        {
            if (!HasActiveSession)
                throw new UnauthorizedAccessException("Login ke SIMRS untuk menjalankan backup database.");

            var formatSanitizer = _sanitize.IsChecked == true;
            BackupPeriode? periode = null;
            if (_mode.SelectedIndex == 1)
            {
                if (_awal.SelectedDate is not { } awal || _akhir.SelectedDate is not { } akhir)
                    throw new ArgumentException("Pilih tanggal awal dan akhir.");
                periode = new(DateOnly.FromDateTime(awal.Date), DateOnly.FromDateTime(akhir.Date));
                if (periode.Awal > periode.Akhir) throw new ArgumentException("Tanggal awal tidak boleh setelah tanggal akhir.");
            }

            var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Simpan backup database",
                SuggestedFileName = periode is null
                    ? $"simrs-{(formatSanitizer ? "untuk-sanitize" : "backup")}-{DateTime.Now:yyyyMMdd-HHmmss}.sql"
                    : $"simrs-kunjungan-{periode.Awal:yyyyMMdd}-{periode.Akhir:yyyyMMdd}{(formatSanitizer ? "-sanitize" : "")}-{DateTime.Now:yyyyMMdd-HHmmss}.sql",
                DefaultExtension = "sql",
                FileTypeChoices = [new FilePickerFileType("SQL") { Patterns = ["*.sql"] }],
            });
            if (file is null) return;
            var path = file.TryGetLocalPath()
                ?? throw new IOException("Pilih lokasi penyimpanan di sistem file lokal.");

            cancellation.Token.ThrowIfCancellationRequested();
            if (!HasActiveSession)
                throw new UnauthorizedAccessException("Sesi SIMRS sudah berakhir. Silakan login kembali.");

            _cancel.IsEnabled = true;
            Ui.Info(StatusText, "Membuat backup database...");
            if (periode is not null) await DatabaseBackup.SavePeriodeAsync(_user, _settings, path, periode, cancellation.Token, formatSanitizer);
            else if (formatSanitizer) await DatabaseBackup.SaveSanitizerAsync(_user, _settings, path, cancellation.Token);
            else await DatabaseBackup.SaveAsync(_user, _settings, path, cancellation.Token);
            Ui.Ok(StatusText, $"Backup tersimpan di {path}");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            Ui.Info(StatusText, "Backup dibatalkan.");
        }
        catch (Exception ex)
        {
            Ui.Err(StatusText, ex.Message);
        }
        finally
        {
            _backup = null;
            _cancel.IsEnabled = false;
            _mode.IsEnabled = _periode.IsEnabled = _sanitize.IsEnabled = true;
            _save.IsEnabled = HasActiveSession;
        }
    }
}
