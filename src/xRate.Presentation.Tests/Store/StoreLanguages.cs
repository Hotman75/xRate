namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Fiches et captures Store livrées, qui pilotent les contrôles de complétude (comme
/// <see cref="Localization.DeliveredLanguages"/>). Vides au départ : ajouter une langue quand sa fiche (ou sa série
/// de captures) est terminée. Les fichiers présents mais non déclarés ici ne subissent que les contrôles de format.
/// </summary>
internal static class StoreLanguages
{
    /// <summary>Variable d'environnement : fiches en cours à contrôler (ex. <c>app/fr-FR,ext/en-US</c>).</summary>
    public const string ListingsExtraVariable = "XRATE_STORE_EXTRA";

    /// <summary>Variable d'environnement : séries de captures en cours à contrôler (même format).</summary>
    public const string ScreenshotsExtraVariable = "XRATE_STORE_SHOTS_EXTRA";

    /// <summary>Les 7 étiquettes prévues (PHASE9 §2.1), seules admises comme noms de fichiers et de dossiers.</summary>
    public static readonly IReadOnlyList<string> Planned = ["en-US", "fr-FR", "de-DE", "es-ES", "pt-BR", "ja-JP", "zh-Hans"];

    private static readonly IReadOnlyList<string> AppListings = Planned;
    private static readonly IReadOnlyList<string> ExtListings = Planned;
    private static readonly IReadOnlyList<string> AppScreenshots = Planned; // 7 séries dans docs/store/screenshots/app/<tag>/
    private static readonly IReadOnlyList<string> ExtScreenshots = []; // captures de l'extension : à faire à la main

    /// <summary>Fiches livrées d'un produit (+ <see cref="ListingsExtraVariable"/>).</summary>
    public static IReadOnlyList<string> Listings(StoreProduct product) =>
        WithExtra(product == StoreProduct.App ? AppListings : ExtListings, product, ListingsExtraVariable);

    /// <summary>Séries de captures livrées d'un produit (+ <see cref="ScreenshotsExtraVariable"/>).</summary>
    public static IReadOnlyList<string> Screenshots(StoreProduct product) =>
        WithExtra(product == StoreProduct.App ? AppScreenshots : ExtScreenshots, product, ScreenshotsExtraVariable);

    /// <summary>Couples (produit, langue) des fiches livrées.</summary>
    public static IEnumerable<(StoreProduct Product, string Tag)> AllListings() =>
        StoreProducts.All.SelectMany(p => Listings(p).Select(t => (p, t)));

    /// <summary>Couples (produit, langue) des séries de captures livrées.</summary>
    public static IEnumerable<(StoreProduct Product, string Tag)> AllScreenshots() =>
        StoreProducts.All.SelectMany(p => Screenshots(p).Select(t => (p, t)));

    /// <summary>Ajoute les entrées <c>produit/étiquette</c> de la variable qui concernent <paramref name="product"/>.</summary>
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
