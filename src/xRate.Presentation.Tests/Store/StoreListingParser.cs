namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Splits a Markdown listing:
/// <list type="bullet">
/// <item>a section starts at a <c>## Name</c> line; what precedes the first one is ignored (free comment);</item>
/// <item>section text: its lines, line endings normalized to <c>\n</c>, trimmed at the start and end;</item>
/// <item>list items: lines starting with <c>- </c> (after spaces), without the dash, trimmed.</item>
/// </list>
/// A <c>###</c> does not open a section. No further Markdown interpretation (bold, links stay as they are).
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

    /// <summary>Reads the file as UTF-8 then <see cref="Parse"/>.</summary>
    public static StoreListing ParseFile(string path) => Parse(File.ReadAllText(path));

    /// <summary>"<c>01-main: text</c>" -> (<c>01-main</c>, <c>text</c>); false without ": " or with an empty part.</summary>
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

    /// <summary>Non-empty lines that are not "- " items (check of the list sections).</summary>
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
