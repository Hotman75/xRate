using System;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Palette;

namespace xRateExt.Commands;

/// <summary>
/// Moves a favorite up or down in preferences.json (targeted edit; a missing file is created from the initial preferences), then redraws the
/// page. Silent when the move is done or the favorite already at the edge; a refusal is explained by a toast.
/// </summary>
internal sealed partial class MoveFavoriteCommand : InvokableCommand
{
    private readonly ISharedFavoritesEditor _editor;
    private readonly IPaletteTexts _texts;
    private readonly CurrencyCode _code;
    private readonly int _offset;
    private readonly Action? _onEdited;

    /// <param name="offset">-1 = up, +1 = down.</param>
    /// <param name="onEdited">Called after any edit attempt (to redraw the page), may be null.</param>
    public MoveFavoriteCommand(string name, CurrencyCode code, int offset, ISharedFavoritesEditor editor, IPaletteTexts texts, Action? onEdited = null)
    {
        _editor = editor;
        _texts = texts;
        _code = code;
        _offset = offset;
        _onEdited = onEdited;
        this.Name = name;
        this.Icon = new IconInfo(offset < 0 ? "\uE74A" : "\uE74B");
    }

    /// <summary>The edit runs in the background (the COM thread never waits on preferences.json).</summary>
    public override ICommandResult Invoke() =>
        SafeInvoke.RunInBackground(EditAsync, _texts, "Move favorite");

    private async Task<string?> EditAsync()
    {
        try
        {
            var outcome = await _editor.MoveAsync(_code.Value, _offset).ConfigureAwait(false);
            return outcome is SharedFavoriteEditResult.Moved or SharedFavoriteEditResult.AtEdge
                ? null
                : FavoriteEditToasts.Message(outcome, _code.Value, _texts);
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
