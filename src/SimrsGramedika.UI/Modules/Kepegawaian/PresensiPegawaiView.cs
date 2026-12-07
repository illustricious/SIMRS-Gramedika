using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Kepegawaian;

/// <summary>Native visual prototype based on webapps/presensi; it does not read or write attendance data.</summary>
public sealed class PresensiPegawaiView : PageView
{
    public PresensiPegawaiView()
    {
        var tabs = new TabControl
        {
            ItemsSource = new[]
            {
                new TabItem { Header = "Input Presensi", Content = InputTab() },
                new TabItem { Header = "Presensi Datang", Content = DaftarTab(pulang: false) },
                new TabItem { Header = "Presensi Pulang", Content = DaftarTab(pulang: true) },
                new TabItem { Header = "Cari Presensi", Content = CariTab() },
            },
        };

        Build("Presensi Pegawai", tabs,
            "Pratinjau tampilan native berdasarkan webapps/presensi. Belum terhubung ke kamera, barcode, atau database.");
    }

    private static Control InputTab()
    {
        var kameraLabel = new TextBlock
        {
            Text = "Pratinjau Kamera",
            FontSize = 20,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brushes.White,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
        };
        var kameraHint = new TextBlock
        {
            Text = "Kamera belum terhubung",
            Foreground = Brush.Parse("#CBD5E1"),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
        };
        var preview = new Border
        {
            Background = Brush.Parse("#111827"),
            CornerRadius = new CornerRadius(10),
            MinHeight = 340,
            Child = new StackPanel
            {
                Spacing = 8,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                Children = { kameraLabel, kameraHint },
            },
        };

        var shift = new ComboBox
        {
            PlaceholderText = "Pilih jam masuk departemen",
            MinWidth = 240,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
        };
        var kartu = new TextBox
        {
            PlaceholderText = "Nmr. Kartu",
            MinWidth = 240,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
        };
        var statusFoto = Ui.Hint("Foto belum diambil.");
        var tombol = Ui.Bar(
            Ui.Btn("Ambil Foto", (_, _) => { }, enabled: false),
            Ui.Btn("Simpan", (_, _) => { }, enabled: false),
            Ui.Btn("Kosong", (_, _) => { }, enabled: false));

        var form = new StackPanel
        {
            Spacing = 10,
            Margin = new Thickness(14, 8, 14, 8),
            Children =
            {
                Ui.Section("Input Presensi Pegawai"),
                Ui.L("Jam Masuk Departemen"), shift,
                Ui.L("Nomor Kartu"), kartu,
                statusFoto,
                tombol,
                Ui.Hint("Kontrol ditampilkan untuk pratinjau; belum menyimpan data."),
            },
        };

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("1.15*,0.85*"),
            ColumnSpacing = 14,
            Margin = new Thickness(8),
        };
        Grid.SetColumn(preview, 0);
        Grid.SetColumn(form, 1);
        grid.Children.Add(preview);
        grid.Children.Add(form);
        return new ScrollViewer { Content = grid, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    }

    private static Control DaftarTab(bool pulang)
    {
        var cari = Ui.Text("NIK, nama, shift, status");
        var filter = Ui.Bar(Ui.L("Kata kunci"), cari, Ui.Btn("Cari", (_, _) => { }, enabled: false));
        var columns = pulang
            ? new[]
            {
                new Col("nik", "NIK", 100), new Col("nama", "Nama", 180), new Col("shift", "Shift", 90),
                new Col("jam_datang", "Jam Datang", 150), new Col("jam_pulang", "Jam Pulang", 150),
                new Col("status", "Status", 150), new Col("keterlambatan", "Keterlambatan", 135),
                new Col("durasi", "Durasi", 100), new Col("keterangan", "Keterangan", 180),
            }
            : new[]
            {
                new Col("nik", "NIK", 100), new Col("nama", "Nama", 180), new Col("shift", "Shift", 90),
                new Col("jam_datang", "Jam Datang", 150), new Col("status", "Status", 150),
                new Col("keterlambatan", "Keterlambatan", 135), new Col("keterangan", "Keterangan", 180),
            };

        return new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            RowSpacing = 8,
            Margin = new Thickness(8),
            Children =
            {
                filter,
                InRow(Ui.Grid(columns), 1),
            },
        };
    }

    private static Control CariTab()
    {
        var keyword = Ui.Text("NIK atau nama pegawai");
        var tanggal = new DatePicker { SelectedDate = DateTime.Today, Width = 150 };
        var filter = Ui.Bar(Ui.L("Tanggal"), tanggal, Ui.L("Kata kunci"), keyword,
            Ui.Btn("Cari", (_, _) => { }, enabled: false));
        var grid = Ui.Grid(
            new("nik", "NIK", 100), new("nama", "Nama", 180), new("shift", "Shift", 90),
            new("jam_datang", "Jam Datang", 150), new("jam_pulang", "Jam Pulang", 150),
            new("status", "Status", 150), new("keterlambatan", "Keterlambatan", 135),
            new("durasi", "Durasi", 100), new("keterangan", "Keterangan", 180));

        return new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            RowSpacing = 8,
            Margin = new Thickness(8),
            Children = { filter, InRow(grid, 1) },
        };
    }

    private static Control InRow(Control control, int row)
    {
        Grid.SetRow(control, row);
        return control;
    }

    public override Task ReloadAsync() => Task.CompletedTask;
}
