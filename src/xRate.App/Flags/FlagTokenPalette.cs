using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace xRate.App.Flags;

/// <summary>
/// Colors of the drawn tokens. Metals: radial gradient lit from the top left (gold taken from the mockup
/// flag "xau", docs/maquettes/src/lib.js); cryptos: brand-like flat colors. Fixed colors, theme independent
/// (like the flags themselves).
/// </summary>
internal static class FlagTokenPalette
{
    /// <summary>Fill of the token disc.</summary>
    public static Brush CreateFill(FlagTokenKind kind) => kind switch
    {
        FlagTokenKind.Gold => Metal(0xFFF1B8, 0xF2C14E, 0xB9831A),
        FlagTokenKind.Silver => Metal(0xF7F8FA, 0xCDD2D9, 0x8E959F),
        FlagTokenKind.Platinum => Metal(0xF1F4F6, 0xBAC5CD, 0x74828D),
        FlagTokenKind.Palladium => Metal(0xF2EEE8, 0xC9BFB1, 0x8A7F70),
        FlagTokenKind.Bitcoin => Flat(0xF7931A),
        FlagTokenKind.Ether => Flat(0x627EEA),
        FlagTokenKind.Crypto => Flat(0x3F4C6B),
        _ => Flat(0x8A8F98),
    };

    /// <summary>Color of the label drawn on the token.</summary>
    public static Color LabelColor(FlagTokenKind kind) => kind switch
    {
        FlagTokenKind.Gold => Rgb(0x6B4508),
        FlagTokenKind.Silver => Rgb(0x3D434B),
        FlagTokenKind.Platinum => Rgb(0x2E3A44),
        FlagTokenKind.Palladium => Rgb(0x433A2E),
        _ => Rgb(0xFFFFFF),
    };

    private static RadialGradientBrush Metal(uint light, uint mid, uint dark)
    {
        var brush = new RadialGradientBrush
        {
            Center = new Point(0.35, 0.3),
            GradientOrigin = new Point(0.35, 0.3),
            RadiusX = 0.8,
            RadiusY = 0.8,
        };
        brush.GradientStops.Add(new GradientStop { Color = Rgb(light), Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = Rgb(mid), Offset = 0.45 });
        brush.GradientStops.Add(new GradientStop { Color = Rgb(dark), Offset = 1 });
        return brush;
    }

    private static SolidColorBrush Flat(uint rgb) => new(Rgb(rgb));

    private static Color Rgb(uint rgb) =>
        Color.FromArgb(0xFF, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
