namespace xRate.Presentation.Tests.Localization;

/// <summary>
/// Liste centrale des langues livrées, qui pilote les tests paramétrés.
/// Les dossiers <c>Strings/&lt;tag&gt;</c> absents de cette liste (ex. fr-FR de l'app, encore partiel) ne sont pas contrôlés.
/// Ajouter une langue ici quand ses deux Resources.resw (app, extension) sont complets.
/// </summary>
internal static class DeliveredLanguages
{
    public const string English = "en-US";

    public static readonly IReadOnlyList<string> All = [English];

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
