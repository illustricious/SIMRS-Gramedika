using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Bagian bersama layar bridging yang mengirim data: satu pekerjaan pada satu waktu dan isian pencarian.</summary>
public abstract class BridgingLayar : PageView
{
    protected readonly TabControl Tab = new();
    protected WrapPanel Perintah = new();
    private bool _sibuk;

    protected bool Sibuk => _sibuk;

    protected static TextBox Baca() => new() { IsReadOnly = true, MinWidth = 160 };
    protected static CalendarDatePicker Tanggal() => new() { SelectedDate = DateTime.Today };
    protected static DateOnly Hari(CalendarDatePicker p) =>
        DateOnly.FromDateTime(p.SelectedDate ?? throw new InvalidOperationException("Tanggal tidak boleh kosong."));
    protected static void Atur(CalendarDatePicker p, DateOnly t) => p.SelectedDate = t.ToDateTime(TimeOnly.MinValue);
    protected static string T(TextBox t) => t.Text?.Trim() ?? "";

    protected static Grid Dampingi(Control isian, string label, Func<Task> cari)
    {
        var b = new Button { Content = "...", MinWidth = 32, Margin = new Thickness(2, 0, 0, 0) };
        ToolTip.SetTip(b, label);
        AutomationProperties.SetName(b, "Cari " + label);
        b.Click += async (_, _) => await cari();
        var g = new Grid { ColumnDefinitions = new("*,Auto") };
        Grid.SetColumn(b, 1);
        g.Children.Add(isian);
        g.Children.Add(b);
        return g;
    }

    protected static Grid Isian(List<(string Label, Control Control)> baris)
    {
        foreach (var (label, c) in baris)
            if (c is TextBox or ComboBox or CalendarDatePicker) AutomationProperties.SetName(c, label);
        return Ui.FormColumns(baris, 2);
    }

    protected async Task<Row?> PilihAsync(string judul, Col[] kolom, Func<string, Task<List<Row>>> cari, string? label = null)
    {
        var dialog = new PilihDialog(judul, kolom, cari, label);
        return await dialog.ShowForAsync(this) ? dialog.Terpilih : null;
    }

    protected static Col[] KolomSpec(BpjsSpec s) => s.Kolom.Select(k => new Col(k.Sumber, k.Judul)).ToArray();

    protected async Task KerjaAsync(Func<Task> kerja)
    {
        if (_sibuk) return;
        _sibuk = true;
        Perintah.IsEnabled = Tab.IsEnabled = false;
        InvalidOperationException? penting = null;
        try
        {
            await RunAsync(async () =>
            {
                try { await kerja(); }
                catch (InvalidOperationException ex) when (ex is HasilTidakPastiException or SuratBelumTercatatException) { penting = ex; throw; }
            });
        }
        finally
        {
            _sibuk = false;
            Perintah.IsEnabled = Tab.IsEnabled = true;
        }
        if (penting is not null) await PeringatkanAsync(penting);
    }

    protected virtual Task PeringatkanAsync(InvalidOperationException galat) => Dialogs.InfoAsync(this, "Periksa data", galat.Message);

    protected static void Buka(string path) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
}
