using xRate.Core.Currencies;
using xRate.Core.Settings;

namespace xRate.Presentation.Palette.Favorites;

/// <summary>
/// Plans the "Undo" of a removed favorite: add it back (appended), then move it to its former place.
/// Pure, no I/O. Placement rule shared with the atomic restore of the editor
/// (<see cref="FavoriteRestorePlacement"/>, <see cref="ISharedFavoritesEditor.RestoreAsync"/>):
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
        if (code.IsEmpty || current.Contains(code)) return FavoriteUndoPlan.Nothing;

        int end = current.Count; // index of the favorite once appended
        int target = FavoriteRestorePlacement.TargetIndex(Values(before), code.Value, Values(current));
        target = Math.Clamp(target, 0, end);
        return new FavoriteUndoPlan(Add: true, MoveOffset: target - end, TargetIndex: target);
    }

    private static string[] Values(IReadOnlyList<CurrencyCode> codes) => [.. codes.Select(c => c.Value)];
}
