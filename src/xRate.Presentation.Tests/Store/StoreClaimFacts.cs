namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Measures quoted in CLAIMS.md, rechecked against the code by <see cref="StoreClaimsTests"/>:
/// if the code changes, the test fails and CLAIMS.md (then the listings) must follow.
/// </summary>
internal static class StoreClaimFacts
{
    /// <summary>Currencies (fiat) of the built-in list (<c>CurrencyMapper.SupportedCurrencies</c>, offline fallback).</summary>
    public const int BuiltInFiat = 157;

    /// <summary>Precious metals of the built-in list (XAU, XAG, XPT, XPD).</summary>
    public const int BuiltInMetals = 4;

    /// <summary>Cryptocurrencies of the built-in list.</summary>
    public const int BuiltInCryptos = 35;

    /// <summary>Publishable floor for currencies: "more than 150" (157 built in, 161 in the API on 2026-11-30).</summary>
    public const int PublishedFiatFloor = 150;

    /// <summary>Publishable floor, all kinds together: "nearly 200" / "more than 190" (196 built in, 200 in the API).</summary>
    public const int PublishedTotalFloor = 190;

    /// <summary>MinVersion of the two manifests (Windows 10 2004).</summary>
    public const string MinVersion = "10.0.19041.0";

    /// <summary>Platforms of the two shipped projects.</summary>
    public static readonly IReadOnlyList<string> Platforms = ["x64", "ARM64"];

    /// <summary>Bundle packages (<c>AppxBundlePlatforms</c>) of the two projects.</summary>
    public const string BundlePlatforms = "x64|arm64";

    /// <summary>Command Palette: at most this many targets in one query ("100 usd to eur, gbp, jpy"; <c>ConversionQuery.MaxTargets</c>).</summary>
    public const int MaxTargets = 5;

    /// <summary>Command Palette: at most this many favorites in the Dock band ("your first 5 favorites"; <c>DockTicker.MaxEntries</c>).</summary>
    public const int DockMaxEntries = 5;
}
