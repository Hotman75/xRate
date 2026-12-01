using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Palette;

namespace xRateExt.Commands;

/// <summary>Adds a currency to the shared favorites, then shows a toast.</summary>
internal sealed partial class AddFavoriteCommand : InvokableCommand
{
    private readonly ISharedFavoritesEditor _editor;
    private readonly IPaletteTexts _texts;
    private readonly CurrencyCode _code;
    private readonly Action? _onEdited;

    /// <param name="onEdited">Called after any edit attempt (to redraw the page), may be null.</param>
    public AddFavoriteCommand(string name, CurrencyCode code, ISharedFavoritesEditor editor, IPaletteTexts texts, Action? onEdited = null)
    {
        _editor = editor;
        _texts = texts;
        _code = code;
        _onEdited = onEdited;
        this.Name = name;
        this.Icon = new IconInfo("\uE734");
    }

    public override ICommandResult Invoke()
    {
        var outcome = _editor.AddAsync(_code.Value).GetAwaiter().GetResult();
        _onEdited?.Invoke();
        return FavoriteEditToasts.ToResult(outcome, _code.Value, _texts);
    }
}
