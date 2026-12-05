using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using SimrsGramedika.Config;
using SimrsGramedika.Data;

namespace SimrsGramedika.UI.Modules.Antrian;

public partial class AntrianLoketWindow : GramedikaWindow
{
    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(5) };
    private AntrianLoketCall? _last;
    private bool _ready;
    private bool _busy;
    private readonly bool _apotek;

    public AntrianLoketWindow() : this(false) { }

    internal AntrianLoketWindow(bool apotek)
    {
        InitializeComponent();
        _apotek = apotek;
        if (apotek)
        {
            Title = "Antrian Apotek";
            this.FindControl<TextBlock>("OperatorTitle")!.Text = "Operator Apotek";
            this.FindControl<TextBlock>("DisplayTitle")!.Text = Title;
        }
        _ready = true;

        var combo = this.FindControl<ComboBox>("LoketCombo")!;
        combo.ItemsSource = Enumerable.Range(1, 9).Select(i => i.ToString()).ToList();
        combo.SelectedIndex = 0;

        _poll.Tick += async (_, _) => await PollAsync();
        Opened += async (_, _) =>
        {
            _poll.Start();
            await PollAsync();
        };
        Closed += (_, _) => _poll.Stop();
    }

    private async System.Threading.Tasks.Task PollAsync()
    {
        if (!_ready || _busy) return;
        using var aktivitas = AntrianBoards.MulaiAktivitas();
        if (aktivitas is null) return;
        _busy = true;
        try
        {
            var call = await BacaAsync();
            if (call is null)
            {
                _last = null;
                this.FindControl<TextBlock>("NomorText")!.Text = "-";
                this.FindControl<TextBlock>("LoketText")!.Text = "-";
                return;
            }

            this.FindControl<TextBlock>("NomorText")!.Text = call.Antrian.ToString();
            this.FindControl<TextBlock>("LoketText")!.Text = call.Loket.ToString();

            // Jangan menimpa nomor yang sedang diketik pada setiap polling.
            if (_last != call)
            {
                var nomor = this.FindControl<TextBox>("NomorBox")!;
                if (!nomor.IsKeyboardFocusWithin)
                    nomor.Text = Math.Min((long)call.Antrian + 1, int.MaxValue).ToString();
                AntrianBoards.PlayBell(1);
            }
            _last = call;
        }
        catch (Exception ex)
        {
            this.FindControl<TextBlock>("StatusText")!.Text = $"Gagal membaca antrian: {ex.Message}";
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task<AntrianLoketCall?> BacaAsync()
    {
        var settings = DatabaseSettings.Load();
        if (_apotek) return await new AntrianApotekRepository(settings).BacaAsync();
        using var db = SimrsGramedikaDbContextFactory.Create(settings);
        return await new AntrianRepository(db).GetLoketAsync();
    }

    private async void OnAntriClick(object? sender, RoutedEventArgs e)
    {
        using var aktivitas = AntrianBoards.MulaiAktivitas();
        if (aktivitas is null) return;
        var status = this.FindControl<TextBlock>("StatusText")!;
        if (!int.TryParse(this.FindControl<TextBox>("NomorBox")!.Text, out var antrian) || antrian < 0)
        {
            status.Text = "No. antrian harus berupa angka.";
            return;
        }

        var loket = int.Parse((string)this.FindControl<ComboBox>("LoketCombo")!.SelectedItem!);
        try
        {
            var settings = DatabaseSettings.Load();
            if (_apotek) await new AntrianApotekRepository(settings).PanggilAsync(loket, antrian);
            else
            {
                using var db = SimrsGramedikaDbContextFactory.Create(settings);
                await new AntrianRepository(db).SetLoketAsync(loket, antrian);
            }
            status.Text = $"Loket {loket} memanggil nomor {antrian}.";
        }
        catch (Exception ex)
        {
            status.Text = $"Gagal memanggil: {ex.Message}";
        }
    }

    private void OnResetClick(object? sender, RoutedEventArgs e)
        => this.FindControl<TextBox>("NomorBox")!.Text = "1";

    private async void OnStopClick(object? sender, RoutedEventArgs e)
    {
        using var aktivitas = AntrianBoards.MulaiAktivitas();
        if (aktivitas is null) return;
        var status = this.FindControl<TextBlock>("StatusText")!;
        try
        {
            var settings = DatabaseSettings.Load();
            if (_apotek) await new AntrianApotekRepository(settings).StopAsync();
            else
            {
                using var db = SimrsGramedikaDbContextFactory.Create(settings);
                await new AntrianRepository(db).ClearLoketAsync();
            }
            _last = null;
            this.FindControl<TextBlock>("NomorText")!.Text = "-";
            this.FindControl<TextBlock>("LoketText")!.Text = "-";
            status.Text = "Panggilan dihentikan.";
        }
        catch (Exception ex)
        {
            status.Text = $"Gagal menghentikan: {ex.Message}";
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11) WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;
        else if (e.Key == Key.Escape && WindowState == WindowState.FullScreen) WindowState = WindowState.Normal;
    }
}
