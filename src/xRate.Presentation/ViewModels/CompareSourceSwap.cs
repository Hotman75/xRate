using xRate.Core.Settings;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Source swap seen from the Compare choice (docs/v2/RETOURS-TESTS.md §1.2): when a favorite F becomes the source, the
/// old source S takes its place in the favorites, and <see cref="FavoritesManager.SetSource"/> replaces F by S in the
/// stored <see cref="AppPreferences.CompareSelection"/>. The list shows the swap at once, the stored values only after
/// the grouped write: this mirrors the replacement in memory so that the curve of S does not disappear meanwhile.
/// Recognized on the candidates alone (the source is not among them): F, chosen and shown as a favorite, is no longer
/// shown, and the favorite now at its place among the favorites (S) was not shown before.
/// Pure function: inputs are never modified.
/// </summary>
internal static class CompareSourceSwap
{
    /// <summary>
    /// <paramref name="chosen"/> with each favorite replaced by the old source that took its place between
    /// <paramref name="previous"/> and <paramref name="displayed"/>; null when no such replacement applies.
    /// </summary>
    public static IReadOnlyList<string>? Substitute(
        IReadOnlyList<CompareCandidate> previous, IReadOnlyList<CompareCandidate> displayed, IReadOnlyList<string> chosen)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(displayed);
        ArgumentNullException.ThrowIfNull(chosen);

        List<string> before = Favorites(previous);
        List<string> now = Favorites(displayed);
        if (before.Count != now.Count) return null;

        List<string>? result = null;
        for (int i = 0; i < chosen.Count; i++)
        {
            string code = chosen[i];
            int place = IndexOf(before, code);
            if (place < 0 || IndexOf(now, code) >= 0) continue;

            string replacement = now[place];
            // The replacement must be new to the list (the old source) and not already chosen.
            if (IndexOfCandidate(previous, replacement) >= 0 || IndexOf(chosen, replacement) >= 0) continue;
            if (result is not null && IndexOf(result, replacement) >= 0) continue;

            result ??= [.. chosen];
            result[i] = replacement;
        }
        return result;
    }

    /// <summary>Codes of the favorites (non-temporary candidates), in list order.</summary>
    private static List<string> Favorites(IReadOnlyList<CompareCandidate> candidates)
    {
        var favorites = new List<string>(candidates.Count);
        foreach (var candidate in candidates)
        {
            if (!candidate.IsTemporary) favorites.Add(candidate.Code);
        }
        return favorites;
    }

    private static int IndexOf(IReadOnlyList<string> codes, string code)
    {
        for (int i = 0; i < codes.Count; i++)
        {
            if (Same(codes[i], code)) return i;
        }
        return -1;
    }

    private static int IndexOfCandidate(IReadOnlyList<CompareCandidate> candidates, string code)
    {
        for (int i = 0; i < candidates.Count; i++)
        {
            if (Same(candidates[i].Code, code)) return i;
        }
        return -1;
    }

    private static bool Same(string? a, string? b) =>
        a is not null && b is not null && string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}
