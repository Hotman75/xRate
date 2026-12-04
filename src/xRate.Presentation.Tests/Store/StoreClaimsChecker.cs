namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Forbidden claims in the text of a listing (all sections): terms of <see cref="StoreForbiddenTerms"/>
/// for the language; widget mentioned without "Windows 11". Returns the list of problems.
/// </summary>
internal static class StoreClaimsChecker
{
    public static IReadOnlyList<string> Check(StoreListing listing, string tag)
    {
        var problems = new List<string>();

        foreach (var section in listing.Sections)
        {
            foreach (var term in StoreForbiddenTerms.For(tag))
            {
                if (term.Matches(section.Text, out string found))
                {
                    problems.Add($"« {section.Name} » : « {found} » ({term.Reason})");
                }
            }
        }

        string all = string.Join('\n', listing.Sections.Select(s => s.Text));
        bool mentionsWidget = StoreForbiddenTerms.WidgetWords.Any(w => all.Contains(w, StringComparison.OrdinalIgnoreCase));
        if (mentionsWidget && !all.Contains(StoreForbiddenTerms.WidgetRequirement, StringComparison.OrdinalIgnoreCase))
        {
            problems.Add($"widget mentioned without « {StoreForbiddenTerms.WidgetRequirement} » (the Widgets panel does not exist on Windows 10)");
        }

        return problems;
    }
}
