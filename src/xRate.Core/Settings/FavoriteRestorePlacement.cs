namespace xRate.Core.Settings;

/// <summary>
/// Place a removed favorite gets back when its removal is undone. Pure, no I/O, case-insensitive codes.
/// Works on raw lists (duplicates or invalid entries are kept and counted as they are), so the index is valid
/// for the list it was computed on. Found from the neighbors in the list before the removal, so that a concurrent
/// edit (another favorite added, removed or moved meanwhile) does not misplace it:
/// <list type="number">
/// <item>it was first: first again;</item>
/// <item>otherwise right after the favorite that preceded it, when still there;</item>
/// <item>otherwise right before the favorite that followed it, when still there;</item>
/// <item>otherwise at its former index, clamped to the end of the list;</item>
/// <item>not in the former list at all: at the end.</item>
/// </list>
/// </summary>
public static class FavoriteRestorePlacement
{
    /// <param name="before">Favorites before the removal (holding <paramref name="code"/>).</param>
    /// <param name="code">Removed favorite.</param>
    /// <param name="current">Favorites now, without <paramref name="code"/>.</param>
    /// <returns>Index in [0, <paramref name="current"/>.Count] where <paramref name="code"/> is inserted.</returns>
    public static int TargetIndex(IReadOnlyList<string> before, string code, IReadOnlyList<string> current)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(current);

        int end = current.Count;
        int former = IndexOf(before, code);
        if (former < 0) return end;
        if (former == 0) return 0;

        int previous = IndexOf(current, before[former - 1]);
        if (previous >= 0) return previous + 1;

        if (former + 1 < before.Count)
        {
            int next = IndexOf(current, before[former + 1]);
            if (next >= 0) return next;
        }
        return Math.Min(former, end);
    }

    /// <summary>First index of <paramref name="code"/> (case-insensitive); -1 when absent.</summary>
    private static int IndexOf(IReadOnlyList<string> list, string code)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], code, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }
}
