using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using SimrsGramedika.Config;
using SimrsGramedika.Data;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Antrian;

public sealed class AntreanUnitWindow : GramedikaWindow
{
    private sealed class Unit
    {
        public ComboBox Poli { get; } = new() { PlaceholderText = "Pilih unit/poliklinik", HorizontalAlignment = HorizontalAlignment.Stretch };
        public ComboBox Dokter { get; } = new() { PlaceholderText = "Pilih dokter", HorizontalAlignment = HorizontalAlignment.Stretch };
        public ListBox Daftar { get; } = new() { MinHeight = 200 };
        public TextBlock Panggilan { get; } = new() { Text = "Belum ada panggilan", TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 18 };
        public AntreanPoliPasien? Terakhir { get; set; }
        public string PoliTerakhir { get; set; } = "";
        public string DokterTerakhir { get; set; } = "";
        public string NamaUnitTerakhir { get; set; } = "";
    }
    private readonly Unit[] _unit = [new(), new(), new()];
    private readonly TextBlock _status = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly AntreanUnitRepository _repo = new(DatabaseSettings.Load());
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(10) };
    private bool _sibuk;
    private Window? _display;

    public AntreanUnitWindow()
    {
        Title = "Antrian Unit/Poliklinik"; Width = 1200; Height = 720;
        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 8 };
        for (var i = 0; i < _unit.Length; i++)
        {
            var u = _unit[i];
            var bar = new WrapPanel { ItemSpacing = 5, LineSpacing = 5 };
            void Tombol(string nama, Func<Task> aksi) { var b = new Button { Content = nama }; b.Click += async (_, _) => await Jalankan(aksi); bar.Children.Add(b); }
            Tombol("Antri", async () =>
            {
                var (p, d) = Terpilih(u);
                u.Terakhir = await _repo.PanggilAsync(p.Kode, d.Kode);
                u.PoliTerakhir = p.Kode; u.DokterTerakhir = d.Kode; u.NamaUnitTerakhir = p.Nama;
                u.Panggilan.Text = $"{u.Terakhir.Nomor} · {u.Terakhir.Nama}\n{d.Nama}";
                AntrianBoards.PlayBell(1); _status.Text = "Panggilan dikirim.";
                PerbaruiDisplay(); await MuatUnit(u);
            });
            Tombol("Ulang", () => { if (u.Terakhir is null) throw new InvalidOperationException("Belum ada panggilan."); AntrianBoards.PlayBell(1); _status.Text = "Panggilan diulangi."; return Task.CompletedTask; });
            Tombol("Batal", async () =>
            {
                if (u.Terakhir is null) throw new InvalidOperationException("Belum ada panggilan yang bisa dibatalkan.");
                if (!await Dialogs.ConfirmAsync(this, "Kembalikan ke antrean", $"Kembalikan {u.Terakhir.Nama} ke antrean? Pastikan pasien belum diperiksa.")) return;
                await _repo.KembalikanAsync(u.Terakhir, u.PoliTerakhir, u.DokterTerakhir);
                u.Terakhir = null; u.Panggilan.Text = "Belum ada panggilan"; PerbaruiDisplay(); await MuatUnit(u);
                _status.Text = "Pasien dikembalikan ke antrean.";
            });
            u.Poli.SelectionChanged += async (_, _) => { PerbaruiDisplay(); await Jalankan(() => MuatUnit(u)); };
            u.Dokter.SelectionChanged += async (_, _) => { PerbaruiDisplay(); await Jalankan(() => MuatUnit(u)); };
            var isi = new StackPanel { Spacing = 8, Children = { new TextBlock { Text = $"Unit {i + 1}", FontWeight = Avalonia.Media.FontWeight.Bold }, u.Poli, u.Dokter, bar, u.Panggilan, new TextBlock { Text = "Pasien menunggu" }, u.Daftar } };
            var panel = Ui.Panel(isi, new Thickness(12)); Grid.SetColumn(panel, i); columns.Children.Add(panel);
        }
        var display = new Button { Content = "Buka Display" }; display.Click += (_, _) => BukaDisplay();
        Content = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), Margin = new Thickness(16), RowSpacing = 8,
            Children = { Ui.Heading("Antrian Unit/Poliklinik"), Posisi(columns, 1), Posisi(new StackPanel { Spacing = 6, Children = { display, _status } }, 2) } };
        Opened += async (_, _) => await Jalankan(async () =>
        {
            var poli = await _repo.PilihanAsync(false); var dokter = await _repo.PilihanAsync(true);
            foreach (var u in _unit) { u.Poli.ItemsSource = poli; u.Dokter.ItemsSource = dokter; }
            _timer.Start();
        });
        _timer.Tick += async (_, _) => await Jalankan(async () => { foreach (var u in _unit) await MuatUnit(u); });
        Closed += (_, _) => { _timer.Stop(); _display?.Close(); };
    }
    private static Control Posisi(Control c, int row) { Grid.SetRow(c, row); return c; }
    private static (AntreanPoliPilihan Poli, AntreanPoliPilihan Dokter) Terpilih(Unit u) =>
        (u.Poli.SelectedItem as AntreanPoliPilihan ?? throw new InvalidOperationException("Pilih unit/poliklinik."),
         u.Dokter.SelectedItem as AntreanPoliPilihan ?? throw new InvalidOperationException("Pilih dokter."));
    private async Task MuatUnit(Unit u)
    {
        if (u.Poli.SelectedItem is not AntreanPoliPilihan p || u.Dokter.SelectedItem is not AntreanPoliPilihan d) { u.Daftar.ItemsSource = null; return; }
        var data = await _repo.DaftarAsync(p.Kode, d.Kode);
        if (!Equals(u.Poli.SelectedItem, p) || !Equals(u.Dokter.SelectedItem, d)) return;
        u.Daftar.ItemsSource = data.Select(x => $"{x.Nomor} · {x.Nama} · {x.Jam}").ToArray();
    }
    private async Task Jalankan(Func<Task> aksi)
    {
        if (_sibuk) return;
        using var aktivitas = AntrianBoards.MulaiAktivitas();
        if (aktivitas is null) return;
        _sibuk = true;
        try { await aksi(); } catch (Exception ex) { _status.Text = ex.Message; } finally { _sibuk = false; }
    }
    private void BukaDisplay()
    {
        if (_display is not null) { _display.Activate(); return; }
        _display = new GramedikaWindow { Title = "Display Antrian Unit", Width = 1100, Height = 500 };
        _display.Closed += (_, _) => _display = null;
        PerbaruiDisplay(); _display.Show();
    }
    private void PerbaruiDisplay()
    {
        if (_display is null) return;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 12, Margin = new Thickness(20) };
        for (var i = 0; i < _unit.Length; i++)
        {
            var u = _unit[i];
            var namaUnit = u.Terakhir is not null ? u.NamaUnitTerakhir : (u.Poli.SelectedItem as AntreanPoliPilihan)?.Nama ?? $"Unit {i + 1}";
            var text = new TextBlock { Text = $"{namaUnit}\n\n{u.Panggilan.Text}", FontSize = 32, TextWrapping = Avalonia.Media.TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center };
            var panel = Ui.Panel(text, new Thickness(20)); Grid.SetColumn(panel, i); grid.Children.Add(panel);
        }
        _display.Content = grid;
    }
}
