using System;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Palette;

namespace xRateExt.Commands;

/// <summary>Removes a currency from the shared favorites, then shows a toast.</summary>
internal sealed partial class RemoveFavoriteCommand : InvokableCommand
{
    private readonly ISharedFavoritesEditor _editor;
    private readonly IPaletteTexts _texts;
    private readonly CurrencyCode _code;
    private readonly Action? _onEdited;

    /// <param name="onEdited">Called after any edit attempt (to redraw the page), may be null.</param>
    public RemoveFavoriteCommand(string name, CurrencyCode code, ISharedFavoritesEditor editor, IPaletteTexts texts, Action? onEdited = null)
    {
        _editor = editor;
        _texts = texts;
        _code = code;
        _onEdited = onEdited;
        this.Name = name;
        this.Icon = new IconInfo("\uE735");
    }

    /// <summary>
    /// Phase 11 (V5, V6): the edit runs in the background (the COM thread is never blocked on preferences.json), then its
    /// toast is shown, refusals included; the page is redrawn whatever the outcome.
    /// </summary>
    public override ICommandResult Invoke() =>
        SafeInvoke.RunInBackground(EditAsync, _texts, "Remove favorite");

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
