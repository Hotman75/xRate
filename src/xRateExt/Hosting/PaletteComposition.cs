using System;
using System.Threading;
using Microsoft.CommandPalette.Extensions;
using xRate.Core.Currencies;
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
    private readonly Lazy<RecentConversionsPage> _recentConversions;
    private readonly Lazy<AlertsPage> _alerts;
    private readonly Lazy<ClipboardPage> _clipboard;
    private readonly Lazy<FeesPage> _fees;

    public PaletteComposition()
    {
        Host = new PaletteHost();
        _settings = new(() => new SettingsPage(Host),LazyThreadSafetyMode.ExecutionAndPublication);
        _catalog = new(() => new ListCurrenciesPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _favorites = new(() => new FavoritesPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _main = new(() => new xRateExtPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _fallback = new(() => new ConversionFallbackItem(Host), LazyThreadSafetyMode.ExecutionAndPublication);
        _recentConversions = new(() => new RecentConversionsPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _alerts = new(() => new AlertsPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _clipboard = new(() => new ClipboardPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _fees = new(() => new FeesPage(Host), LazyThreadSafetyMode.ExecutionAndPublication);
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

    /// <summary>Lot E (E3): "Recent conversions" page (conversions.json, read only).</summary>
    public RecentConversionsPage RecentConversions => _recentConversions.Value;

    /// <summary>Lot E (E7): "Rate alerts" page (alerts.json, read only).</summary>
    public AlertsPage Alerts => _alerts.Value;

    /// <summary>Lot E (E8): "Convert clipboard" page.</summary>
    public ClipboardPage Clipboard => _clipboard.Value;

    /// <summary>Lot E (E9): "Fees" form (Fees node of preferences.json).</summary>
    public FeesPage Fees => _fees.Value;

    /// <summary>Lot E (E2): history page of a pair (one per opening, loaded on first display).</summary>
    public HistoryPage CreateHistory(CurrencyCode @base, CurrencyCode quote) => new(Host, this, @base, quote);

    /// <summary>
    /// Item factory of a page. <paramref name="redraw"/> runs after a favorite edit and after "Refresh rates".
    /// Builds the Core services (call it when the page first needs its items).
    /// </summary>
    public ListItemFactory CreateItemFactory(Action redraw) => CreateItemFactory(redraw, replaceQuery: null);

    /// <summary>
    /// Item factory of a page whose search text can be replaced (<paramref name="replaceQuery"/>: "Swap currencies",
    /// Lot E E4; null: that action is a no-op). The Lot E links (history, pages) are always wired.
    /// </summary>
    public ListItemFactory CreateItemFactory(Action redraw, Action<string>? replaceQuery) =>
        CreateItemFactory(redraw, replaceQuery, onRefreshSucceeded: null);

    /// <summary>
    /// Item factory whose "Refresh rates" also runs <paramref name="onRefreshSucceeded"/> after a successful refresh,
    /// before <paramref name="redraw"/> (phase 11 review: favorites page drops its fetched dated rates and 7-day series).
    /// </summary>
    public ListItemFactory CreateItemFactory(Action redraw, Action<string>? replaceQuery, Action? onRefreshSucceeded)
    {
        var refresh = new RefreshRatesCommand(Host.Rates, redraw, Host.Texts, onRefreshSucceeded);
        var commands = new PaletteCommandFactory(
            Host.Texts,
            Host.SharedFavorites,
            () => Favorites,
            () => Catalog,
            () => Settings,
            redraw,
            () => refresh,
            new PaletteLinkedPages(
                (b, q) => CreateHistory(b, q),
                () => RecentConversions,
                () => Alerts,
                () => Clipboard,
                () => Fees),
            replaceQuery);

        // "Refresh rates" comes from the rows themselves (PaletteActionKind.RefreshRates, v1 menu order):
        // no extra refresh command appended by the item factory.
        return new ListItemFactory(commands, Host.Texts.Sync, refreshCommand: null);
    }
}
