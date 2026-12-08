namespace xRate.Presentation.Palette.Favorites;

/// <summary>
/// How to undo the removal of a favorite (<see cref="FavoriteUndoPlanner"/>): <paramref name="Add"/> it again (the
/// editor appends it at the end), then move it by <paramref name="MoveOffset"/> places (0 = stays last, negative = up)
/// so that it gets back to <paramref name="TargetIndex"/>.
/// </summary>
public readonly record struct FavoriteUndoPlan(bool Add, int MoveOffset, int TargetIndex)
{
    /// <summary>Nothing to do: the favorite is already back (re-added meanwhile) or the input is unusable.</summary>
    public static FavoriteUndoPlan Nothing { get; } = new(Add: false, MoveOffset: 0, TargetIndex: -1);
}
