using static xRate.Presentation.Tests.Store.StoreListingLimits;
using static xRate.Presentation.Tests.Store.StoreListingSections;

namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Contrôles de forme d'une fiche (PHASE9 §2.1, §6) : sections fixes dans l'ordre, sans doublon ni vide ; titre = nom
/// réservé ; limites de <see cref="StoreListingLimits"/> ; mots-clés ; légendes ; requête locale. Renvoie la liste des
/// problèmes (vide = fiche valide). Les promesses interdites sont contrôlées à part (<see cref="StoreClaimsChecker"/>).
/// </summary>
internal static class StoreListingValidator
{
    public static IReadOnlyList<string> Validate(StoreListing listing, StoreProduct product, string tag)
    {
        var problems = new List<string>();

        var names = listing.Sections.Select(s => s.Name).ToList();
        if (!names.SequenceEqual(Ordered))
        {
            problems.Add($"sections [{string.Join(" | ", names)}] au lieu de [{string.Join(" | ", Ordered)}]");
        }

        foreach (var section in listing.Sections.Where(s => s.Text.Length == 0))
        {
            problems.Add($"section « {section.Name} » vide");
        }

        foreach (var section in listing.Sections.Where(s => Lists.Contains(s.Name)))
        {
            foreach (string line in StoreListingParser.NonItemLines(section))
            {
                problems.Add($"« {section.Name} » : ligne hors liste « {line} »");
            }
        }

        CheckTitle(listing, product, problems);
        CheckLength(listing.Section(ShortDescription), ShortDescriptionProjectMax, problems);
        CheckLength(listing.Section(Description), DescriptionMax, problems);
        CheckLength(listing.Section(WhatsNew), WhatsNewMax, problems);
        CheckLength(listing.Section(Copyright), CopyrightMax, problems);
        CheckFeatures(listing.Section(Features), problems);
        CheckKeywords(listing.Section(Keywords), problems);
        CheckCaptions(listing.Section(ScreenshotCaptions), product, problems);
        CheckLocalQuery(listing.Section(ShortDescription), product, tag, problems);

        return problems;
    }

    private static void CheckTitle(StoreListing listing, StoreProduct product, List<string> problems)
    {
        string? title = listing.Section(Title)?.Text;
        if (title is not null && !string.Equals(title, product.ReservedName(), StringComparison.Ordinal))
        {
            problems.Add($"titre « {title} » au lieu du nom réservé « {product.ReservedName()} »");
        }
    }

    private static void CheckLength(StoreListingSection? section, int max, List<string> problems)
    {
        if (section is not null && section.Text.Length > max)
        {
            problems.Add($"« {section.Name} » : {section.Text.Length} caractères (max {max})");
        }
    }

    private static void CheckFeatures(StoreListingSection? section, List<string> problems)
    {
        if (section is null) return;
        if (section.Items.Count > FeatureCountMax)
        {
            problems.Add($"{section.Items.Count} fonctionnalités (max {FeatureCountMax})");
        }

        foreach (string item in section.Items.Where(i => i.Length > FeatureLengthMax))
        {
            problems.Add($"fonctionnalité de {item.Length} caractères (max {FeatureLengthMax}) : « {item} »");
        }

        foreach (var duplicate in section.Items.GroupBy(i => i, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            problems.Add($"fonctionnalité en double : « {duplicate.Key} »");
        }
    }

    private static void CheckKeywords(StoreListingSection? section, List<string> problems)
    {
        if (section is null) return;
        if (section.Items.Count > KeywordCountMax)
        {
            problems.Add($"{section.Items.Count} mots-clés (max {KeywordCountMax})");
        }

        foreach (string item in section.Items.Where(i => i.Length > KeywordLengthMax))
        {
            problems.Add($"mot-clé de {item.Length} caractères (max {KeywordLengthMax}) : « {item} »");
        }

        foreach (var duplicate in section.Items.GroupBy(i => i, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            problems.Add($"mot-clé en double : « {duplicate.Key} »");
        }

        int words = section.Items
            .SelectMany(i => i.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        if (words > KeywordDistinctWordsMax)
        {
            problems.Add($"{words} mots distincts dans les mots-clés (max {KeywordDistinctWordsMax})");
        }
    }

    private static void CheckCaptions(StoreListingSection? section, StoreProduct product, List<string> problems)
    {
        if (section is null) return;
        var known = StoreScenes.Of(product).Select(s => s.FileStem).ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (string item in section.Items)
        {
            if (!StoreListingParser.TryParseCaption(item, out var caption))
            {
                problems.Add($"légende mal formée (attendu « NN-scene: texte ») : « {item} »");
                continue;
            }

            if (!known.Contains(caption.SceneFile)) problems.Add($"légende d'une scène inconnue : « {caption.SceneFile} »");
            if (!seen.Add(caption.SceneFile)) problems.Add($"légende en double : « {caption.SceneFile} »");
            if (caption.Text.Length > CaptionProjectMax)
            {
                problems.Add($"légende {caption.SceneFile} : {caption.Text.Length} caractères (max {CaptionProjectMax})");
            }
        }

        if (section.Items.Count > ScreenshotCountMax)
        {
            problems.Add($"{section.Items.Count} légendes (max {ScreenshotCountMax})");
        }
    }

    private static void CheckLocalQuery(StoreListingSection? section, StoreProduct product, string tag, List<string> problems)
    {
        if (section is null || StoreLocalQueries.For(product, tag) is not { } query) return;
        string first = StoreLocalQueries.FirstSentence(section.Text);
        if (!first.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            problems.Add($"1re phrase de la description courte sans « {query} » : « {first} »");
        }
    }
}
