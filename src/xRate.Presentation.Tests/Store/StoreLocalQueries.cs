namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Local query expected in the 1st sentence of the app's short description (editorial line).
/// Case-insensitive comparison. A missing language is not checked.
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

    /// <summary>Query expected for the listing of <paramref name="product"/> in <paramref name="tag"/>, or null.</summary>
    public static string? For(StoreProduct product, string tag) =>
        product == StoreProduct.App && App.TryGetValue(tag, out var query) ? query : null;

    /// <summary>1st sentence: up to the first ".", "!", "?", full-width equivalents (inclusive) or the whole text.</summary>
    public static string FirstSentence(string text)
    {
        int end = text.IndexOfAny(['.', '!', '?', '。', '！', '？']);
        return end < 0 ? text : text[..(end + 1)];
    }
}
