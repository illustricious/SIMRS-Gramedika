using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SimrsGramedika.Core.Entities;
using SimrsGramedika.Data;

namespace SimrsGramedika.UI.Modules.RekamMedis;

/// <summary>Grafik statistik kelahiran berdasarkan keluarga grafik DlgIKBBayi.</summary>
internal sealed class KelahiranGrafikWindow : Window
{
    private static readonly string[] JenisGrafik =
        ["Jenis kelamin", "Berat badan", "Panjang badan", "Kelahiran per bulan", "Kelahiran per tahun", "Proses lahir"];
    private readonly KelahiranBayiService _service;
    private readonly DateOnly _dari, _sampai;
    private readonly ComboBox _jenis = new() { ItemsSource = JenisGrafik, SelectedIndex = 0, MinWidth = 190 };
    private readonly ComboBox _jk = new() { ItemsSource = new[] { "Semua", "Laki-laki", "Perempuan" }, SelectedIndex = 0, MinWidth = 140 };
    private readonly StackPanel _baris = new() { Spacing = 7 };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };

    public KelahiranGrafikWindow(KelahiranBayiService service, DateOnly dari, DateOnly sampai)
    {
        _service = service;
        _dari = dari;
        _sampai = sampai;
        Title = "Grafik Kelahiran Bayi";
        Width = 760;
        Height = 620;
        MinWidth = 600;
        MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var tombol = new Button { Content = "Tampilkan Grafik", MinWidth = 140 };
        tombol.Click += async (_, _) => await MuatAsync();
        var rentang = new TextBlock
        {
            Text = $"Periode {dari:dd/MM/yyyy} sampai {sampai:dd/MM/yyyy}",
            VerticalAlignment = VerticalAlignment.Center,
        };
        var filter = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { _jenis, _jk, tombol, rentang },
        };
        var daftar = new ScrollViewer
        {
            Content = _baris,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };
        var konten = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto"),
            Margin = new Thickness(18),
            RowSpacing = 12,
            Children =
            {
                new TextBlock { Text = "Grafik Statistik Kelahiran", FontSize = 18, FontWeight = FontWeight.Bold },
                filter,
                daftar,
                _status,
            },
        };
        Content = konten;
        Grid.SetRow(filter, 1);
        Grid.SetRow(daftar, 2);
        Grid.SetRow(_status, 3);
        Loaded += async (_, _) => await MuatAsync();
    }

    private async Task MuatAsync()
    {
        try
        {
            var jk = _jk.SelectedIndex switch { 1 => "L", 2 => "P", _ => "" };
            var rows = await _service.GrafikAsync(_jenis.SelectedItem?.ToString() ?? JenisGrafik[0], _dari, _sampai, jk);
            _baris.Children.Clear();
            var maksimum = Math.Max(1, rows.Select(r => r.Jumlah).DefaultIfEmpty(0).Max());
            foreach (var row in rows)
            {
                var nilai = new ProgressBar
                {
                    Minimum = 0,
                    Maximum = maksimum,
                    Value = row.Jumlah,
                    Height = 18,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                var item = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("180,*,58"),
                    ColumnSpacing = 10,
                    Children =
                    {
                        new TextBlock { Text = row.Kategori, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap },
                        nilai,
                        new TextBlock { Text = row.Jumlah.ToString("N0"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right },
                    },
                };
                Grid.SetColumn(nilai, 1);
                Grid.SetColumn(item.Children[2], 2);
                _baris.Children.Add(item);
            }
            _status.Text = rows.Count == 0
                ? "Tidak ada data untuk periode dan filter ini."
                : $"{rows.Sum(r => r.Jumlah):N0} kelahiran terhitung; kategori ditampilkan: {rows.Count:N0}.";
        }
        catch (Exception ex)
        {
            _baris.Children.Clear();
            _status.Text = ex.Message;
        }
    }
}
