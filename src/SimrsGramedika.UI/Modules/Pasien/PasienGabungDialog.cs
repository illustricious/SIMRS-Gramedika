using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using SimrsGramedika.Data;
using SimrsGramedika.UI.Controls;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Pasien;

/// <summary>"Gabungkan Ke Nomor RM": memindahkan seluruh data satu pasien ke pasien lain lalu menghapus pasien sumber.</summary>
public static class PasienGabungDialog
{
    public static async Task<bool> TampilkanAsync(Control from, PasienGabungService svc, string noRm, string nama)
    {
        var tujuan = Ui.Text("No. RM tujuan");
        var namaTujuan = new TextBox { IsReadOnly = true };
        var status = Ui.Status();
        var cari = new Button { Content = "Cari" };
        var gabung = new Button { Content = "Gabungkan", MinWidth = 100, IsEnabled = false };
        var batal = new Button { Content = "Batal", MinWidth = 80 };

        async Task CariAsync()
        {
            namaTujuan.Text = "";
            gabung.IsEnabled = false;
            var rm = (tujuan.Text ?? "").Trim();
            if (rm.Length == 0) return;
            try
            {
                var n = await svc.NamaAsync(rm);
                if (n is null) { Ui.Err(status, "Data pasien tidak ditemukan."); return; }
                if (rm == noRm) { Ui.Err(status, "No. RM dan No. RM tujuan tidak boleh sama."); return; }
                namaTujuan.Text = n;
                gabung.IsEnabled = true;
                Ui.Info(status, "");
            }
            catch (Exception ex) { Ui.Err(status, ex.Message); }
        }
        cari.Click += async (_, _) => await CariAsync();
        tujuan.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) { e.Handled = true; await CariAsync(); } };
        tujuan.TextChanged += (_, _) => { gabung.IsEnabled = false; namaTujuan.Text = ""; };

        var win = new GramedikaWindow
        {
            Title = "Gabungkan Ke Nomor RM", Width = 520, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        win.Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 12,
            Children =
            {
                Ui.Hint($"Seluruh data {noRm} · {nama} dipindahkan ke no. RM tujuan, lalu pasien {noRm} dihapus. Tidak bisa dibatalkan."),
                Ui.Form(("No. RM tujuan", tujuan), ("Nama tujuan", namaTujuan)),
                status,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cari, gabung, batal } },
            },
        };
        var ok = false;
        gabung.Click += async (_, _) =>
        {
            gabung.IsEnabled = false;
            try
            {
                await svc.GabungAsync(noRm, (tujuan.Text ?? "").Trim());
                ok = true;
                win.Close();
            }
            catch (Exception ex) { Ui.Err(status, (ex.InnerException ?? ex).Message); gabung.IsEnabled = true; }
        };
        batal.Click += (_, _) => win.Close();
        if (TopLevel.GetTopLevel(from) is Window owner) await win.ShowDialog(owner);
        else win.Show();
        return ok;
    }
}
