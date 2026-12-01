using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using SimrsGramedika.Config;
using SimrsGramedika.Data;

namespace SimrsGramedika.UI.Modules.Antrian;

public sealed class AntrianLoket2Window : GramedikaWindow
{
    private readonly ComboBox _loket = new() { ItemsSource = Enumerable.Range(1, 9).ToArray(), SelectedIndex = 0 };
    private readonly TextBox _nomor = new() { Text = "1" };
    private readonly TextBlock _status = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly TextBlock _papan = new() { FontSize = 100, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly Dictionary<int, int> _terakhir = new();
    private readonly Func<AntrianLoket2Repository> _repo;
    private AntrianLoketCall? _tampil;
    private int? _saran;
    private bool _sibuk;
    private GramedikaWindow? _display;

    public AntrianLoket2Window() : this(() => new AntrianLoket2Repository(DatabaseSettings.Load())) { }

    internal AntrianLoket2Window(Func<AntrianLoket2Repository> repo)
    {
        _repo = repo;
        Title = "Antrian Loket 2";
        Width = 650;
        Height = 430;
        var bar = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        void Tombol(string judul, Action aksi)
        {
            var tombol = new Button { Content = judul };
            tombol.Click += (_, _) => aksi();
            bar.Children.Add(tombol);
        }
        Tombol("Antri", () => _ = PanggilAsync(ulang: false));
        Tombol("Ulangi", () => _ = PanggilAsync(ulang: true));
        Tombol("Stop", () => _ = JalankanAsync(StopAsync));
        Tombol("Reset", () => _ = JalankanAsync(async () =>
        {
            await StopAsync();
            _terakhir.Remove(Loket);
            _nomor.Text = "1";
            _saran = null;
        }));
        Tombol("Display", BukaDisplay);
        Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 8,
            Children = { new TextBlock { Text = "Loket" }, _loket, new TextBlock { Text = "Nomor antrean" }, _nomor, bar, _status, _papan }
        };
        _papan.Text = "—";
        _loket.SelectionChanged += (_, _) =>
        {
            Tampilkan(null, bunyi: false);
            _ = JalankanAsync(MuatAsync, tampilkanGalat: false);
        };
        _timer.Tick += async (_, _) => await JalankanAsync(MuatAsync, tampilkanGalat: false);
        Opened += async (_, _) =>
        {
            _timer.Start();
            await JalankanAsync(MuatAsync, tampilkanGalat: false);
        };
        Closed += (_, _) =>
        {
            _timer.Stop();
            _display?.Close();
        };
    }

    private int Loket => (int)_loket.SelectedItem!;

    private async Task JalankanAsync(Func<Task> aksi, bool tampilkanGalat = true)
    {
        if (_sibuk) return;
        using var aktivitas = AntrianBoards.MulaiAktivitas();
        if (aktivitas is null) return;
        _sibuk = true;
        _loket.IsEnabled = false;
        try { await aksi(); }
        catch (Exception ex) { _status.Text = tampilkanGalat ? $"Aksi gagal. {ex.Message}" : $"Gagal membaca antrean. {ex.Message}"; }
        finally
        {
            _loket.IsEnabled = true;
            _sibuk = false;
        }
    }

    private async Task MuatAsync()
    {
        var (panggilan, berikutnya) = await _repo().BacaAsync(Loket);
        if (_saran != berikutnya && (_saran is null || _nomor.Text == _saran.ToString()))
            _nomor.Text = berikutnya.ToString();
        _saran = berikutnya;
        Tampilkan(panggilan, bunyi: panggilan != _tampil);
    }

    private Task PanggilAsync(bool ulang) => JalankanAsync(async () =>
    {
        var loket = Loket;
        var valid = ulang
            ? _terakhir.TryGetValue(loket, out var nomor)
            : int.TryParse(_nomor.Text, out nomor) && nomor > 0;
        if (!valid)
        {
            _status.Text = ulang ? "Belum ada panggilan untuk diulangi." : "Masukkan nomor antrean yang lebih besar dari nol.";
            return;
        }

        await _repo().PanggilAsync(loket, nomor);
        _terakhir[loket] = nomor;
        Tampilkan(new(loket, nomor), bunyi: true);
        _status.Text = $"Loket {loket} memanggil nomor {nomor}.";
        if (!ulang)
        {
            _saran = nomor;
            await MuatAsync();
        }
    });

    private async Task StopAsync()
    {
        await _repo().StopAsync(Loket);
        Tampilkan(null, bunyi: false);
        _status.Text = $"Panggilan loket {Loket} dihentikan.";
    }

    private void Tampilkan(AntrianLoketCall? panggilan, bool bunyi)
    {
        _tampil = panggilan;
        _papan.Text = panggilan?.Antrian.ToString() ?? "—";
        if (_display?.BodyContent is StackPanel panel)
        {
            ((TextBlock)panel.Children[0]).Text = $"Loket {Loket}";
            ((TextBlock)panel.Children[1]).Text = _papan.Text;
        }
        if (bunyi && panggilan is not null) AntrianBoards.PlayBell(1);
    }

    private void BukaDisplay()
    {
        if (_display is not null) { _display.Activate(); return; }
        var panel = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { FontSize = 48, HorizontalAlignment = HorizontalAlignment.Center },
                new TextBlock { FontSize = 160, HorizontalAlignment = HorizontalAlignment.Center },
            }
        };
        var window = new GramedikaWindow { Title = "Display Antrian Loket 2", Width = 760, Height = 520, Content = panel };
        window.KeyDown += (_, e) =>
        {
            if (e.Key == Key.F11) window.WindowState = window.WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;
            if (e.Key == Key.Escape && window.WindowState == WindowState.FullScreen) window.WindowState = WindowState.Normal;
        };
        window.Closed += (_, _) => _display = null;
        _display = window;
        Tampilkan(_tampil, bunyi: false);
        window.Show();
    }
}
