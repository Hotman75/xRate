namespace xRate.Presentation.Tests.Store;

/// <summary>The two Store products (same products, identity unchanged).</summary>
internal enum StoreProduct
{
    /// <summary>Application WinUI 3 (<c>OthmanAMOR.55979B0A02F44</c>).</summary>
    App,

    /// <summary>Extension Command Palette (<c>OthmanAMOR.xRate-CommandPaletteExtension</c>).</summary>
    Ext,
}

/// <summary>Fixed data of each product: folder under <c>store</c>, name reserved in Partner Center.</summary>
internal static class StoreProducts
{
    public static readonly IReadOnlyList<StoreProduct> All = [StoreProduct.App, StoreProduct.Ext];

    /// <summary>Product folder in <c>listings</c> and <c>screenshots</c>.</summary>
    public static string Folder(this StoreProduct product) => product switch
    {
        StoreProduct.App => "app",
        StoreProduct.Ext => "ext",
        _ => throw new ArgumentOutOfRangeException(nameof(product)),
    };

    /// <summary>Name reserved on 2026-11-30: the "Title" section must equal it exactly.</summary>
    public static string ReservedName(this StoreProduct product) => product switch
    {
        StoreProduct.App => "xRate: Currency Converter",
        StoreProduct.Ext => "xRate: Currency Converter for Command Palette",
        _ => throw new ArgumentOutOfRangeException(nameof(product)),
    };

    /// <summary>
    /// Localized names reserved on 2026-12-13, one per listing language and product. Languages missing
    /// here (en-US) use <see cref="ReservedName(StoreProduct)"/>.
    /// </summary>
    private static readonly Dictionary<string, string> LocalizedAppNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["fr-FR"] = "xRate : Convertisseur de devises",
        ["de-DE"] = "xRate: W\u00e4hrungsrechner",
        ["es-ES"] = "xRate: Conversor de divisas",
        ["pt-BR"] = "xRate: Conversor de moedas",
        ["ja-JP"] = "xRate: \u901a\u8ca8\u63db\u7b97",
        ["zh-Hans"] = "xRate: \u6c47\u7387\u6362\u7b97",
    };

    private static readonly Dictionary<string, string> LocalizedExtensionNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["fr-FR"] = "xRate : Convertisseur de devises pour la Palette de commandes",
        ["de-DE"] = "xRate: W\u00e4hrungsrechner f\u00fcr die Befehlspalette",
        ["es-ES"] = "xRate: Conversor de divisas para la Paleta de comandos",
        ["pt-BR"] = "xRate: Conversor de moedas para a Paleta de Comandos",
        ["ja-JP"] = "xRate: \u30b3\u30de\u30f3\u30c9 \u30d1\u30ec\u30c3\u30c8\u7528\u901a\u8ca8\u63db\u7b97",
        ["zh-Hans"] = "xRate: \u547d\u4ee4\u9762\u677f\u6c47\u7387\u6362\u7b97",
    };

    /// <summary>Reserved name expected as the "Title" of the listing in language <paramref name="tag"/>.</summary>
    public static string ReservedName(this StoreProduct product, string tag) =>
        (product == StoreProduct.App ? LocalizedAppNames : LocalizedExtensionNames).TryGetValue(tag, out string? name)
            ? name
            : product.ReservedName();
}
