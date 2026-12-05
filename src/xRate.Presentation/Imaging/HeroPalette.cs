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
/// <remarks>Caption colors (label, value, badges) are init properties, so the positional shape stays unchanged.</remarks>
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
        Down: RgbaColor.FromRgb(0xFF99A4))
    {
        Label = RgbaColor.FromRgb(0xFFFFFF, 0.74),
        Value = RgbaColor.FromRgb(0xFFFFFF),
        BadgeNeutral = RgbaColor.FromRgb(0xFFFFFF, 0.16),
        BadgeNeutralText = RgbaColor.FromRgb(0xFFFFFF),
    };

    /// <summary>Light theme palette.</summary>
    public static HeroPalette Light { get; } = new(
        CardFrom: RgbaColor.FromRgb(0xDCEBFA),
        CardTo: RgbaColor.FromRgb(0xBFD9F4),
        Edge: RgbaColor.FromRgb(0x000000, 0.08),
        Line: RgbaColor.FromRgb(0x0067C0),
        FillTop: RgbaColor.FromRgb(0x0067C0, 0.30),
        DotRing: RgbaColor.FromRgb(0xFFFFFF),
        Up: RgbaColor.FromRgb(0x0F7B0F),
        Down: RgbaColor.FromRgb(0xC42B1C))
    {
        Label = RgbaColor.FromRgb(0x0B2A4A, 0.72),
        Value = RgbaColor.FromRgb(0x0B1F36),
        BadgeNeutral = RgbaColor.FromRgb(0x0B2A4A, 0.12),
        BadgeNeutralText = RgbaColor.FromRgb(0x0B1F36),
    };

    /// <summary>Small caption label ("EUR → USD · 30 days").</summary>
    public RgbaColor Label { get; init; } = RgbaColor.FromRgb(0xFFFFFF, 0.74);

    /// <summary>Big caption value ("1.0834").</summary>
    public RgbaColor Value { get; init; } = RgbaColor.FromRgb(0xFFFFFF);

    /// <summary>Badge of a rising change (same green in both themes, like the list tags).</summary>
    public RgbaColor BadgeUp { get; init; } = RgbaColor.FromRgb(0x0F7B0F);

    /// <summary>Badge of a falling change (same red in both themes, like the list tags).</summary>
    public RgbaColor BadgeDown { get; init; } = RgbaColor.FromRgb(0xC42B1C);

    /// <summary>Text of the Up and Down badges.</summary>
    public RgbaColor BadgeText { get; init; } = RgbaColor.FromRgb(0xFFFFFF);

    /// <summary>Badge of an unchanged rate.</summary>
    public RgbaColor BadgeNeutral { get; init; } = RgbaColor.FromRgb(0xFFFFFF, 0.16);

    /// <summary>Text of the neutral badge.</summary>
    public RgbaColor BadgeNeutralText { get; init; } = RgbaColor.FromRgb(0xFFFFFF);

    /// <summary>Palette of <paramref name="theme"/>.</summary>
    public static HeroPalette For(HeroTheme theme) => theme == HeroTheme.Light ? Light : Dark;

    /// <summary>Color of the final dot: up, down, or the accent for a flat (or too short) series.</summary>
    public RgbaColor DotFor(TrendDirection direction) => direction switch
    {
        TrendDirection.Up => Up,
        TrendDirection.Down => Down,
        _ => Line,
    };

    /// <summary>Fill and text colors of a change badge.</summary>
    public (RgbaColor Fill, RgbaColor Text) BadgeFor(TrendDirection direction) => direction switch
    {
        TrendDirection.Up => (BadgeUp, BadgeText),
        TrendDirection.Down => (BadgeDown, BadgeText),
        _ => (BadgeNeutral, BadgeNeutralText),
    };
}
