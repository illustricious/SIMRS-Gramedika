using Avalonia;
using Avalonia.Controls;

namespace SimrsGramedika.UI.Modules.Shared;

/// <summary>Perintah mengalir dari kiri (boleh melipat), lalu "ekor" (Record dan Keluar) tepat di sebelahnya.</summary>
internal sealed class BarisPerintah : Panel
{
    public BarisPerintah(Control perintah, Control ekor)
    {
        Children.Add(perintah);
        Children.Add(ekor);
    }

    protected override Size MeasureOverride(Size tersedia)
    {
        var (perintah, ekor) = (Children[0], Children[1]);
        ekor.Measure(Size.Infinity);
        perintah.Measure(new Size(Math.Max(0, tersedia.Width - ekor.DesiredSize.Width), tersedia.Height));
        return new Size(perintah.DesiredSize.Width + ekor.DesiredSize.Width,
            Math.Max(perintah.DesiredSize.Height, ekor.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size akhir)
    {
        var (perintah, ekor) = (Children[0], Children[1]);
        var lebar = Math.Min(perintah.DesiredSize.Width, Math.Max(0, akhir.Width - ekor.DesiredSize.Width));
        perintah.Arrange(new Rect(0, 0, lebar, akhir.Height));
        ekor.Arrange(new Rect(lebar, akhir.Height - ekor.DesiredSize.Height, ekor.DesiredSize.Width, ekor.DesiredSize.Height));
        return akhir;
    }
}
