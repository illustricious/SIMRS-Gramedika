using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SimrsGramedika.UI.Modules.About;

public partial class AboutView : UserControl
{
    public event EventHandler? BackRequested;

    public AboutView()
    {
        InitializeComponent();
        var versi = typeof(AboutView).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "-";
        this.FindControl<TextBlock>("VersiText")!.Text = $"Versi {versi.Split('+')[0]}";
    }

    private void OnBackClick(object? sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
}
