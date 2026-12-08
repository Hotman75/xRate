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
    private readonly PaletteLinkedPages? _pages;
    private readonly Action<string>? _replaceQuery;
    private readonly FavoritesReader? _favoritesReader;

    /// <param name="favoritesPage">Favorites page (OpenFavorites). Resolved on use, so the pages may build the factory.</param>
    /// <param name="catalogPage">Supported Currencies page (OpenCatalog).</param>
    /// <param name="settingsPage">Settings page (OpenSettings).</param>
    /// <param name="onFavoritesEdited">Called after an Add/Remove favorite attempt, may be null.</param>
    /// <param name="refreshCommand">"Refresh rates" command of the page (RefreshRates); null: the action is a no-op.</param>
    /// <param name="pages">Extra pages (history, recent conversions, alerts, clipboard, fees); null: those actions are no-ops.</param>
    /// <param name="replaceQuery">Replaces the search text of the page (ReplaceQuery); null: the action is a no-op.</param>
    /// <param name="favoritesReader">Last loaded favorites (memory only) for the "Undo" toast of RemoveFavorite; null: toast without button.</param>
    public PaletteCommandFactory(
        IPaletteTexts texts,
        ISharedFavoritesEditor favorites,
        Func<ICommand> favoritesPage,
        Func<ICommand> catalogPage,
        Func<ICommand> settingsPage,
        Action? onFavoritesEdited = null,
        Func<ICommand>? refreshCommand = null,
        PaletteLinkedPages? pages = null,
        Action<string>? replaceQuery = null,
        FavoritesReader? favoritesReader = null)
    {
        _texts = texts;
        _favorites = favorites;
        _favoritesPage = favoritesPage;
        _catalogPage = catalogPage;
        _settingsPage = settingsPage;
        _onFavoritesEdited = onFavoritesEdited;
        _refreshCommand = refreshCommand;
        _pages = pages;
        _replaceQuery = replaceQuery;
        _favoritesReader = favoritesReader;
    }

    public ICommand Create(PaletteAction action) => action.Kind switch
    {
        PaletteActionKind.CopyText => Copy(action.Name, action.Text, _texts),
        PaletteActionKind.OpenPair when action.Base is { } b && action.Quote is { } q => new OpenPairCommand(action.Name, b, q, _texts),
        PaletteActionKind.AddFavorite when action.Base is { } code => new AddFavoriteCommand(action.Name, code, _favorites, _texts, _onFavoritesEdited),
        PaletteActionKind.RemoveFavorite when action.Base is { } code => new RemoveFavoriteCommand(action.Name, code, _favorites, _texts, _onFavoritesEdited, _favoritesReader),
        PaletteActionKind.OpenFavorites => _favoritesPage(),
        PaletteActionKind.OpenCatalog => _catalogPage(),
        PaletteActionKind.OpenSettings => _settingsPage(),
        PaletteActionKind.LaunchApp => new LaunchAppCommand(_texts) { Name = action.Name },
        PaletteActionKind.RefreshRates when _refreshCommand is not null => _refreshCommand(),
        PaletteActionKind.MoveFavoriteUp when action.Base is { } code => new MoveFavoriteCommand(action.Name, code, -1, _favorites, _texts, _onFavoritesEdited),
        PaletteActionKind.MoveFavoriteDown when action.Base is { } code => new MoveFavoriteCommand(action.Name, code, 1, _favorites, _texts, _onFavoritesEdited),
        PaletteActionKind.ReplaceQuery when _replaceQuery is not null && action.Text is { } query => new ReplaceQueryCommand(action.Name, query, _replaceQuery, _texts),
        PaletteActionKind.OpenHistory when _pages is not null && action.Base is { } b && action.Quote is { } q => _pages.History(b, q),
        PaletteActionKind.OpenRecentConversions when _pages is not null => _pages.RecentConversions(),
        PaletteActionKind.OpenAlerts when _pages is not null => _pages.Alerts(),
        PaletteActionKind.OpenClipboard when _pages is not null => _pages.Clipboard(),
        PaletteActionKind.OpenFees when _pages is not null => _pages.Fees(),
        PaletteActionKind.OpenLink when action.Text is { } link => new OpenLinkCommand(action.Name, link, _texts),
        PaletteActionKind.OpenMain when _pages?.Main is { } main => main(),
        _ => new NoOpCommand()
    };

    /// <summary>
    /// Copy command of a <see cref="PaletteActionKind.CopyText"/> action: copies <paramref name="text"/> (empty when null),
    /// then the "Copied to clipboard" toast. Shared by the pages and the Dock.
    /// </summary>
    public static CopyTextCommand Copy(string name, string? text, IPaletteTexts texts) =>
        new(text ?? string.Empty) { Name = name, Result = CopiedToast(texts) };

    /// <summary>"Copied to clipboard" toast, then the palette is dismissed as before.</summary>
    private static CommandResult CopiedToast(IPaletteTexts texts) =>
        CommandResult.ShowToast(new ToastArgs { Message = texts.CopiedToClipboard, Result = CommandResult.Dismiss() });
}
