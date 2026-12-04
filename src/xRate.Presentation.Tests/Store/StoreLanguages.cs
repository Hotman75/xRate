namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Delivered Store listings and screenshots, which drive the completeness checks (like
/// <see cref="Localization.DeliveredLanguages"/>). Empty at first: add a language when its listing (or its screenshot
/// series) is finished. Files present but not declared here only undergo the format checks.
/// </summary>
internal static class StoreLanguages
{
    /// <summary>Environment variable: listings in progress to check (e.g. <c>app/fr-FR,ext/en-US</c>).</summary>
    public const string ListingsExtraVariable = "XRATE_STORE_EXTRA";

    /// <summary>Environment variable: screenshot series in progress to check (same format).</summary>
    public const string ScreenshotsExtraVariable = "XRATE_STORE_SHOTS_EXTRA";

    /// <summary>The 7 planned tags, the only ones accepted as file and folder names.</summary>
    public static readonly IReadOnlyList<string> Planned = ["en-US", "fr-FR", "de-DE", "es-ES", "pt-BR", "ja-JP", "zh-Hans"];

    private static readonly IReadOnlyList<string> AppListings = Planned;
    private static readonly IReadOnlyList<string> ExtListings = Planned;
    private static readonly IReadOnlyList<string> AppScreenshots = Planned; // 7 series in screenshots/app/<tag>/
    private static readonly IReadOnlyList<string> ExtScreenshots = ["en-US", "fr-FR"]; // captured by hand (Windows in that language)

    /// <summary>Delivered listings of a product (+ <see cref="ListingsExtraVariable"/>).</summary>
    public static IReadOnlyList<string> Listings(StoreProduct product) =>
        WithExtra(product == StoreProduct.App ? AppListings : ExtListings, product, ListingsExtraVariable);

    /// <summary>Delivered screenshot series of a product (+ <see cref="ScreenshotsExtraVariable"/>).</summary>
    public static IReadOnlyList<string> Screenshots(StoreProduct product) =>
        WithExtra(product == StoreProduct.App ? AppScreenshots : ExtScreenshots, product, ScreenshotsExtraVariable);

    /// <summary>(Product, language) pairs of the delivered listings.</summary>
    public static IEnumerable<(StoreProduct Product, string Tag)> AllListings() =>
        StoreProducts.All.SelectMany(p => Listings(p).Select(t => (p, t)));

    /// <summary>(Product, language) pairs of the delivered screenshot series.</summary>
    public static IEnumerable<(StoreProduct Product, string Tag)> AllScreenshots() =>
        StoreProducts.All.SelectMany(p => Screenshots(p).Select(t => (p, t)));

    /// <summary>Adds the <c>product/tag</c> entries of the variable that concern <paramref name="product"/>.</summary>
    internal static IReadOnlyList<string> WithExtra(IReadOnlyList<string> delivered, StoreProduct product, string variable) =>
        Merge(delivered, product, Environment.GetEnvironmentVariable(variable));

    internal static IReadOnlyList<string> Merge(IReadOnlyList<string> delivered, StoreProduct product, string? extra)
    {
        if (string.IsNullOrWhiteSpace(extra)) return delivered;
        string prefix = product.Folder() + "/";
        var added = extra
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(e => e.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(e => e[prefix.Length..]);
        return delivered.Concat(added).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
