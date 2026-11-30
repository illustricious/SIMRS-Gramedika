using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Controls;

/// <summary>Title bar shared by secondary windows. Main and Login have their own title bars.</summary>
public class GramedikaWindow : Window
{
    private Border? _titleBar;
    private ContentControl? _body;

    protected override Type StyleKeyOverride => typeof(Window);

    public GramedikaWindow()
    {
        if (!OperatingSystem.IsMacOS())
        {
            WindowDecorations = WindowDecorations.BorderOnly;
            ExtendClientAreaToDecorationsHint = true;
        }
        Ui.Themed(this, BackgroundProperty, "ThemeBackgroundBrush");
    }

    // The original window content after the chrome is installed.
    protected internal object? BodyContent => _body is null ? Content : _body.Content;

    protected override void OnOpened(EventArgs e)
    {
        if (!OperatingSystem.IsMacOS() && _titleBar is null) TambahBilahJudul();
        base.OnOpened(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty && _titleBar is not null)
            _titleBar.IsVisible = WindowState != WindowState.FullScreen;
    }

    private void TambahBilahJudul()
    {
        var original = Content;
        Content = null;
        _body = new ContentControl
        {
            Content = original,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };
        var judul = new TextBlock
        {
            Margin = new Thickness(12, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = Brushes.White,
        };
        judul.Bind(TextBlock.TextProperty, new Binding(nameof(Title)) { Source = this });
        var tombol = new WindowButtons { VerticalAlignment = VerticalAlignment.Center };
        tombol.AturDialog(Owner is not null, CanMinimize, CanResize && CanMaximize);
        var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { judul, tombol } };
        Grid.SetColumn(tombol, 1);
        _titleBar = new Border
        {
            MinHeight = 36, BorderThickness = new Thickness(0, 0, 0, 2), Child = bar,
            IsVisible = WindowState != WindowState.FullScreen,
        };
        Ui.Themed(_titleBar, Border.BackgroundProperty, "TegasNavigationBrush");
        Ui.Themed(_titleBar, Border.BorderBrushProperty, "ThemeAccentBrush");
        WindowDecorationProperties.SetElementRole(_titleBar, WindowDecorationsElementRole.TitleBar);
        var root = new DockPanel { Children = { _titleBar, _body } };
        DockPanel.SetDock(_titleBar, Dock.Top);
        Content = root;
    }
}
