namespace xRate.Core.Settings;

/// <summary>
/// Rules of the Compare mode of the history chart (PHASE11 §3.4), on currency codes (case ignored):
/// series 1 = selected favorite, series 2 to <see cref="MaxSeries"/> = the compared favorites in their stored order,
/// selected one excluded. The stored list (<see cref="AppPreferences.ComparedFavorites"/>) may keep the selected favorite
/// or more codes than shown: changing the selection then brings them back without losing the user's choice.
/// Pure functions: inputs are never modified.
/// </summary>
public static class ComparisonSelection
{
    /// <summary>Maximum number of series shown in Compare mode (selected favorite included).</summary>
    public const int MaxSeries = 4;

    /// <summary>Number of favorites preselected on the first activation (<see cref="Prefill"/>).</summary>
    public const int PrefillCount = 2;

    /// <summary>
    /// Favorite shown as series 1: <paramref name="selected"/> when it is one of <paramref name="favorites"/>,
    /// else the first favorite (as <see cref="AppPreferences.SelectedFavorite"/> null); null without favorites.
    /// </summary>
    public static string? EffectiveSelection(IReadOnlyList<string> favorites, string? selected)
    {
        ArgumentNullException.ThrowIfNull(favorites);
        string? match = Find(favorites, selected);
        return match ?? (favorites.Count > 0 ? favorites[0] : null);
    }

    /// <summary>
    /// Series shown, in order: the selected favorite, then at most <see cref="MaxSeries"/> - 1 codes of
    /// <paramref name="compared"/> that are favorites, without the selected one or duplicates. Codes are returned as
    /// written in <paramref name="favorites"/>. Empty without favorites.
    /// </summary>
    public static IReadOnlyList<string> Resolve(IReadOnlyList<string> favorites, string? selected, IReadOnlyList<string>? compared)
    {
        ArgumentNullException.ThrowIfNull(favorites);
        string? first = EffectiveSelection(favorites, selected);
        if (first is null) return [];

        var series = new List<string>(MaxSeries) { first };
        if (compared is null) return series;

        foreach (var code in compared)
        {
            if (series.Count == MaxSeries) break;
            string? favorite = Find(favorites, code);
            if (favorite is null || Contains(series, favorite)) continue;
            series.Add(favorite);
        }
        return series;
    }

    /// <summary>True when one more favorite can be compared (fewer than <see cref="MaxSeries"/> series shown).</summary>
    public static bool CanAdd(IReadOnlyList<string> favorites, string? selected, IReadOnlyList<string>? compared) =>
        Resolve(favorites, selected, compared).Count < MaxSeries;

    /// <summary>True when <paramref name="code"/> is shown as a compared series (2 to <see cref="MaxSeries"/>).</summary>
    public static bool IsCompared(IReadOnlyList<string> favorites, string? selected, IReadOnlyList<string>? compared, string? code)
    {
        var series = Resolve(favorites, selected, compared);
        for (int i = 1; i < series.Count; i++)
        {
            if (Same(series[i], code)) return true;
        }
        return false;
    }

    /// <summary>
    /// New stored list after a click on the dot of <paramref name="code"/>: a compared series is removed, another
    /// favorite is appended when <see cref="CanAdd"/>. Unchanged (cleaned copy) for the selected favorite (locked), a
    /// code that is not a favorite, or an addition beyond <see cref="MaxSeries"/>. The result only keeps favorites,
    /// without duplicates, and never holds more than <see cref="MaxSeries"/> codes.
    /// </summary>
    public static List<string> Toggle(IReadOnlyList<string> favorites, string? selected, IReadOnlyList<string>? compared, string code)
    {
        ArgumentNullException.ThrowIfNull(favorites);
        var result = Clean(favorites, compared);

        string? favorite = Find(favorites, code);
        if (favorite is null || Same(favorite, EffectiveSelection(favorites, selected))) return result;

        int index = IndexOf(result, favorite);
        if (index >= 0)
        {
            result.RemoveAt(index);
        }
        else if (CanAdd(favorites, selected, result))
        {
            result.Add(favorite);
        }
        return result;
    }

    /// <summary>
    /// Preselection of the first activation: the <see cref="PrefillCount"/> favorites following the selected one in the
    /// display order, wrapping around to the top of the list; fewer when there are not enough other favorites.
    /// </summary>
    public static List<string> Prefill(IReadOnlyList<string> favorites, string? selected)
    {
        ArgumentNullException.ThrowIfNull(favorites);
        var result = new List<string>(PrefillCount);
        string? first = EffectiveSelection(favorites, selected);
        if (first is null) return result;

        int start = IndexOf(favorites, first);
        for (int step = 1; step < favorites.Count && result.Count < PrefillCount; step++)
        {
            string candidate = favorites[(start + step) % favorites.Count];
            if (!Same(candidate, first) && !Contains(result, candidate)) result.Add(candidate);
        }
        return result;
    }

    /// <summary>Stored codes that are favorites, without duplicates, at most <see cref="MaxSeries"/>, order kept.</summary>
    private static List<string> Clean(IReadOnlyList<string> favorites, IReadOnlyList<string>? compared)
    {
        var result = new List<string>(MaxSeries);
        if (compared is null) return result;
        foreach (var code in compared)
        {
            if (result.Count == MaxSeries) break;
            string? favorite = Find(favorites, code);
            if (favorite is not null && !Contains(result, favorite)) result.Add(favorite);
        }
        return result;
    }

    private static string? Find(IReadOnlyList<string> codes, string? code)
    {
        int index = IndexOf(codes, code);
        return index >= 0 ? codes[index] : null;
    }

    private static int IndexOf(IReadOnlyList<string> codes, string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return -1;
        for (int i = 0; i < codes.Count; i++)
        {
            if (Same(codes[i], code)) return i;
        }
        return -1;
    }

    private static bool Contains(IReadOnlyList<string> codes, string code) => IndexOf(codes, code) >= 0;

    private static bool Same(string? a, string? b) =>
        a is not null && b is not null && string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}
