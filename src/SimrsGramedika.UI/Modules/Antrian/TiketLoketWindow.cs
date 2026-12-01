using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using SimrsGramedika.Config;
using SimrsGramedika.Data;

namespace SimrsGramedika.UI.Modules.Antrian;

public sealed class TiketLoketWindow : GramedikaWindow
{
    private readonly DatabaseSettings _settings;
    private readonly TiketLoketRepository _repo;
    private readonly TextBlock _nomor = new() { Text = "—", FontSize = 80, FontWeight = Avalonia.Media.FontWeight.Bold, TextAlignment = TextAlignment.Center };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    private readonly Button _ambil = new() { Content = "Ambil & Cetak Tiket", IsEnabled = false };
    private readonly Button _ulang = new() { Content = "Cetak Ulang Tiket Terakhir", IsEnabled = false };
    private TiketLoket? _terakhir;

    public TiketLoketWindow()
    {
        _settings = DatabaseSettings.Load();
        _repo = new(_settings);
        Title = "Cetak Antrian Loket";
        Width = 520;
        Height = 370;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = new StackPanel
        {
            Margin = new Thickness(24), Spacing = 12, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "Nomor antrean berikutnya", TextAlignment = TextAlignment.Center },
                _nomor,
                new WrapPanel { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, ItemSpacing = 8, LineSpacing = 8, Children = { _ambil, _ulang } },
                _status,
            },
        };
        Opened += async (_, _) => await JalankanAsync(MuatNomorAsync);
        _ambil.Click += async (_, _) => await JalankanAsync(async () =>
        {
            var kop = await KopInstansi.MuatAsync(_settings);
            var tiket = await _repo.AmbilAsync();
            _terakhir = tiket;
            _nomor.Text = "—";
            _status.Text = $"Tiket {tiket.Nomor} tersimpan. Pilih Cetak Ulang jika PDF gagal dibuka.";
            BukaPdf(tiket, kop);
            _status.Text = $"Tiket {tiket.Nomor} tersimpan. Cetak PDF dari penampil.";
            await MuatNomorAsync();
        });
        _ulang.Click += async (_, _) => await JalankanAsync(async () =>
        {
            if (_terakhir is not { } tiket) return;
            BukaPdf(tiket, await KopInstansi.MuatAsync(_settings));
            _status.Text = $"Tiket {tiket.Nomor} dibuka kembali.";
            await MuatNomorAsync();
        });
    }

    private async Task JalankanAsync(Func<Task> aksi)
    {
        using var aktivitas = AntrianBoards.MulaiAktivitas();
        if (aktivitas is null) return;
        _ambil.IsEnabled = _ulang.IsEnabled = false;
        _status.Text = "";
        try { await aksi(); }
        catch (Exception ex)
        {
            var pesan = _status.Text;
            _status.Text = string.IsNullOrWhiteSpace(pesan) ? ex.Message : $"{pesan}\n{ex.Message}";
        }
        finally
        {
            _ambil.IsEnabled = true;
            _ulang.IsEnabled = _terakhir is not null;
        }
    }

    private async Task MuatNomorAsync() => _nomor.Text = (await _repo.PratinjauAsync()).Nomor;

    private static void BukaPdf(TiketLoket tiket, KopInstansi kop)
    {
        var path = GeneratePdf(tiket, kop);
        using var proses = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    internal static string GeneratePdf(TiketLoket tiket, KopInstansi kop)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var path = Path.Combine(Path.GetTempPath(), $"SimrsGramedika_TiketLoket_{Guid.NewGuid():N}.pdf");
        Document.Create(doc => doc.Page(page =>
        {
            page.ContinuousSize(80, Unit.Millimetre);
            page.Margin(4, Unit.Millimetre);
            page.DefaultTextStyle(t => t.FontSize(9));
            page.Content().Column(col =>
            {
                col.Spacing(4);
                col.Item().AlignCenter().Text(kop.Nama).FontSize(12).Bold();
                if (!string.IsNullOrWhiteSpace(kop.Alamat))
                    col.Item().AlignCenter().Text(kop.Alamat).AlignCenter();
                col.Item().PaddingVertical(3).LineHorizontal(1);
                col.Item().AlignCenter().Text("Nomor Antrean Loket").Bold();
                col.Item().AlignCenter().Text(tiket.Nomor).FontSize(40).Bold();
                col.Item().AlignCenter().Text($"{tiket.Waktu:dd-MM-yyyy HH:mm:ss}");
            });
        })).GeneratePdf(path);
        return path;
    }
}
