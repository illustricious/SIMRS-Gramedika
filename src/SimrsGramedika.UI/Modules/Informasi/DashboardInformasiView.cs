using Avalonia.Controls;
using Avalonia.Threading;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Master;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Informasi;

public sealed class DashboardInformasiView : PageView
{
    private readonly ReportRepository _repo;
    private readonly (ReportSpec Spec, DataGrid Grid)[] _panel;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(10) };
    private bool _memuat;

    public DashboardInformasiView(string judul, ReportSpec[] specs, DatabaseSettings? settings = null)
    {
        _repo = new(settings ?? DatabaseSettings.Load());
        _panel = specs.Select(spec => (spec,
            Ui.Grid(spec.Columns.Select(c => new Col(c.Column, c.Header)).ToArray()))).ToArray();

        Control body = _panel.Length == 1 ? _panel[0].Grid : new TabControl
        {
            ItemsSource = _panel.Select(p => new TabItem { Header = p.Spec.Title, Content = p.Grid }).ToArray(),
        };
        Build(judul, body, null, Ui.Bar(Ui.Btn("Muat Ulang", async (_, _) => await ReloadAsync())));
        _timer.Tick += async (_, _) => await ReloadAsync();
        AttachedToVisualTree += (_, _) => _timer.Start();
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    public override async Task ReloadAsync()
    {
        if (_memuat) return;
        _memuat = true;
        try
        {
            await RunAsync(async () =>
            {
                foreach (var (spec, grid) in _panel)
                    Ui.Fill(grid, await _repo.RunAsync(spec, null, default, default, 0));
                Ui.Info(StatusText, $"Diperbarui {DateTime.Now:HH:mm:ss}");
            });
        }
        finally { _memuat = false; }
    }
}
