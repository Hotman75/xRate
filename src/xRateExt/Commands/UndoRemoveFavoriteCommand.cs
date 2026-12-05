using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Favorites;

namespace xRateExt.Commands;

/// <summary>
/// "Undo" button of the toast shown after removing a favorite: adds it back, then moves it to its former place
/// (<see cref="FavoriteUndoPlanner"/>, from its neighbors before the removal), then the "Restored {0}" toast. Runs in
/// the background (the COM thread never waits on preferences.json); a refused add is explained by its own toast.
/// </summary>
internal sealed partial class UndoRemoveFavoriteCommand : InvokableCommand
{
    private readonly ISharedFavoritesEditor _editor;
    private readonly IPaletteTexts _texts;
    private readonly CurrencyCode _code;
    private readonly IReadOnlyList<CurrencyCode> _before;
    private readonly Func<IReadOnlyList<CurrencyCode>> _current;
    private readonly Action? _onEdited;

    /// <param name="code">Removed favorite.</param>
    /// <param name="before">Favorites before the removal (holding <paramref name="code"/>).</param>
    /// <param name="current">Favorites now, read from the file (called in the background).</param>
    /// <param name="onEdited">Called after the attempt (to redraw the page), may be null.</param>
    public UndoRemoveFavoriteCommand(
        CurrencyCode code,
        IReadOnlyList<CurrencyCode> before,
        Func<IReadOnlyList<CurrencyCode>> current,
        ISharedFavoritesEditor editor,
        IPaletteTexts texts,
        Action? onEdited = null)
    {
        _editor = editor;
        _texts = texts;
        _code = code;
        _before = before;
        _current = current;
        _onEdited = onEdited;
        this.Name = texts.Undo;
        this.Icon = new IconInfo("");
    }

    public override ICommandResult Invoke() =>
        SafeInvoke.RunInBackground(UndoAsync, _texts, "Undo remove favorite");

    private async Task<string?> UndoAsync()
    {
        try
        {
            FavoriteUndoPlan plan = FavoriteUndoPlanner.Plan(_before, _code, _current());
            if (!plan.Add) return _texts.FavoriteRestored(_code.Value); // already back (re-added meanwhile)

            SharedFavoriteEditResult added = await _editor.AddAsync(_code.Value).ConfigureAwait(false);
            if (added is not (SharedFavoriteEditResult.Added or SharedFavoriteEditResult.AlreadyPresent))
            {
                return FavoriteEditToasts.Message(added, _code.Value, _texts);
            }

            // A failed move leaves it restored at the end: still restored.
            if (added == SharedFavoriteEditResult.Added && plan.MoveOffset != 0)
            {
                await _editor.MoveAsync(_code.Value, plan.MoveOffset).ConfigureAwait(false);
            }
            return _texts.FavoriteRestored(_code.Value);
        }
        finally
        {
            Redraw();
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
