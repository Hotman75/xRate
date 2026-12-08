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

/// <summary>Removes a currency from the shared favorites, then shows a toast (with an "Undo" button when predictable).</summary>
internal sealed partial class RemoveFavoriteCommand : InvokableCommand
{
    private readonly ISharedFavoritesEditor _editor;
    private readonly IPaletteTexts _texts;
    private readonly CurrencyCode _code;
    private readonly Action? _onEdited;
    private readonly FavoritesReader? _favorites;

    /// <param name="onEdited">Called after any edit attempt (to redraw the page), may be null.</param>
    public RemoveFavoriteCommand(string name, CurrencyCode code, ISharedFavoritesEditor editor, IPaletteTexts texts, Action? onEdited = null)
        : this(name, code, editor, texts, onEdited, favorites: null)
    {
    }

    /// <param name="onEdited">Called after any edit attempt (to redraw the page), may be null.</param>
    /// <param name="favorites">
    /// Reads of the favorites for the optimistic toast with its "Undo" button; null: always the plain path (edit, then toast).
    /// </param>
    public RemoveFavoriteCommand(
        string name, CurrencyCode code, ISharedFavoritesEditor editor, IPaletteTexts texts, Action? onEdited, FavoritesReader? favorites)
    {
        _editor = editor;
        _texts = texts;
        _code = code;
        _onEdited = onEdited;
        _favorites = favorites;
        this.Name = name;
        this.Icon = new IconInfo("\uE735");
    }

    /// <summary>
    /// The edit runs in the background (the COM thread is never blocked on preferences.json). When memory predicts it
    /// succeeds (<see cref="OptimisticFavoriteRemoval.CanPredict"/>), the "Removed" toast and its "Undo" button are
    /// returned at once, and a contradicting outcome gets its own toast afterwards; otherwise the toast follows the edit,
    /// refusals included. The page is redrawn whatever the outcome.
    /// </summary>
    public override ICommandResult Invoke() =>
        SafeInvoke.Run(
            () => TryPredict() is { } before ? InvokeOptimistic(before) : SafeInvoke.RunInBackground(EditAsync, _texts, "Remove favorite"),
            _texts,
            "Remove favorite");

    /// <summary>Favorites before the removal when it is expected to succeed; null: plain path.</summary>
    private IReadOnlyList<CurrencyCode>? TryPredict()
    {
        if (_favorites is null) return null;

        PaletteFavoritesState? state;
        try
        {
            state = _favorites.Peek();
        }
#pragma warning disable CA1031 // No prediction: the plain path reports what happens.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Favorites peek failed: {ex.Message}");
            return null;
        }

        return OptimisticFavoriteRemoval.CanPredict(state, _code) ? [.. state!.Favorites] : null;
    }

    private ICommandResult InvokeOptimistic(IReadOnlyList<CurrencyCode> before)
    {
        // The removal starts now; the Undo waits for it, so that it never runs before (or interleaved with) it.
        string code = _code.Value;
        Task<SharedFavoriteEditResult> removal = Task.Run(() => _editor.RemoveAsync(code));
        var undo = new UndoRemoveFavoriteCommand(_code, before, removal, _editor, _texts, _onEdited);

        // The edit result only matters when it contradicts the toast already shown.
        _ = SafeInvoke.RunInBackground(() => CorrectionAsync(removal), _texts, "Remove favorite");
        return FavoriteEditToasts.RemovedWithUndo(code, undo, _texts);
    }

    private async Task<string?> EditAsync()
    {
        try
        {
            var outcome = await _editor.RemoveAsync(_code.Value).ConfigureAwait(false);
            return FavoriteEditToasts.Message(outcome, _code.Value, _texts);
        }
        finally
        {
            Redraw();
        }
    }

    /// <summary>Edit of the optimistic path: the real message when the outcome contradicts "Removed", null otherwise.</summary>
    private async Task<string?> CorrectionAsync(Task<SharedFavoriteEditResult> removal)
    {
        try
        {
            var outcome = await removal.ConfigureAwait(false);
            return OptimisticFavoriteRemoval.NeedsCorrection(outcome) ? FavoriteEditToasts.Message(outcome, _code.Value, _texts) : null;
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
