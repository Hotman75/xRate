using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;
using xRate.Core.Currencies;

namespace xRate.App.Flags;

/// <summary>
/// Brushes of the drawn tokens, built from the shared <see cref="FlagTokenTable"/> (also used to render the
/// extension icons). Metals: radial gradient lit from the top left (gold taken from the design of the "xau" flag);
/// cryptos: brand-like flat colors. Fixed colors, theme independent (like the flags themselves).
/// </summary>
internal static class FlagTokenPalette
{
    /// <summary>Fill of the token disc.</summary>
    public static Brush CreateFill(FlagTokenKind kind)
    {
        FlagTokenStyle style = FlagTokenTable.GetStyle(FlagTokenKindMap.ToShared(kind));
        return style.IsGradient ? Metal(style) : new SolidColorBrush(Rgb(style.Fill));
    }

    /// <summary>Color of the label drawn on the token.</summary>
    public static Color LabelColor(FlagTokenKind kind) =>
        Rgb(FlagTokenTable.GetStyle(FlagTokenKindMap.ToShared(kind)).Label);

    private static RadialGradientBrush Metal(FlagTokenStyle style)
    {
        var center = new Point(FlagTokenTable.GradientCenterX, FlagTokenTable.GradientCenterY);
        var brush = new RadialGradientBrush
        {
            Center = center,
            GradientOrigin = center,
            RadiusX = FlagTokenTable.GradientRadius,
            RadiusY = FlagTokenTable.GradientRadius,
        };
        brush.GradientStops.Add(new GradientStop { Color = Rgb(style.Highlight), Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = Rgb(style.Fill), Offset = FlagTokenTable.GradientMidOffset });
        brush.GradientStops.Add(new GradientStop { Color = Rgb(style.Shade), Offset = 1 });
        return brush;
    }

    private static Color Rgb(uint rgb) =>
        Color.FromArgb(0xFF, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
