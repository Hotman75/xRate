namespace xRate.App.Flags;

/// <summary>How a currency flag is drawn.</summary>
public enum FlagAssetKind
{
    /// <summary>flag-icons 1x1 vector file (Assets/Flags/svg/{flag}.svg).</summary>
    Svg,

    /// <summary>Historical 80×60 PNG (Assets/Flags/{flag}.png), also used by the extension.</summary>
    Png,

    /// <summary>Round token drawn in XAML (metals, cryptos, XDR, unknown codes).</summary>
    Token,
}
