namespace xRate.Core.Settings;

/// <summary>
/// Rules of the Compare mode of the history chart (docs/v2/RETOURS-TESTS.md §1.2), on currency codes (case ignored).
/// <list type="bullet">
/// <item><b>Wanted</b>: a favorite is wanted when there is no explicit choice (<see cref="ComparisonChoice.Favorites"/>
/// null) or when the choice holds it; a temporary currency is wanted unless it was turned off
/// (<see cref="ComparisonChoice.TemporariesOff"/>).</item>
/// <item><b>Active</b>: the first <see cref="MaxSeries"/> wanted currencies, in list order. When no wanted currency is
/// shown, the first <see cref="MaxSeries"/> shown.</item>
/// <item><b>Toggle</b> of a favorite: the explicit choice becomes the active favorites, plus or minus that code (the
/// favorites that overflowed leave). Toggle of a temporary currency: only <see cref="ComparisonChoice.TemporariesOff"/>
/// changes. Refused: turning off the last active curve, turning on a fifth one.</item>
/// </list>
/// Pure functions: inputs are never modified.
/// </summary>
public static class ComparisonSelection
{
    /// <summary>Maximum number of curves shown at once in Compare mode.</summary>
    public const int MaxSeries = 4;

    /// <summary>True when <paramref name="candidate"/> is wanted by <paramref name="choice"/> (see the class rules).</summary>
    public static bool IsWanted(CompareCandidate candidate, ComparisonChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        return candidate.IsTemporary
            ? !choice.IsTemporaryOff(candidate.Code)
            : choice.Favorites is null || choice.HasFavorite(candidate.Code);
    }

    /// <summary>
    /// Active curves, in list order: the first <see cref="MaxSeries"/> wanted currencies of <paramref name="displayed"/>,
    /// or its first <see cref="MaxSeries"/> currencies when none is wanted. Codes as written in
    /// <paramref name="displayed"/>; duplicates and blank codes ignored. Empty when nothing is shown.
    /// </summary>
    public static IReadOnlyList<string> Resolve(IReadOnlyList<CompareCandidate> displayed, ComparisonChoice choice)
    {
        ArgumentNullException.ThrowIfNull(displayed);
        ArgumentNullException.ThrowIfNull(choice);

        var active = new List<string>(MaxSeries);
        foreach (var candidate in displayed)
        {
            if (active.Count == MaxSeries) break;
            if (IsUsable(candidate, active) && IsWanted(candidate, choice)) active.Add(candidate.Code);
        }
        if (active.Count > 0) return active;

        foreach (var candidate in displayed)
        {
            if (active.Count == MaxSeries) break;
            if (IsUsable(candidate, active)) active.Add(candidate.Code);
        }
        return active;
    }

    /// <summary>True when no shown currency is wanted: the first <see cref="MaxSeries"/> shown are active by default.</summary>
    public static bool IsFallback(IReadOnlyList<CompareCandidate> displayed, ComparisonChoice choice)
    {
        ArgumentNullException.ThrowIfNull(displayed);
        ArgumentNullException.ThrowIfNull(choice);
        foreach (var candidate in displayed)
        {
            if (!string.IsNullOrWhiteSpace(candidate.Code) && IsWanted(candidate, choice)) return false;
        }
        return true;
    }

    /// <summary>
    /// Choice after a click on the chip of <paramref name="code"/>; null when refused: code not shown, last active curve
    /// turned off, or a fifth curve turned on. In the default state (<see cref="IsFallback"/>), the curves still active
    /// are written into the choice, so that the click is always visible.
    /// </summary>
    public static ComparisonChoice? Toggle(IReadOnlyList<CompareCandidate> displayed, ComparisonChoice choice, string? code)
    {
        ArgumentNullException.ThrowIfNull(displayed);
        ArgumentNullException.ThrowIfNull(choice);

        int index = IndexOf(displayed, code);
        if (index < 0) return null;
        CompareCandidate candidate = displayed[index];

        IReadOnlyList<string> active = Resolve(displayed, choice);
        bool isActive = ContainsCode(active, candidate.Code);
        if (isActive && active.Count <= 1) return null;
        if (!isActive && active.Count >= MaxSeries) return null;

        var target = new List<string>(active);
        if (isActive) RemoveCode(target, candidate.Code);
        else target.Add(candidate.Code);

        bool fallback = IsFallback(displayed, choice);
        var off = new List<string>(choice.TemporariesOff);
        IReadOnlyList<string>? favorites = choice.Favorites;

        if (candidate.IsTemporary)
        {
            if (isActive) AddCode(off, candidate.Code);
            else RemoveCode(off, candidate.Code);
        }

        if (!candidate.IsTemporary || fallback) favorites = FavoritesIn(displayed, target);
        if (fallback)
        {
            // Default state: the temporary currencies still active become wanted (otherwise they would leave).
            foreach (var shown in displayed)
            {
                if (shown.IsTemporary && ContainsCode(target, shown.Code)) RemoveCode(off, shown.Code);
            }
        }
        return new ComparisonChoice(favorites, off);
    }

