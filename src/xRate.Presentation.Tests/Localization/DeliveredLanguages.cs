namespace xRate.Presentation.Tests.Localization;

/// <summary>
/// Central list of the delivered languages, which drives the parameterized tests.
/// The <c>Strings/&lt;tag&gt;</c> folders missing from this list are not checked.
/// Add a language here when its two Resources.resw (app, extension) are complete.
/// </summary>
internal static class DeliveredLanguages
{
    public const string English = "en-US";

    public static readonly IReadOnlyList<string> All = WithExtra([English, "fr-FR", "de-DE", "es-ES", "pt-BR", "ja-JP", "zh-Hans"]);

    /// <summary>
    /// Languages being translated, added through the <c>XRATE_LOC_EXTRA</c> environment variable
    /// (e.g. <c>de-DE</c>, comma separated) to test a language before adding it here.
    /// </summary>
    private static IReadOnlyList<string> WithExtra(string[] delivered)
    {
        string? extra = Environment.GetEnvironmentVariable("XRATE_LOC_EXTRA");
        if (string.IsNullOrWhiteSpace(extra)) return delivered;
        return delivered
            .Concat(extra.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>Delivered languages other than English (translation checks).</summary>
    public static IEnumerable<string> Translated => All.Where(t => t != English);

    public static TheoryData<string> Data()
    {
        var data = new TheoryData<string>();
        foreach (var tag in All)
        {
            data.Add(tag);
        }

        return data;
    }
}
