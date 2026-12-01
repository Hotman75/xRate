using System;
using System.Threading;
using Microsoft.CommandPalette.Extensions;
using xRateExt.Commands;
using xRateExt.Fallback;
using xRateExt.Helpers;
using xRateExt.Items;
using xRateExt.Pages;

namespace xRateExt.Hosting;

/// <summary>
/// Object graph of the extension (manual composition, no reflection): one <see cref="PaletteHost"/>, one instance of
/// each page (shared by the menus, as in v1), the fallback item. Pages are light to build: the Core services are
/// only created when a page or the fallback first needs them.
/// </summary>
internal sealed class PaletteComposition
{
    private readonly Lazy<SettingsPage> _settings;
    private readonly Lazy<ListCurrenciesPage> _catalog;
    private readonly Lazy<FavoritesPage> _favorites;
    private readonly Lazy<xRateExtPage> _main;
    private readonly Lazy<ConversionFallbackItem> _fallback;

    public PaletteComposition()
    {
        Host = new PaletteHost();
        _settings = new(() => new SettingsPage(), LazyThreadSafetyMode.ExecutionAndPublication);
        _catalog = new(() => new ListCurrenciesPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _favorites = new(() => new FavoritesPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _main = new(() => new xRateExtPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _fallback = new(() => new ConversionFallbackItem(Host), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public PaletteHost Host { get; }

    /// <summary>Main "xRate" page.</summary>
    public xRateExtPage Main => _main.Value;

    /// <summary>"Favorites" page (main page menu and "xRate favorites" top-level command).</summary>
    public FavoritesPage Favorites => _favorites.Value;

    /// <summary>"Supported Currencies" page.</summary>
    public ListCurrenciesPage Catalog => _catalog.Value;

    /// <summary>"Settings" page (settings.json v1).</summary>
    public SettingsPage Settings => _settings.Value;

    /// <summary>Conversion shown outside the page.</summary>
    public ConversionFallbackItem Fallback => _fallback.Value;

    /// <summary>
    /// Item factory of a page. <paramref name="redraw"/> runs after a favorite edit and after "Refresh rates".
    /// Builds the Core services (call it when the page first needs its items).
    /// </summary>
    public ListItemFactory CreateItemFactory(Action redraw)
    {
        var refresh = new RefreshRatesCommand(Host.Rates, redraw);
        var commands = new PaletteCommandFactory(
            Host.Texts,
            Host.SharedFavorites,
            () => Favorites,
            () => Catalog,
            () => Settings,
            redraw,
            () => refresh);

        // "Refresh rates" comes from the rows themselves (PaletteActionKind.RefreshRates, v1 menu order):
        // no extra refresh command appended by the item factory.
        return new ListItemFactory(commands, Host.Texts.Sync, refreshCommand: null);
    }
}
