using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Settings;
using xRate.Presentation.Palette;

namespace xRateExt.Commands;

/// <summary>Maps the outcome of a shared favorites edit to the toast shown to the user.</summary>
internal static class FavoriteEditToasts
{
    /// <summary>Toast of <paramref name="outcome"/>, palette kept open.</summary>
    public static ICommandResult ToResult(SharedFavoriteEditResult outcome, string code, IPaletteTexts texts)
    {
        string? message = Message(outcome, code, texts);

        return message is null
            ? CommandResult.KeepOpen()
            : CommandResult.ShowToast(new ToastArgs { Message = message, Result = CommandResult.KeepOpen() });
    }

    /// <summary>
    /// Text of the toast for <paramref name="outcome"/>. Phase 11 (V6): a refused edit is explained too (the source of the
    /// favorites, an invalid code), no edit stays silent.
    /// </summary>
    public static string? Message(SharedFavoriteEditResult outcome, string code, IPaletteTexts texts) => outcome switch
    {
        SharedFavoriteEditResult.Added or SharedFavoriteEditResult.AlreadyPresent => texts.FavoriteAdded(code),
        SharedFavoriteEditResult.Removed or SharedFavoriteEditResult.NotPresent => texts.FavoriteRemoved(code),
        SharedFavoriteEditResult.LimitReached => texts.FavoritesFull(AppPreferences.MaxFavorites),
        SharedFavoriteEditResult.Unavailable => texts.FavoritesUnavailable,
        SharedFavoriteEditResult.IsSource => texts.FavoriteIsSource(code),
        SharedFavoriteEditResult.InvalidCode => texts.FavoriteInvalidCode(code),
        _ => null,
    };
}
