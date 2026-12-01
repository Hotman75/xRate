using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Settings;
using xRate.Presentation.Palette;

namespace xRateExt.Commands;

/// <summary>Maps the outcome of a shared favorites edit to the toast shown to the user.</summary>
internal static class FavoriteEditToasts
{
    public static ICommandResult ToResult(SharedFavoriteEditResult outcome, string code, IPaletteTexts texts)
    {
        string? message = outcome switch
        {
            SharedFavoriteEditResult.Added or SharedFavoriteEditResult.AlreadyPresent => texts.FavoriteAdded(code),
            SharedFavoriteEditResult.Removed or SharedFavoriteEditResult.NotPresent => texts.FavoriteRemoved(code),
            SharedFavoriteEditResult.LimitReached => texts.FavoritesFull(AppPreferences.MaxFavorites),
            SharedFavoriteEditResult.Unavailable => texts.FavoritesUnavailable,
            _ => null // IsSource, InvalidCode: nothing to announce.
        };

        return message is null
            ? CommandResult.KeepOpen()
            : CommandResult.ShowToast(new ToastArgs { Message = message, Result = CommandResult.KeepOpen() });
    }
}
