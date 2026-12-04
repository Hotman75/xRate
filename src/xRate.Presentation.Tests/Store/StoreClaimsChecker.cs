namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Promesses interdites dans le texte d'une fiche (toutes sections) : termes de <see cref="StoreForbiddenTerms"/>
/// pour la langue ; widget cité sans « Windows 11 ». Renvoie la liste des problèmes.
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
            problems.Add($"widget cité sans « {StoreForbiddenTerms.WidgetRequirement} » (le panneau Widgets n'existe pas sous Windows 10)");
        }

        return problems;
    }
}
