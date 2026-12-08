using xRate.Core.Currencies;
using xRate.Core.Settings;

namespace xRate.Presentation.Palette.Favorites;

/// <summary>
/// Rules of the optimistic "Remove from favorites" (toast with an "Undo" button shown before the edit ends). Pure, no I/O.
/// The check reuses the refusals of <see cref="ISharedFavoritesEditor.RemoveAsync"/> that memory can predict: an empty
/// code (<see cref="SharedFavoriteEditResult.InvalidCode"/>), favorites not editable (demo:
/// <see cref="SharedFavoriteEditResult.Unavailable"/>) and a code that is not a favorite
/// (<see cref="SharedFavoriteEditResult.NotPresent"/>). Any of them: the command keeps its plain path (edit, then toast).
/// </summary>
public static class OptimisticFavoriteRemoval
{
    /// <summary>
    /// True when the removal of <paramref name="code"/> is expected to succeed given <paramref name="state"/> (favorites
    /// in memory): the "Removed" toast and its "Undo" button can be shown at once.
    /// </summary>
    public static bool CanPredict(PaletteFavoritesState? state, CurrencyCode code) =>
        state is { Available: true } && !code.IsEmpty && state.Favorites.Contains(code);

    /// <summary>
    /// True when <paramref name="outcome"/> of the edit contradicts the "Removed" toast already shown (file unreadable or
    /// locked, invalid code): its own toast must follow. <see cref="SharedFavoriteEditResult.NotPresent"/> (removed
    /// meanwhile by the other process) agrees with it.
    /// </summary>
    public static bool NeedsCorrection(SharedFavoriteEditResult outcome) =>
        outcome is not (SharedFavoriteEditResult.Removed or SharedFavoriteEditResult.NotPresent);
}
