using xRate.Core.Charting;

namespace xRate.Presentation.Imaging;

/// <summary>
/// Colors of the hero card, per theme: "Fluent signature" blue direction (accent, up and down colors of the app's
/// Tokens.xaml; card gradient, fill opacity and edge of the Details pane mockup).
/// </summary>
/// <param name="CardFrom">Card gradient, top-left.</param>
/// <param name="CardTo">Card gradient, bottom-right.</param>
/// <param name="Edge">1 px inner outline of the card.</param>
/// <param name="Line">Curve stroke (brand accent).</param>
/// <param name="FillTop">Fill under the curve at its highest point (fades to transparent at the card bottom).</param>
/// <param name="DotRing">Ring around the final dot (separates it from the curve).</param>
/// <param name="Up">Final dot of a rising series.</param>
/// <param name="Down">Final dot of a falling series.</param>
public sealed record HeroPalette(
    RgbaColor CardFrom,
    RgbaColor CardTo,
    RgbaColor Edge,
    RgbaColor Line,
    RgbaColor FillTop,
    RgbaColor DotRing,
    RgbaColor Up,
    RgbaColor Down)
{
    /// <summary>Dark theme palette.</summary>
    public static HeroPalette Dark { get; } = new(
        CardFrom: RgbaColor.FromRgb(0x0E3566),
        CardTo: RgbaColor.FromRgb(0x0A1D3D),
        Edge: RgbaColor.FromRgb(0xFFFFFF, 0.12),
        Line: RgbaColor.FromRgb(0x4CA8FF),
        FillTop: RgbaColor.FromRgb(0x4CA8FF, 0.42),
        DotRing: RgbaColor.FromRgb(0x0A1D3D),
        Up: RgbaColor.FromRgb(0x6CCB5F),
        Down: RgbaColor.FromRgb(0xFF99A4));

    /// <summary>Light theme palette.</summary>
    public static HeroPalette Light { get; } = new(
        CardFrom: RgbaColor.FromRgb(0xDCEBFA),
        CardTo: RgbaColor.FromRgb(0xBFD9F4),
        Edge: RgbaColor.FromRgb(0x000000, 0.08),
        Line: RgbaColor.FromRgb(0x0067C0),
        FillTop: RgbaColor.FromRgb(0x0067C0, 0.30),
        DotRing: RgbaColor.FromRgb(0xFFFFFF),
        Up: RgbaColor.FromRgb(0x0F7B0F),
        Down: RgbaColor.FromRgb(0xC42B1C));

    /// <summary>Palette of <paramref name="theme"/>.</summary>
    public static HeroPalette For(HeroTheme theme) => theme == HeroTheme.Light ? Light : Dark;

    /// <summary>Color of the final dot: up, down, or the accent for a flat (or too short) series.</summary>
    public RgbaColor DotFor(TrendDirection direction) => direction switch
    {
        TrendDirection.Up => Up,
        TrendDirection.Down => Down,
        _ => Line,
    };
}
