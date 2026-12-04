namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Requête locale attendue dans la 1re phrase de la description courte de l'application (ligne éditoriale,
/// PHASE9 §2.1). Comparaison insensible à la casse. Une langue absente n'est pas contrôlée.
/// </summary>
internal static class StoreLocalQueries
{
    private static readonly Dictionary<string, string> App = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en-US"] = "currency converter",
        ["fr-FR"] = "convertisseur de devises",
        ["de-DE"] = "Währungsrechner",
        ["es-ES"] = "conversor de divisas",
        ["pt-BR"] = "conversor de moedas",
        ["ja-JP"] = "通貨換算",
        ["zh-Hans"] = "汇率换算",
    };

    /// <summary>Requête attendue pour la fiche de <paramref name="product"/> en <paramref name="tag"/>, ou null.</summary>
    public static string? For(StoreProduct product, string tag) =>
        product == StoreProduct.App && App.TryGetValue(tag, out var query) ? query : null;

    /// <summary>1re phrase : jusqu'au premier « . », « ! », « ? », « 。 », « ！ », « ？ » (inclus) ou tout le texte.</summary>
    public static string FirstSentence(string text)
    {
        int end = text.IndexOfAny(['.', '!', '?', '。', '！', '？']);
        return end < 0 ? text : text[..(end + 1)];
    }
}
