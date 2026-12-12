using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.UI.Controls;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.RekamMedis;

/// <summary>Daftar riwayat persalinan satu ibu dengan tambah dan hapus.</summary>
public static class RiwayatPersalinanDialog
{
    public static async Task TampilkanAsync(Control from, RiwayatPersalinanService svc, string noRm, string nama)
    {
        var grid = Ui.Grid(new Col("tgl", "Tgl/Thn", 100), new Col("tempat", "Tempat Persalinan", 150), new Col("usia", "Usia Hamil", 90),
            new Col("jenis", "Jenis Persalinan", 120), new Col("penolong", "Penolong", 120), new Col("penyulit", "Penyulit", 130),
            new Col("jk", "J.K.", 50), new Col("bbpb", "BB/PB", 70), new Col("keadaan", "Keadaan", 130));
        var status = Ui.Status();
        var data = new List<RiwayatPersalinanItem>();
        async Task MuatAsync()
        {
            data = await svc.DaftarAsync(noRm);
            Ui.FillRows(grid, data.Select(d => new GridRow(
                [d.TglThn, d.Tempat, d.UsiaHamil, d.Jenis, d.Penolong, d.Penyulit, d.Jk, d.BbPb, d.Keadaan], d)));
        }

        var tanggal = new CalendarDatePicker { SelectedDate = DateTime.Today };
        TextBox T(int maks, int lebar = 150) => new() { MaxLength = maks, MinWidth = lebar };
        var tempat = T(30); var usia = T(20); var jenis = T(20); var penolong = T(30); var penyulit = T(40); var bbpb = T(10); var keadaan = T(40);
        var jk = Ui.Choice(["Laki-Laki", "Perempuan", "-"], "Laki-Laki");
        var win = new GramedikaWindow
        {
            Title = $"Riwayat Persalinan · {noRm} · {nama}", Width = 980, Height = 640,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        var tambah = Ui.Btn("Tambah", async (_, _) =>
        {
            try
            {
                var kode = jk.SelectedIndex switch { 0 => "L", 1 => "P", _ => "-" };
                await svc.TambahAsync(noRm, new RiwayatPersalinanItem(
                    tanggal.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "", tempat.Text ?? "", usia.Text ?? "",
                    jenis.Text ?? "", penolong.Text ?? "", penyulit.Text ?? "", kode, bbpb.Text ?? "", keadaan.Text ?? ""));
                foreach (var t in new[] { tempat, usia, jenis, penolong, penyulit, bbpb, keadaan }) t.Text = "";
                await MuatAsync();
                Ui.Ok(status, "Riwayat persalinan ditambahkan.");
            }
            catch (Exception ex) { Ui.Err(status, ex.Message); }
        });
        var hapus = Ui.Btn("Hapus", async (_, _) =>
        {
            try
            {
                var item = Ui.Selected<RiwayatPersalinanItem>(grid) ?? throw new InvalidOperationException("Pilih baris yang akan dihapus.");
                if (!await Dialogs.ConfirmAsync(win, "Hapus Data", $"Hapus riwayat persalinan {item.TglThn}? Semua baris pada tanggal itu ikut terhapus.")) return;
                await svc.HapusAsync(noRm, item.TglThn);
                await MuatAsync();
                Ui.Ok(status, "Riwayat persalinan dihapus.");
            }
            catch (Exception ex) { Ui.Err(status, ex.Message); }
        });
        win.Content = new DockPanel
        {
            Margin = new Thickness(16),
            Children =
            {
                Dock(status, Avalonia.Controls.Dock.Bottom),
                Dock(Ui.Form(("Tgl/Thn *", tanggal), ("Tempat Persalinan *", tempat), ("Usia Hamil *", usia), ("Jenis Persalinan *", jenis),
                    ("Penolong *", penolong), ("Penyulit *", penyulit), ("J.K.", jk), ("BB/PB *", bbpb), ("Keadaan *", keadaan)),
                    Avalonia.Controls.Dock.Top),
                Dock(Ui.Bar(tambah, hapus, Ui.Btn("Tutup", (_, _) => win.Close())), Avalonia.Controls.Dock.Top),
                grid,
            },
        };
        await MuatAsync();
        if (TopLevel.GetTopLevel(from) is Window owner) await win.ShowDialog(owner);
        else win.Show();
    }

    private static T Dock<T>(T c, Dock d) where T : Control { DockPanel.SetDock(c, d); return c; }
}
