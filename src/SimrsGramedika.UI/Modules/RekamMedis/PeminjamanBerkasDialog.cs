using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.UI.Controls;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.RekamMedis;

/// <summary>Formulir pinjam atau kembalikan berkas rekam medis.</summary>
public static class PeminjamanBerkasDialog
{
    /// <param name="peminjamAwal">null untuk peminjaman baru; terisi saat pengembalian.</param>
    public static async Task<bool> TampilkanAsync(Control from, PeminjamanBerkasService svc, AuthenticatedUser user,
        string noRm, string pasien, SimrsGramedika.Data.Sql.Row? dikembalikan)
    {
        var kembali = dikembalikan is not null;
        var petugas = (await svc.PetugasAsync()).Select(x => $"{x.Kode}  •  {x.Nama}").ToList();
        var ruang = (await svc.RuangAsync(null)).Select(x => $"{x.Kode}  •  {x.Nama}").ToList();
        var peminjam = new TextBox { Text = dikembalikan?.S("peminjam") ?? "", MaxLength = 60, MinWidth = 280, IsEnabled = !kembali };
        var cbRuang = Ui.Choice(ruang, ruang.FirstOrDefault(x => kembali && x.StartsWith(dikembalikan!.S("id_ruang") + "  •", StringComparison.Ordinal)));
        cbRuang.IsEnabled = !kembali;
        if (cbRuang.SelectedIndex < 0 && ruang.Count > 0) cbRuang.SelectedIndex = 0;
        var cbPetugas = Ui.Choice(petugas, petugas.FirstOrDefault(x => x.StartsWith(user.UserId + "  •", StringComparison.Ordinal)));
        if (cbPetugas.SelectedIndex < 0 && petugas.Count > 0) cbPetugas.SelectedIndex = 0;
        var tanggal = new CalendarDatePicker { SelectedDate = DateTime.Today };

        var status = Ui.Status();
        var simpan = new Button { Content = kembali ? "Kembalikan" : "Pinjam", MinWidth = 120 };
        var batal = new Button { Content = "Batal", MinWidth = 80 };
        var win = new GramedikaWindow
        {
            Title = $"{(kembali ? "Pengembalian" : "Peminjaman")} Berkas · {noRm} · {pasien}",
            Width = 520,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(16), Spacing = 12,
                Children =
                {
                    Ui.Form(("Peminjam *", peminjam), ("Ruang Peminjam *", cbRuang), (kembali ? "Tgl. Kembali *" : "Tgl. Pinjam *", tanggal), ("Petugas *", cbPetugas)),
                    status,
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { simpan, batal } },
                },
            },
        };

        var ok = false;
        simpan.Click += async (_, _) =>
        {
            try
            {
                var nip = (cbPetugas.SelectedItem as string)?.Split("  •  ")[0] ?? "";
                var tgl = tanggal.SelectedDate ?? DateTime.Today;
                if (kembali) await svc.KembalikanAsync(user, dikembalikan!, nip, tgl);
                else await svc.PinjamAsync(user, noRm, peminjam.Text ?? "", (cbRuang.SelectedItem as string)?.Split("  •  ")[0] ?? "", nip, tgl);
                ok = true;
                win.Close();
            }
            catch (Exception ex) { Ui.Err(status, ex.Message); }
        };
        batal.Click += (_, _) => win.Close();
        if (TopLevel.GetTopLevel(from) is Window owner) await win.ShowDialog(owner);
        else win.Show();
        return ok;
    }
}
