using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.UI.Controls;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.RekamMedis;

/// <summary>Melihat dan mengganti bukti foto satu sesi Layanan Program KFR.</summary>
public static class BuktiFotoProgramKfrDialog
{
    public static async Task TampilkanAsync(Control from, KameraProgramKfrService svc, string noRawat, string info)
    {
        var foto = await svc.BacaFotoAsync(noRawat);
        var gambar = new Image { Height = 300, Stretch = Stretch.Uniform };
        void Tampil(byte[]? data)
        {
            var lama = gambar.Source as IDisposable;
            gambar.Source = data is null ? null : new Bitmap(new MemoryStream(data, writable: false));
            lama?.Dispose();
        }
        Tampil(foto);
        var status = Ui.Hint(foto is not null ? "Bukti foto tersimpan."
            : await svc.AdaBuktiKhanzaAsync(noRawat) ? "Sesi ini punya bukti lama dari Khanza." : "Belum ada bukti foto.");
        var dialog = new GramedikaWindow
        {
            Title = $"Bukti Foto Program KFR · {noRawat}", Width = 620, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        var pilih = Ui.Btn(foto is null ? "Pilih Foto" : "Ganti Foto", async (_, _) =>
        {
            try
            {
                var files = await dialog.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = "Pilih bukti foto program KFR",
                    FileTypeFilter = [new FilePickerFileType("Foto JPEG atau PNG") { Patterns = ["*.jpg", "*.jpeg", "*.png"] }],
                });
                if (files.Count == 0) return;
                await using var input = await files[0].OpenReadAsync();
                using var data = new MemoryStream();
                var buffer = new byte[64 * 1024];
                int n;
                while ((n = await input.ReadAsync(buffer.AsMemory())) > 0)
                {
                    if (data.Length + n > KameraProgramKfrService.UkuranMaks) throw new ArgumentException("Ukuran foto maksimal 8 MB.");
                    data.Write(buffer, 0, n);
                }
                var bytes = data.ToArray();
                data.Position = 0;
                using (var codec = SkiaSharp.SKCodec.Create(data))
                {
                    if (codec is null || codec.EncodedFormat is not (SkiaSharp.SKEncodedImageFormat.Jpeg or SkiaSharp.SKEncodedImageFormat.Png) ||
                        (long)codec.Info.Width * codec.Info.Height > 32_000_000)
                        throw new ArgumentException("Pilih foto JPEG atau PNG dengan resolusi maksimal 32 megapiksel.");
                }
                await svc.SimpanFotoAsync(noRawat, bytes);
                Tampil(bytes);
                Ui.Ok(status, "Bukti foto disimpan.");
            }
            catch (Exception ex) { Ui.Err(status, ex.Message); }
        });
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 8,
            Children = { Ui.Hint(info), gambar, status, Ui.Bar(pilih, Ui.Btn("Tutup", (_, _) => dialog.Close())) },
        };
        if (TopLevel.GetTopLevel(from) is Window owner) await dialog.ShowDialog(owner);
        else dialog.Show();
    }
}
