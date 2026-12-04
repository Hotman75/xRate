namespace xRate.Presentation.Tests.Localization;

/// <summary>
/// Liste centrale des langues livrées, qui pilote les tests paramétrés.
/// Les dossiers <c>Strings/&lt;tag&gt;</c> absents de cette liste ne sont pas contrôlés.
/// Ajouter une langue ici quand ses deux Resources.resw (app, extension) sont complets.
/// </summary>
internal static class DeliveredLanguages
{
    public const string English = "en-US";

    public static readonly IReadOnlyList<string> All = WithExtra([English, "fr-FR", "de-DE", "es-ES", "pt-BR", "ja-JP", "zh-Hans"]);

    /// <summary>
    /// Langues en cours de traduction ajoutées par la variable d'environnement <c>XRATE_LOC_EXTRA</c>
    /// (ex. <c>de-DE</c>, séparées par des virgules) pour tester une langue avant de l'ajouter ici.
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

    /// <summary>Langues livrées autres que l'anglais (contrôles de traduction).</summary>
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
