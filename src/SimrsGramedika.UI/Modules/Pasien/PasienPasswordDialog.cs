using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using SimrsGramedika.Data;
using SimrsGramedika.UI.Controls;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Pasien;

/// <summary>Kata sandi portal pasien (<c>personal_pasien</c>), seperti panel Ubah Password di <c>DlgPasien</c>.</summary>
public static class PasienPasswordDialog
{
    public static async Task<bool> TampilkanAsync(Control from, PasienPasswordService svc, string noRm, string nama)
    {
        var kotak = Ui.Text("Kata sandi", PasienPasswordService.MaksPanjang, await svc.BacaAsync(noRm));
        var status = Ui.Status();
        var simpan = new Button { Content = "Simpan", MinWidth = 100 };
        var batal = new Button { Content = "Batal", MinWidth = 80 };
        var win = new GramedikaWindow
        {
            Title = $"Password Pasien · {noRm} · {nama}", Width = 460, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        win.Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 12,
            Children = { Ui.Form(("Kata sandi", kotak)), status,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { simpan, batal } } },
        };
        var ok = false;
        simpan.Click += async (_, _) =>
        {
            try { await svc.SimpanAsync(noRm, kotak.Text ?? ""); ok = true; win.Close(); }
            catch (Exception ex) { Ui.Err(status, ex.Message); }
        };
        batal.Click += (_, _) => win.Close();
        if (TopLevel.GetTopLevel(from) is Window owner) await win.ShowDialog(owner);
        else win.Show();
        return ok;
    }
}
