using Avalonia.Controls;
using SimrsGramedika.UI.Controls;
using SimrsGramedika.Data.Master;

namespace SimrsGramedika.UI.Modules.Shared;

/// <summary>Membuka data rujukan/sampah dalam jendela sendiri, seperti dialog yang dibuka dari jendela induk di Khanza.</summary>
public static class ReferensiDialog
{
    public static async Task BukaAsync(Control induk, MasterSpec spec)
    {
        if (TopLevel.GetTopLevel(induk) is not Window pemilik) return;
        var view = new MasterView(spec);
        var jendela = new GramedikaWindow
        {
            Title = spec.Title, Width = 1000, Height = 680, Content = view, WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        view.BackRequested += (_, _) => jendela.Close();
        jendela.Opened += async (_, _) => await view.ReloadAsync();
        await jendela.ShowDialog(pemilik);
    }

    public static Button Tombol(Control induk, MasterSpec spec, Func<Task>? sesudah = null)
    {
        var b = new Button { Content = spec.Title };
        b.Click += async (_, _) =>
        {
            await BukaAsync(induk, spec);
            if (sesudah is not null) await sesudah();
        };
        return b;
    }
}
