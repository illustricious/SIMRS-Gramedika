using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using SimrsGramedika.Data;
using SimrsGramedika.UI.Controls;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Registrasi;

/// <summary>"Gabung Nomor Rawat": memilih kunjungan lain pasien yang sama sebagai tujuan, lalu seluruh data kunjungan ini dipindahkan ke sana.</summary>
public static class RegistrasiGabungDialog
{
    /// <returns>No. rawat tujuan bila berhasil digabung, selain itu <c>null</c>.</returns>
    public static async Task<string?> TampilkanAsync(Control from, RegistrasiGabungService svc, string noRawat, string nama)
    {
        var status = Ui.Status();
        var tujuan = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 360 };
        var gabung = new Button { Content = "Gabungkan", MinWidth = 100, IsEnabled = false };
        var batal = new Button { Content = "Batal", MinWidth = 80 };

        IReadOnlyList<KunjunganGabung> kandidat = [];
        try
        {
            kandidat = await svc.KandidatAsync(noRawat);
            tujuan.ItemsSource = kandidat.Select(k => k.Label).ToList();
            if (kandidat.Count == 0) Ui.Err(status, "Pasien ini tidak punya kunjungan lain untuk digabung.");
            else gabung.IsEnabled = true;
        }
        catch (Exception ex) { Ui.Err(status, (ex.InnerException ?? ex).Message); }

        var win = new GramedikaWindow
        {
            Title = "Gabung Nomor Rawat", Width = 560, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        win.Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 12,
            Children =
            {
                Ui.Hint($"Seluruh data {noRawat} · {nama} (tindakan, obat, lab, radiologi, diagnosa, dan lainnya) dipindahkan ke no. rawat tujuan, lalu registrasi {noRawat} dihapus. Tidak bisa dibatalkan."),
                Ui.Form(("No. rawat tujuan", tujuan)),
                status,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { gabung, batal } },
            },
        };
        string? hasil = null;
        gabung.Click += async (_, _) =>
        {
            if (tujuan.SelectedIndex < 0) { Ui.Err(status, "Pilih no. rawat tujuan."); return; }
            var tujuanNo = kandidat[tujuan.SelectedIndex].NoRawat;
            gabung.IsEnabled = false;
            try
            {
                var periksa = await svc.PeriksaAsync(noRawat, tujuanNo);
                if (periksa.SumberTerverifikasi && !await Dialogs.ConfirmAsync(win, "Konfirmasi",
                        "Data billing sudah terverifikasi, apakah yakin mau digabung..??")) { gabung.IsEnabled = true; return; }
                await svc.GabungAsync(noRawat, tujuanNo, periksa.SumberTerverifikasi);
                hasil = tujuanNo;
                win.Close();
            }
            catch (Exception ex) { Ui.Err(status, (ex.InnerException ?? ex).Message); gabung.IsEnabled = true; }
        };
        batal.Click += (_, _) => win.Close();
        if (TopLevel.GetTopLevel(from) is Window owner) await win.ShowDialog(owner);
        else win.Show();
        return hasil;
    }
}
