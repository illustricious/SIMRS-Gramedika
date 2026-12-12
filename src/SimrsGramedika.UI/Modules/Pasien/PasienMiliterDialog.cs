using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using SimrsGramedika.Data;
using SimrsGramedika.UI.Controls;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Pasien;

/// <summary>Data kedinasan TNI dan POLRI satu pasien; kotak centang yang dimatikan menghapus datanya.</summary>
public static class PasienMiliterDialog
{
    private static readonly string[] Jenis = ["golongan", "pangkat", "satuan", "jabatan"];

    public static async Task<bool> TampilkanAsync(Control from, PasienMiliterService svc, string noRm, string nama)
    {
        var bagian = new List<(KesatuanPasien Kesatuan, CheckBox Cek, ComboBox[] Combo, List<PilihanMiliter>[] Daftar)>();
        var isi = new StackPanel { Spacing = 12 };
        foreach (var k in new[] { KesatuanPasien.Tni, KesatuanPasien.Polri })
        {
            var ada = await svc.BacaAsync(noRm, k);
            var daftar = new List<PilihanMiliter>[4];
            var combo = new ComboBox[4];
            var nilaiAwal = ada is null ? null : new[] { ada.Golongan, ada.Pangkat, ada.Satuan, ada.Jabatan };
            for (var i = 0; i < 4; i++)
            {
                daftar[i] = await svc.MasterAsync(k, Jenis[i]);
                combo[i] = Ui.Choice(daftar[i].Select(x => x.Nama).ToList());
                combo[i].SelectedIndex = nilaiAwal is null ? (daftar[i].Count > 0 ? 0 : -1) : daftar[i].FindIndex(x => x.Id == nilaiAwal[i]);
            }
            var cek = new CheckBox { Content = $"Anggota {k.ToString().ToUpperInvariant()}", IsChecked = ada is not null };
            foreach (var c in combo) c.IsEnabled = ada is not null;
            cek.IsCheckedChanged += (_, _) => { foreach (var c in combo) c.IsEnabled = cek.IsChecked == true; };
            bagian.Add((k, cek, combo, daftar));
            isi.Children.Add(cek);
            isi.Children.Add(Ui.Form(("Golongan", combo[0]), ("Pangkat", combo[1]), ("Satuan", combo[2]), ("Jabatan", combo[3])));
        }

        var status = Ui.Status();
        var simpan = new Button { Content = "Simpan", MinWidth = 100 };
        var batal = new Button { Content = "Batal", MinWidth = 80 };
        var win = new GramedikaWindow
        {
            Title = $"Data TNI/POLRI · {noRm} · {nama}", Width = 520, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        win.Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 12,
            Children = { isi, status, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { simpan, batal } } },
        };
        var ok = false;
        simpan.Click += async (_, _) =>
        {
            try
            {
                foreach (var (k, cek, combo, daftar) in bagian)
                {
                    if (cek.IsChecked != true) { await svc.SimpanAsync(noRm, k, null); continue; }
                    if (combo.Any(c => c.SelectedIndex < 0)) throw new InvalidOperationException($"Lengkapi golongan, pangkat, satuan dan jabatan {k.ToString().ToUpperInvariant()}.");
                    await svc.SimpanAsync(noRm, k, new DataMiliter(daftar[0][combo[0].SelectedIndex].Id, daftar[1][combo[1].SelectedIndex].Id,
                        daftar[2][combo[2].SelectedIndex].Id, daftar[3][combo[3].SelectedIndex].Id));
                }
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
