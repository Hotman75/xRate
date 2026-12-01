using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Settings;
using xRate.Presentation.Palette;
using xRateExt.Helpers;

namespace xRateExt.Commands;

/// <summary>Converts a <see cref="PaletteAction"/> to a Command Palette command.</summary>
internal sealed class PaletteCommandFactory
{
    private readonly IPaletteTexts _texts;
    private readonly ISharedFavoritesEditor _favorites;
    private readonly Func<ICommand> _favoritesPage;
    private readonly Func<ICommand> _catalogPage;
    private readonly Func<ICommand> _settingsPage;
    private readonly Action? _onFavoritesEdited;
    private readonly Func<ICommand>? _refreshCommand;

    /// <param name="favoritesPage">Favorites page (OpenFavorites). Resolved on use, so the pages may build the factory.</param>
    /// <param name="catalogPage">Supported Currencies page (OpenCatalog).</param>
    /// <param name="settingsPage">Settings page (OpenSettings).</param>
    /// <param name="onFavoritesEdited">Called after an Add/Remove favorite attempt, may be null.</param>
    /// <param name="refreshCommand">"Refresh rates" command of the page (RefreshRates, Lot D); null: the action is a no-op.</param>
    public PaletteCommandFactory(
        IPaletteTexts texts,
        ISharedFavoritesEditor favorites,
        Func<ICommand> favoritesPage,
        Func<ICommand> catalogPage,
        Func<ICommand> settingsPage,
        Action? onFavoritesEdited = null,
        Func<ICommand>? refreshCommand = null)
    {
        _texts = texts;
        _favorites = favorites;
        _favoritesPage = favoritesPage;
        _catalogPage = catalogPage;
        _settingsPage = settingsPage;
        _onFavoritesEdited = onFavoritesEdited;
        _refreshCommand = refreshCommand;
    }

    public ICommand Create(PaletteAction action) => action.Kind switch
    {
        PaletteActionKind.CopyText => new CopyTextCommand(action.Text ?? string.Empty) { Name = action.Name },
        PaletteActionKind.OpenPair when action.Base is { } b && action.Quote is { } q => new OpenPairCommand(action.Name, b, q),
        PaletteActionKind.AddFavorite when action.Base is { } code => new AddFavoriteCommand(action.Name, code, _favorites, _texts, _onFavoritesEdited),
        PaletteActionKind.RemoveFavorite when action.Base is { } code => new RemoveFavoriteCommand(action.Name, code, _favorites, _texts, _onFavoritesEdited),
        PaletteActionKind.OpenFavorites => _favoritesPage(),
        PaletteActionKind.OpenCatalog => _catalogPage(),
        PaletteActionKind.OpenSettings => _settingsPage(),
        PaletteActionKind.LaunchApp => new LaunchAppCommand { Name = action.Name },
        PaletteActionKind.RefreshRates when _refreshCommand is not null => _refreshCommand(),
        _ => new NoOpCommand()
    };
}