    /// <summary>
    /// Choice after the list changed from <paramref name="previous"/> to <paramref name="displayed"/>: a temporary
    /// currency that was active and became a favorite joins the explicit choice (when there is one, at most
    /// <see cref="MaxSeries"/> codes: beyond, the choice becomes the favorites that were active plus the new ones), and
    /// codes no longer shown as temporary currencies leave <see cref="ComparisonChoice.TemporariesOff"/>.
    /// Returns <paramref name="choice"/> itself when nothing changes.
    /// </summary>
    public static ComparisonChoice Reconcile(
        IReadOnlyList<CompareCandidate> previous, IReadOnlyList<CompareCandidate> displayed, ComparisonChoice choice)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(displayed);
        ArgumentNullException.ThrowIfNull(choice);

        var off = new List<string>(choice.TemporariesOff.Count);
        foreach (var code in choice.TemporariesOff)
        {
            int index = IndexOf(displayed, code);
            if (index >= 0 && displayed[index].IsTemporary && !ContainsCode(off, code)) off.Add(code);
        }
        bool offChanged = off.Count != choice.TemporariesOff.Count;

        IReadOnlyList<string>? favorites = choice.Favorites;
        bool favoritesChanged = false;
        if (choice.Favorites is { } chosen)
        {
            IReadOnlyList<string> wasActive = Resolve(previous, choice);
            var promoted = new List<string>();
            foreach (var code in wasActive)
            {
                int before = IndexOf(previous, code);
                int now = IndexOf(displayed, code);
                if (before >= 0 && previous[before].IsTemporary && now >= 0 && !displayed[now].IsTemporary
                    && !ContainsCode(chosen, code))
                {
                    promoted.Add(displayed[now].Code);
                }
            }

            if (promoted.Count > 0)
            {
                var merged = new List<string>(chosen);
                merged.AddRange(promoted);
                if (merged.Count > MaxSeries)
                {
                    merged.Clear();
                    foreach (var code in wasActive)
                    {
                        int now = IndexOf(displayed, code);
                        if (now >= 0 && !displayed[now].IsTemporary) merged.Add(displayed[now].Code);
                    }
                }
                favorites = InDisplayOrder(merged, displayed);
                favoritesChanged = true;
            }
        }

        return offChanged || favoritesChanged ? new ComparisonChoice(favorites, off) : choice;
    }

    /// <summary>True when <paramref name="codes"/> holds <paramref name="code"/> (case and surrounding spaces ignored).</summary>
    internal static bool ContainsCode(IEnumerable<string> codes, string? code)
    {
        foreach (var c in codes)
        {
            if (Same(c, code)) return true;
        }
        return false;
    }

    /// <summary>Favorites of <paramref name="displayed"/> that are in <paramref name="codes"/>, in list order.</summary>
    private static List<string> FavoritesIn(IReadOnlyList<CompareCandidate> displayed, IReadOnlyList<string> codes)
    {
        var result = new List<string>(MaxSeries);
        foreach (var candidate in displayed)
        {
            if (!candidate.IsTemporary && ContainsCode(codes, candidate.Code) && !ContainsCode(result, candidate.Code))
            {
                result.Add(candidate.Code);
            }
        }
        return result;
    }

    /// <summary><paramref name="codes"/> sorted by their place in <paramref name="displayed"/>; codes not shown at the end.</summary>
    private static List<string> InDisplayOrder(IReadOnlyList<string> codes, IReadOnlyList<CompareCandidate> displayed)
    {
        var result = new List<string>(codes.Count);
        foreach (var candidate in displayed)
        {
            if (ContainsCode(codes, candidate.Code) && !ContainsCode(result, candidate.Code)) result.Add(candidate.Code);
        }
        foreach (var code in codes)
        {
            if (!ContainsCode(result, code)) result.Add(code);
        }
        return result;
    }

    private static bool IsUsable(CompareCandidate candidate, List<string> taken) =>
        !string.IsNullOrWhiteSpace(candidate.Code) && !ContainsCode(taken, candidate.Code);

    private static int IndexOf(IReadOnlyList<CompareCandidate> displayed, string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return -1;
        for (int i = 0; i < displayed.Count; i++)
        {
            if (Same(displayed[i].Code, code)) return i;
        }
        return -1;
    }

    private static void AddCode(List<string> codes, string code)
    {
        if (!ContainsCode(codes, code)) codes.Add(code);
    }

    private static void RemoveCode(List<string> codes, string code) => codes.RemoveAll(c => Same(c, code));

    private static bool Same(string? a, string? b) =>
        a is not null && b is not null && string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}
