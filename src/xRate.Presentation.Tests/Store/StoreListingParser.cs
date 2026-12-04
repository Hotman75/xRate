namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Découpe une fiche Markdown (docs/store/README.md) :
/// <list type="bullet">
/// <item>une section commence à une ligne <c>## Nom</c> ; ce qui précède la première est ignoré (commentaire libre) ;</item>
/// <item>texte de la section : ses lignes, fins de ligne normalisées en <c>\n</c>, rogné au début et à la fin ;</item>
/// <item>éléments de liste : lignes commençant par <c>- </c> (après espaces), sans le tiret, rognés.</item>
/// </list>
/// Un <c>###</c> n'ouvre pas de section. Aucune interprétation Markdown de plus (gras, liens restent tels quels).
/// </summary>
internal static class StoreListingParser
{
    private const string SectionPrefix = "## ";
    private const string ItemPrefix = "- ";

    public static StoreListing Parse(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        string[] lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');

        var sections = new List<StoreListingSection>();
        string? name = null;
        var body = new List<string>();

        foreach (string line in lines)
        {
            if (line.StartsWith(SectionPrefix, StringComparison.Ordinal))
            {
                if (name is not null) sections.Add(Build(name, body));
                name = line[SectionPrefix.Length..].Trim();
                body.Clear();
                continue;
            }

            if (name is not null) body.Add(line);
        }

        if (name is not null) sections.Add(Build(name, body));
        return new StoreListing(sections);
    }

    /// <summary>Lit le fichier en UTF-8 puis <see cref="Parse"/>.</summary>
    public static StoreListing ParseFile(string path) => Parse(File.ReadAllText(path));

    /// <summary>« <c>01-main: texte</c> » → (<c>01-main</c>, <c>texte</c>) ; false sans « : » ou avec une partie vide.</summary>
    public static bool TryParseCaption(string item, out StoreCaption caption)
    {
        caption = null!;
        int colon = item.IndexOf(':', StringComparison.Ordinal);
        if (colon <= 0) return false;
        string scene = item[..colon].Trim();
        string text = item[(colon + 1)..].Trim();
        if (scene.Length == 0 || text.Length == 0) return false;
        caption = new StoreCaption(scene, text);
        return true;
    }

    /// <summary>Lignes non vides qui ne sont pas des éléments « - » (contrôle des sections en liste).</summary>
    public static IReadOnlyList<string> NonItemLines(StoreListingSection section) =>
        section.Text.Split('\n')
            .Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith(ItemPrefix, StringComparison.Ordinal))
            .ToList();

    private static StoreListingSection Build(string name, List<string> body)
    {
        string text = string.Join('\n', body).Trim();
        var items = body
            .Select(l => l.TrimStart())
            .Where(l => l.StartsWith(ItemPrefix, StringComparison.Ordinal))
            .Select(l => l[ItemPrefix.Length..].Trim())
            .ToList();
        return new StoreListingSection(name, text, items);
    }
}
