using xRate.Core.Currencies;

namespace xRate.Presentation.Palette.Favorites;

/// <summary>
/// Plans the "Undo" of a removed favorite: add it back (appended by the editor), then move it to its former place.
/// Pure, no I/O. The place is found from its neighbors in the list before the removal, so that a concurrent edit
/// (another favorite added, removed or moved meanwhile) does not misplace it:
/// <list type="number">
/// <item>it was first: first again;</item>
/// <item>otherwise right after the favorite that preceded it, when still there;</item>
/// <item>otherwise right before the favorite that followed it, when still there;</item>
/// <item>otherwise at its former index, clamped to the end of the list.</item>
/// </list>
/// </summary>
public static class FavoriteUndoPlanner
{
    /// <param name="before">Favorites before the removal (holding <paramref name="code"/>).</param>
    /// <param name="code">Removed favorite.</param>
    /// <param name="current">Favorites now, before it is added back.</param>
    /// <returns>
    /// <see cref="FavoriteUndoPlan.Nothing"/> when <paramref name="code"/> is empty or already back in
    /// <paramref name="current"/>; a plain append (offset 0) when it was not in <paramref name="before"/>.
    /// </returns>
    public static FavoriteUndoPlan Plan(IReadOnlyList<CurrencyCode> before, CurrencyCode code, IReadOnlyList<CurrencyCode> current)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(current);
        if (code.IsEmpty || IndexOf(current, code) >= 0) return FavoriteUndoPlan.Nothing;

        int end = current.Count; // index of the favorite once appended
        int target = TargetIndex(before, code, current) ?? end;
        target = Math.Clamp(target, 0, end);
        return new FavoriteUndoPlan(Add: true, MoveOffset: target - end, TargetIndex: target);
    }

    /// <summary>Index the favorite should get back in <paramref name="current"/> plus itself; null = at the end.</summary>
    private static int? TargetIndex(IReadOnlyList<CurrencyCode> before, CurrencyCode code, IReadOnlyList<CurrencyCode> current)
    {
        int former = IndexOf(before, code);
        if (former < 0) return null;
        if (former == 0) return 0;

        int previous = IndexOf(current, before[former - 1]);
        if (previous >= 0) return previous + 1;

        if (former + 1 < before.Count)
        {
            int next = IndexOf(current, before[former + 1]);
            if (next >= 0) return next;
        }
        return former;
    }

    private static int IndexOf(IReadOnlyList<CurrencyCode> list, CurrencyCode code)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == code) return i;
        }
        return -1;
    }
}
