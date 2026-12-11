using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Controls;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.RekamMedis;

/// <summary>Isian satu catatan HAIs, klasifikasi pasien atau insiden keselamatan untuk satu kunjungan.</summary>
public static class CatatanRanapDialog
{
    /// <summary>Menampilkan formulir; <paramref name="awal"/> mengisi nilai lama bila mengubah. Hasil <c>true</c> bila tersimpan.</summary>
    public static async Task<bool> TampilkanAsync(Control from, CatatanRanap spec, CatatanRanapRepository repo, AuthenticatedUser user,
        string noRawat, string pasien, Row? awal)
    {
        var ubah = awal is not null;
        var kontrol = new Dictionary<string, Control>();
        var baris = new List<(string, Control)>();
        foreach (var b in spec.Bidang)
        {
            var lama = awal?.S(b.Kolom) ?? "";
            Control c;
            switch (b.Jenis)
            {
                case JenisBidang.Tanggal:
                    c = new CalendarDatePicker
                    {
                        SelectedDate = DateTime.TryParse(lama, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : DateTime.Today,
                        IsEnabled = !(ubah && spec.Kunci.Contains(b.Kolom)),
                    };
                    break;
                case JenisBidang.Jam:
                    c = new TextBox
                    {
                        Text = lama.Length >= 8 ? lama[..8] : DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                        MinWidth = 120, IsEnabled = !(ubah && spec.Kunci.Contains(b.Kolom)),
                    };
                    break;
                case JenisBidang.Pilihan:
                    c = Ui.Choice(b.Pilihan!, b.Pilihan!.Contains(lama) ? lama : null);
                    break;
                case JenisBidang.Lookup:
                    {
                        var daftar = (await repo.LookupAsync(b.LookupSql!)).Select(x => $"{x.Kode}  •  {x.Nama}").ToList();
                        c = Ui.Choice(daftar, daftar.FirstOrDefault(x => x.StartsWith(lama + "  •", StringComparison.Ordinal)));
                        ((ComboBox)c).SelectedIndex = Math.Max(((ComboBox)c).SelectedIndex, daftar.Count > 0 ? 0 : -1);
                        break;
                    }
                case JenisBidang.Angka:
                    c = new TextBox { Text = lama.Length > 0 ? lama : "0", MinWidth = 100 };
                    break;
                default:
                    c = new TextBox { Text = lama, MaxLength = b.Maks, MinWidth = 280, AcceptsReturn = b.Maks > 100, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
                    break;
            }
            kontrol[b.Kolom] = c;
            baris.Add((b.Wajib ? b.Label + " *" : b.Label, c));
        }

        var status = Ui.Status();
        var simpan = new Button { Content = ubah ? "Simpan Perubahan" : "Simpan", MinWidth = 120 };
        var batal = new Button { Content = "Batal", MinWidth = 80 };
        var win = new GramedikaWindow
        {
            Title = $"{spec.Judul} · {noRawat} · {pasien}",
            Width = 560,
            MaxHeight = 720,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new DockPanel
            {
                Margin = new Thickness(16),
                Children =
                {
                    Dock(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { simpan, batal } }, Avalonia.Controls.Dock.Bottom),
                    Dock(status, Avalonia.Controls.Dock.Bottom),
                    new ScrollViewer { Content = Ui.Form([.. baris]), MaxHeight = 560 },
                },
            },
        };

        var tersimpan = false;
        simpan.Click += async (_, _) =>
        {
            try
            {
                var isi = new Dictionary<string, string>();
                foreach (var b in spec.Bidang)
                {
                    isi[b.Kolom] = kontrol[b.Kolom] switch
                    {
                        CalendarDatePicker dp => dp.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "",
                        ComboBox cb when b.Jenis == JenisBidang.Lookup => (cb.SelectedItem as string)?.Split("  •  ")[0] ?? "",
                        ComboBox cb => cb.SelectedItem as string ?? "",
                        TextBox tb => tb.Text ?? "",
                        _ => "",
                    };
                }
                if (ubah) await repo.UbahAsync(user, spec, noRawat, isi);
                else await repo.SimpanAsync(user, spec, noRawat, isi);
                tersimpan = true;
                win.Close();
            }
            catch (Exception ex) { Ui.Err(status, ex.Message); }
        };
        batal.Click += (_, _) => win.Close();

        if (TopLevel.GetTopLevel(from) is Window owner) await win.ShowDialog(owner);
        else win.Show();
        return tersimpan;
    }

    private static T Dock<T>(T c, Dock d) where T : Control { DockPanel.SetDock(c, d); return c; }
}
