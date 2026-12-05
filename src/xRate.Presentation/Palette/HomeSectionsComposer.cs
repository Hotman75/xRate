namespace xRate.Presentation.Palette;

/// <summary>
/// Sections of the main page home view, applied after <see cref="HomeLinksComposer"/> (whose rows stay unchanged):
/// "Enter Amount..." on top, the favorite pair rows (or the default pair rate, <see cref="HomeFavoritesComposer"/>)
/// under "Favorites", the example queries under "Examples"
/// (Enter puts the query in the search box), then the Favorites link and the page links under "Tools". Pure.
/// </summary>
public static class HomeSectionsComposer
{
    /// <summary>
    /// English example queries (invariant syntax, read by <see cref="PaletteInterpreter"/> in any culture). The home rows
    /// show the queries of the language (<see cref="IPaletteTexts.ExampleQuerySeveralTargets"/>…), these by default.
    /// </summary>
    public static IReadOnlyList<string> ExampleQueries { get; } =
    [
        "250 eur to usd, gbp, jpy",
        "100 usd + 50 eur in gbp",
        "100 usd to eur on 2024-03-01",
    ];

    /// <summary><paramref name="home"/> with its sections and the example rows after the default pair rate.</summary>
    public static IReadOnlyList<PaletteRow> Apply(IReadOnlyList<PaletteRow> home, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(home);
        ArgumentNullException.ThrowIfNull(context);
        IPaletteTexts texts = context.Texts;

        var rows = new List<PaletteRow>(home.Count + ExampleQueries.Count);
        bool examplesAdded = false;
        foreach (PaletteRow row in home)
        {
            switch (row.Kind)
            {
                case PaletteRowKind.Rate:
                    // Every favorite pair row (or the default pair rate); the examples follow the last one.
                    rows.Add(row with { Section = texts.SectionFavorites });
                    break;
                case PaletteRowKind.Hint:
                    rows.Add(row);
                    break;
                default:
                    if (!examplesAdded) AddExamples();
                    rows.Add(row with { Section = texts.SectionTools });
                    break;
            }
        }
        if (!examplesAdded) AddExamples();
        return rows;

        void AddExamples()
        {
            if (examplesAdded) return;
            examplesAdded = true;
            string[] subtitles = [texts.ExampleSeveralTargets, texts.ExampleAddAmounts, texts.ExamplePastDate];
            string[] queries = [texts.ExampleQuerySeveralTargets, texts.ExampleQueryAddAmounts, texts.ExampleQueryPastDate];
            for (int i = 0; i < queries.Length; i++) rows.Add(Example(Or(queries[i], ExampleQueries[i]), subtitles[i], texts));
        }
    }

    /// <summary>Localized query, or the English one when the resource is empty.</summary>
    private static string Or(string localized, string english) => string.IsNullOrWhiteSpace(localized) ? english : localized;

    /// <summary>
    /// Example row: Enter puts <paramref name="query"/> in the search box. No search box suggestion: Enter is enough,
    /// and the host could send the suggested text back as a search while the user only moves through the rows.
    /// </summary>
    private static PaletteRow Example(string query, string subtitle, IPaletteTexts texts) =>
        new(
            PaletteRowKind.Hint,
            query,
            subtitle,
            null,
            new PaletteAction(PaletteActionKind.ReplaceQuery, query, query),
            [],
            [],
            Section: texts.SectionExamples);
}
