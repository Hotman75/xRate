using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Palette;

namespace xRateExt.Commands;

/// <summary>
/// "Undo" button of the toast shown after removing a favorite. Waits for the removal it undoes (never runs before nor
/// during it), then puts the favorite back at its former place in one atomic edit
/// (<see cref="ISharedFavoritesEditor.RestoreAsync"/>, placement from its neighbors before the removal), then the
/// "Restored {0}" toast. Runs in the background (the COM thread never waits on preferences.json); a refused restore is
/// explained by its own toast. The chart selection and the Compare choice are not restored (see the editor).
/// </summary>
internal sealed partial class UndoRemoveFavoriteCommand : InvokableCommand
{
    private readonly ISharedFavoritesEditor _editor;
    private readonly IPaletteTexts _texts;
    private readonly CurrencyCode _code;
    private readonly string[] _before;
    private readonly Task _removal;
    private readonly Action? _onEdited;

    /// <param name="code">Removed favorite.</param>
    /// <param name="before">Favorites before the removal (holding <paramref name="code"/>).</param>
    /// <param name="removal">The removal being undone (awaited first; its failure is ignored here).</param>
    /// <param name="onEdited">Called after the attempt (to redraw the page), may be null.</param>
    public UndoRemoveFavoriteCommand(
        CurrencyCode code,
        IReadOnlyList<CurrencyCode> before,
        Task removal,
        ISharedFavoritesEditor editor,
        IPaletteTexts texts,
        Action? onEdited = null)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(removal);
        _editor = editor;
        _texts = texts;
        _code = code;
        _before = [.. before.Select(c => c.Value)];
        _removal = removal;
        _onEdited = onEdited;
        this.Name = texts.Undo;
        this.Icon = new IconInfo("\uE7A7");
    }

    public override ICommandResult Invoke() =>
        SafeInvoke.RunInBackground(UndoAsync, _texts, "Undo remove favorite");

    private async Task<string?> UndoAsync()
    {
        try
        {
            await WaitForRemovalAsync().ConfigureAwait(false);

            SharedFavoriteEditResult restored = await _editor.RestoreAsync(_code.Value, _before).ConfigureAwait(false);
            return restored is SharedFavoriteEditResult.Added or SharedFavoriteEditResult.AlreadyPresent
                ? _texts.FavoriteRestored(_code.Value)
                : FavoriteEditToasts.Message(restored, _code.Value, _texts);
        }
        finally
        {
            Redraw();
        }
    }

    /// <summary>Waits for the removal; its own failure is reported by the removal command, not here.</summary>
    private async Task WaitForRemovalAsync()
    {
        try
        {
            await _removal.ConfigureAwait(false);
        }
#pragma warning disable CA1031 // The removal's failure is reported by its own toast; the restore still runs.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Favorite removal failed before its undo: {ex.Message}");
        }
    }

    /// <summary>Redraws the page; a failure there never hides the toast of the edit.</summary>
    private void Redraw()
    {
        try
        {
            _onEdited?.Invoke();
        }
#pragma warning disable CA1031 // Redraw only: the edit itself is done.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Favorites redraw failed: {ex.Message}");
        }
    }
}
