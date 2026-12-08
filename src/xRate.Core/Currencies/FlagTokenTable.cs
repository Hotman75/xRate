using xRate.Core.Helpers;

namespace xRate.Core.Currencies;

/// <summary>
/// Shared description of the round tokens drawn for assets without a country flag (metals, cryptos, XDR, unknown
/// codes): kind, label and colors. Read by the app (drawn in XAML) and by the extension icon generator
/// (<c>tools/assets/Render-ExtIcons.ps1</c>), so both look the same. Fixed colors, theme independent (like the flags).
/// </summary>
/// <remarks>
/// Metals: radial gradient lit from the top left (gold taken from the design of the "xau" flag), center
/// (<see cref="GradientCenterX"/>, <see cref="GradientCenterY"/>) and radius <see cref="GradientRadius"/> relative to the
/// token size. Cryptos: brand-like flat colors (BTC, ETH), a slate blue for the others.
/// </remarks>
public static class FlagTokenTable
{
    /// <summary>Horizontal center (and origin) of the metal gradient, relative to the token width.</summary>
    public const double GradientCenterX = 0.35;

    /// <summary>Vertical center (and origin) of the metal gradient, relative to the token height.</summary>
    public const double GradientCenterY = 0.3;

    /// <summary>Radius of the metal gradient, relative to the token size.</summary>
    public const double GradientRadius = 0.8;

    /// <summary>Offset of the middle stop (<see cref="FlagTokenStyle.Fill"/>) of the metal gradient.</summary>
    public const double GradientMidOffset = 0.45;

    private static readonly Lazy<Dictionary<string, CurrencyKind>> s_kinds = new(BuildKinds);

    /// <summary>Kind of token of <paramref name="code"/> (case-insensitive); <see cref="CurrencyTokenKind.Neutral"/> for unknown codes.</summary>
    public static CurrencyTokenKind GetKind(string? code)
    {
        string key = Normalize(code);
        return key switch
        {
            "XAU" => CurrencyTokenKind.Gold,
            "XAG" => CurrencyTokenKind.Silver,
            "XPT" => CurrencyTokenKind.Platinum,
            "XPD" => CurrencyTokenKind.Palladium,
            "BTC" => CurrencyTokenKind.Bitcoin,
            "ETH" => CurrencyTokenKind.Ether,
            _ => s_kinds.Value.TryGetValue(key, out var kind) && kind == CurrencyKind.Crypto
                ? CurrencyTokenKind.Crypto
                : CurrencyTokenKind.Neutral,
        };
    }

    /// <summary>Short label drawn on the token ("Au", "₿", "SOL"): a symbol, otherwise the first 3 letters of the code in uppercase.</summary>
    public static string GetLabel(string? code)
    {
        string key = Normalize(code);
        return key switch
        {
            "XAU" => "Au",
            "XAG" => "Ag",
            "XPT" => "Pt",
            "XPD" => "Pd",
            "BTC" => "₿",
            "ETH" => "Ξ",
            "USDT" => "₮",
            _ => key.Length > 3 ? key[..3] : key,
        };
    }

    /// <summary>Colors of a token kind.</summary>
    public static FlagTokenStyle GetStyle(CurrencyTokenKind kind) => kind switch
    {
        CurrencyTokenKind.Gold => Metal(0xFFF1B8, 0xF2C14E, 0xB9831A, 0x6B4508),
        CurrencyTokenKind.Silver => Metal(0xF7F8FA, 0xCDD2D9, 0x8E959F, 0x3D434B),
        CurrencyTokenKind.Platinum => Metal(0xF1F4F6, 0xBAC5CD, 0x74828D, 0x2E3A44),
        CurrencyTokenKind.Palladium => Metal(0xF2EEE8, 0xC9BFB1, 0x8A7F70, 0x433A2E),
        CurrencyTokenKind.Bitcoin => Flat(0xF7931A),
        CurrencyTokenKind.Ether => Flat(0x627EEA),
        CurrencyTokenKind.Crypto => Flat(0x3F4C6B),
        _ => Flat(0x8A8F98),
    };

    /// <summary>Font size of a label relative to the token diameter: 0.5 for one character, 0.4 for two, 0.3 beyond.</summary>
    public static double LabelScale(int labelLength) => labelLength switch
    {
        <= 1 => 0.5,
        2 => 0.4,
        _ => 0.3,
    };

    private static FlagTokenStyle Metal(uint light, uint mid, uint dark, uint label) =>
        new(mid, light, dark, label, IsGradient: true);

    private static FlagTokenStyle Flat(uint rgb) => new(rgb, rgb, rgb, 0xFFFFFF, IsGradient: false);

    private static string Normalize(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    private static Dictionary<string, CurrencyKind> BuildKinds()
    {
        var kinds = new Dictionary<string, CurrencyKind>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in CurrencyMapper.SupportedCurrencies)
            kinds[item.IsoCode] = item.Kind;
        return kinds;
    }
}
