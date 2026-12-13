using static xRate.Presentation.Tests.Store.StoreListingLimits;
using static xRate.Presentation.Tests.Store.StoreListingSections;

namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Form checks of a listing: fixed sections in order, no duplicate or empty one; title = reserved
/// name; limits of <see cref="StoreListingLimits"/>; keywords; captions; local query. Returns the list of
/// problems (empty = valid listing). Forbidden claims are checked separately (<see cref="StoreClaimsChecker"/>).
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
            problems.Add($"section « {section.Name} » empty");
        }

        foreach (var section in listing.Sections.Where(s => Lists.Contains(s.Name)))
        {
            foreach (string line in StoreListingParser.NonItemLines(section))
            {
                problems.Add($"« {section.Name} » : line outside list « {line} »");
            }
        }

        CheckTitle(listing, product, tag, problems);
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

    private static void CheckTitle(StoreListing listing, StoreProduct product, string tag, List<string> problems)
    {
        string? title = listing.Section(Title)?.Text;
        if (title is not null && !string.Equals(title, product.ReservedName(tag), StringComparison.Ordinal))
        {
            problems.Add($"title « {title} » instead of the reserved name « {product.ReservedName(tag)} »");
        }
    }

    private static void CheckLength(StoreListingSection? section, int max, List<string> problems)
    {
        if (section is not null && section.Text.Length > max)
        {
            problems.Add($"« {section.Name} » : {section.Text.Length} characters (max {max})");
        }
    }

    private static void CheckFeatures(StoreListingSection? section, List<string> problems)
    {
        if (section is null) return;
        if (section.Items.Count > FeatureCountMax)
        {
            problems.Add($"{section.Items.Count} features (max {FeatureCountMax})");
        }

        foreach (string item in section.Items.Where(i => i.Length > FeatureLengthMax))
        {
            problems.Add($"feature of {item.Length} characters (max {FeatureLengthMax}) : « {item} »");
        }

        foreach (var duplicate in section.Items.GroupBy(i => i, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            problems.Add($"duplicate feature : « {duplicate.Key} »");
        }
    }

    private static void CheckKeywords(StoreListingSection? section, List<string> problems)
    {
        if (section is null) return;
        if (section.Items.Count > KeywordCountMax)
        {
            problems.Add($"{section.Items.Count} keywords (max {KeywordCountMax})");
        }

        foreach (string item in section.Items.Where(i => i.Length > KeywordLengthMax))
        {
            problems.Add($"keyword of {item.Length} characters (max {KeywordLengthMax}) : « {item} »");
        }

        foreach (var duplicate in section.Items.GroupBy(i => i, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            problems.Add($"duplicate keyword : « {duplicate.Key} »");
        }

        int words = section.Items
            .SelectMany(i => i.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        if (words > KeywordDistinctWordsMax)
        {
            problems.Add($"{words} distinct words in the keywords (max {KeywordDistinctWordsMax})");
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
                problems.Add($"malformed caption (expected « NN-scene: text ») : « {item} »");
                continue;
            }

            if (!known.Contains(caption.SceneFile)) problems.Add($"caption for an unknown scene : « {caption.SceneFile} »");
            if (!seen.Add(caption.SceneFile)) problems.Add($"duplicate caption : « {caption.SceneFile} »");
            if (caption.Text.Length > CaptionProjectMax)
            {
                problems.Add($"caption {caption.SceneFile}: {caption.Text.Length} characters (max {CaptionProjectMax})");
            }
        }

        if (section.Items.Count > ScreenshotCountMax)
        {
            problems.Add($"{section.Items.Count} captions (max {ScreenshotCountMax})");
        }
    }

    private static void CheckLocalQuery(StoreListingSection? section, StoreProduct product, string tag, List<string> problems)
    {
        if (section is null || StoreLocalQueries.For(product, tag) is not { } query) return;
        string first = StoreLocalQueries.FirstSentence(section.Text);
        if (!first.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            problems.Add($"1st sentence of the short description lacks « {query} » : « {first} »");
        }
    }
}
