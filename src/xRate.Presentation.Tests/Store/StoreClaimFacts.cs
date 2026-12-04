namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Mesures citées dans docs/store/CLAIMS.md (lot 0), revérifiées sur le code par <see cref="StoreClaimsTests"/> :
/// si le code change, le test échoue et CLAIMS.md (puis les fiches) doivent suivre.
/// </summary>
internal static class StoreClaimFacts
{
    /// <summary>Monnaies (fiat) de la liste intégrée (<c>CurrencyMapper.SupportedCurrencies</c>, repli hors ligne).</summary>
    public const int BuiltInFiat = 157;

    /// <summary>Métaux précieux de la liste intégrée (XAU, XAG, XPT, XPD).</summary>
    public const int BuiltInMetals = 4;

    /// <summary>Cryptomonnaies de la liste intégrée.</summary>
    public const int BuiltInCryptos = 35;

    /// <summary>Plancher publiable pour les monnaies : « plus de 150 » (157 intégrées, 161 dans l'API au 30/11/2026).</summary>
    public const int PublishedFiatFloor = 150;

    /// <summary>Plancher publiable, tout confondu : « près de 200 » / « plus de 190 » (196 intégrées, 200 dans l'API).</summary>
    public const int PublishedTotalFloor = 190;

    /// <summary>MinVersion des deux manifestes (Windows 10 2004).</summary>
    public const string MinVersion = "10.0.19041.0";

    /// <summary>Plateformes des deux projets livrés.</summary>
    public static readonly IReadOnlyList<string> Platforms = ["x64", "ARM64"];

    /// <summary>Paquets du bundle (<c>AppxBundlePlatforms</c>) des deux projets.</summary>
    public const string BundlePlatforms = "x64|arm64";
}
