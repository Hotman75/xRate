using System;
using System.Threading;
using Microsoft.CommandPalette.Extensions;
using xRate.Core.Currencies;
using xRate.Presentation.Palette.Details;
using xRateExt.Commands;
using xRateExt.Dock;
using xRateExt.DetailsPane;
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
    private readonly Lazy<FallbackQuerySession> _fallbackSession;
    private readonly Lazy<ConversionFallbackItem> _fallback;
    private readonly Lazy<ConversionFallbackItem> _secondTarget;
    private readonly Lazy<ConversionFallbackItem> _thirdTarget;
    private readonly Lazy<RecentConversionsPage> _recentConversions;
    private readonly Lazy<AlertsPage> _alerts;
    private readonly Lazy<ClipboardPage> _clipboard;
    private readonly Lazy<FeesPage> _fees;
    private readonly Lazy<FavoritesDockBand> _dock;

    public PaletteComposition()
    {
        Host = new PaletteHost();
        _settings = new(() => new SettingsPage(Host),LazyThreadSafetyMode.ExecutionAndPublication);
        _catalog = new(() => new ListCurrenciesPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _favorites = new(() => new FavoritesPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _main = new(() => new xRateExtPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        // One evaluation of the root search per keystroke, shared by the three fallback items.
        _fallbackSession = new(() => new FallbackQuerySession(Host), LazyThreadSafetyMode.ExecutionAndPublication);
        _fallback = new(
            () => new ConversionFallbackItem(Host, _fallbackSession.Value, 0, ExtensionIdentity.FallbackCommandId),
            LazyThreadSafetyMode.ExecutionAndPublication);
        _secondTarget = new(
            () => new ConversionFallbackItem(Host, _fallbackSession.Value, 1, ExtensionIdentity.FallbackSecondTargetCommandId),
            LazyThreadSafetyMode.ExecutionAndPublication);
        _thirdTarget = new(
            () => new ConversionFallbackItem(Host, _fallbackSession.Value, 2, ExtensionIdentity.FallbackThirdTargetCommandId),
            LazyThreadSafetyMode.ExecutionAndPublication);
        _recentConversions = new(() => new RecentConversionsPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _alerts = new(() => new AlertsPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _clipboard = new(() => new ClipboardPage(Host, this), LazyThreadSafetyMode.ExecutionAndPublication);
        _fees = new(() => new FeesPage(Host), LazyThreadSafetyMode.ExecutionAndPublication);
        _dock = new(() => new FavoritesDockBand(Host), LazyThreadSafetyMode.ExecutionAndPublication);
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

    /// <summary>2nd target of a conversion shown outside the page ("100 usd to eur, gbp": GBP); hidden otherwise.</summary>
    public ConversionFallbackItem FallbackSecondTarget => _secondTarget.Value;

    /// <summary>3rd target of a conversion shown outside the page; hidden otherwise.</summary>
    public ConversionFallbackItem FallbackThirdTarget => _thirdTarget.Value;

    /// <summary>"Recent conversions" page (conversions.json, read only).</summary>
    public RecentConversionsPage RecentConversions => _recentConversions.Value;

    /// <summary>"Rate alerts" page (alerts.json, read only).</summary>
    public AlertsPage Alerts => _alerts.Value;

    /// <summary>"Convert clipboard" page.</summary>
    public ClipboardPage Clipboard => _clipboard.Value;

    /// <summary>"Fees" form (Fees node of preferences.json).</summary>
    public FeesPage Fees => _fees.Value;

    /// <summary>Dock band of the favorites and pinned pairs (PowerToys 0.97+).</summary>
    public FavoritesDockBand Dock => _dock.Value;

    /// <summary>History page of a pair (one per opening, loaded on first display).</summary>
    public HistoryPage CreateHistory(CurrencyCode @base, CurrencyCode quote) => new(Host, this, @base, quote);

    /// <summary>
    /// Item factory of a page. <paramref name="redraw"/> runs after a favorite edit and after "Refresh rates".
    /// Builds the Core services (call it when the page first needs its items).
    /// </summary>
    public ListItemFactory CreateItemFactory(Action redraw) => CreateItemFactory(redraw, replaceQuery: null);

    /// <summary>
    /// Item factory of a page whose search text can be replaced (<paramref name="replaceQuery"/>: "Swap currencies",
    /// null: that action is a no-op). The extra links (history, pages) are always wired.
    /// </summary>
    public ListItemFactory CreateItemFactory(Action redraw, Action<string>? replaceQuery) =>
        CreateItemFactory(redraw, replaceQuery, onRefreshSucceeded: null);

    /// <summary>
    /// Item factory whose "Refresh rates" also runs <paramref name="onRefreshSucceeded"/> after a successful refresh,
    /// before <paramref name="redraw"/> (favorites page drops its fetched dated rates and 7-day series).
    /// </summary>
    public ListItemFactory CreateItemFactory(Action redraw, Action<string>? replaceQuery, Action? onRefreshSucceeded)
    {
        // Details pane of the conversion and favorite rows; its 30-day series are fetched again after a refresh.
        // Its buttons come from the command factory of this page (assigned below), so that Swap reaches replaceQuery.
        PaletteCommandFactory? commands = null;
        var details = new PaletteDetailsProvider(Host, redraw, Heroes, action => commands!.Create(action));
        var refresh = new RefreshRatesCommand(Host.Rates, redraw, Host.Texts, () =>
        {
            details.Invalidate();
            onRefreshSucceeded?.Invoke();
        });
        commands = new PaletteCommandFactory(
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
                () => Fees,
                () => Main),
            replaceQuery,
            // "Undo" toast of Remove from favorites: checked from memory, placed from the file.
            new FavoritesReader(Host.PeekFavorites, Host.ReadFavorites));

        // "Refresh rates" comes from the rows themselves (PaletteActionKind.RefreshRates, v1 menu order):
        // no extra refresh command appended by the item factory.
        return new ListItemFactory(
            commands, Host.Texts.Sync, refreshCommand: null, (seed, sync, rowMenu) => details.Create(seed, sync, rowMenu));
    }

    /// <summary>
    /// Hero images of the Details pane (single seam). Null: the built-in renderer of the 30-day chart (banner while
    /// the series is not loaded), one per item factory (<see cref="PairHeroCache"/>).
    /// </summary>
    public IPairHeroProvider? Heroes { get; init; }
}
