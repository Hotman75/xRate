using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using xRateExt.Dock;
using xRateExt.Helpers;
using xRateExt.Hosting;
using xRateExt.Items;
using xRateExt.Pages.Favorites;

namespace xRateExt.Pages;

/// <summary>
/// "Favorites" page: source amount, then the shared favorites of preferences.json,
/// computed from the shared rates cache (no network per keystroke; the cache is refreshed in the background when
/// stale). Redrawn when preferences.json changes (app or this extension) and when the sync state changes.
/// preferences.json absent: initial preferences in memory, editable (the first edit creates the file with them);
/// demo mode: "Open xRate to manage favorites".
/// </summary>
internal sealed partial class FavoritesPage : DynamicListPage
{
    private readonly PaletteHost _host;
    private readonly PaletteComposition _composition;
    private readonly object _drawLock = new();
    private ListItemFactory? _factory;
    private FavoritesRowsBuilder? _rows;
    private volatile IListItem[] _items = [];
    private volatile string _search = string.Empty;
    private int _started;

    public FavoritesPage(PaletteHost host, PaletteComposition composition)
    {
        _host = host;
        _composition = composition;

        this.Name = host.Texts.Favorites;
        this.Title = host.Texts.Favorites;
        this.Id = ExtensionIdentity.FavoritesCommandId;
        this.Icon = new IconInfo("\uE734");
        this.AccentColor = BrandAccent.Color;
        // Empty list or no search match: sentence, hint and "Supported Currencies".
        this.EmptyContent = EmptyContentFactory.Create(PaletteEmptyStates.Favorites(host.Texts), composition.Catalog);
        this.PlaceholderText = host.Texts.FavoritesPlaceholder;
        this.ShowDetails = true; // Details pane of the favorite rows
    }

    public override void UpdateSearchText(string oldSearch, string newSearch)
    {
        try
        {
            _search = newSearch ?? string.Empty;
            if (!EnsureStarted()) return;
            Redraw();
            RefreshIfStale();
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Favorites search failed: {ex.Message}");
        }
    }

    public override IListItem[] GetItems()
    {
        EnsureStarted();
        return _items;
    }

    /// <summary>
    /// First use: item factory, subscriptions, first rows, cache refresh if stale. False on failure. The first rows are
    /// built without notifying the host (as <see cref="HistoryPage"/>: never RaiseItemsChanged nor
    /// IsLoading during GetItems); the caller returns them or redraws itself.
    /// </summary>
    private bool EnsureStarted()
    {
        if (Volatile.Read(ref _started) == 1) return true;
        try
        {
            lock (_drawLock)
            {
                if (_started == 1) return true;
                // A successful "Refresh rates" fetches the dated rates and 7-day series again.
                _factory = _composition.CreateItemFactory(Redraw, replaceQuery: null, onRefreshSucceeded: () => _rows?.InvalidateFetches());
                _rows = new FavoritesRowsBuilder(_host, Redraw);

                // Page and services share the process lifetime: these subscriptions cannot outlive the page.
                _host.FavoritesChanged += OnExternalChange; // favorites, source, selection only (not every app write)
                _host.Rates.SyncStateChanged += OnExternalChange;
                _host.AdjustmentChanged += OnExternalChange; // fee or custom rates changed in the app

                // First rows before the page counts as started: a concurrent GetItems never returns an empty list.
                Rebuild();
                Volatile.Write(ref _started, 1);
            }

            RefreshIfStale();
            return true;
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Favorites page start failed: {ex.Message}");
            return false;
        }
    }

    private void OnExternalChange(object? sender, EventArgs e) => Redraw();

    /// <summary>Recomputes the rows from the current query, favorites and cache, then notifies the host (events and commands only).</summary>
    private void Redraw()
    {
        try
        {
            if (Rebuild() is not { } count) return;
            RaiseItemsChanged(count);
            UpdateLoading();
        }
#pragma warning disable CA1031 // Called from host calls, file watcher and sync events on any thread.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Favorites redraw notification failed: {ex.Message}");
        }
    }

    /// <summary>Recomputes the rows from the current query, favorites and cache, without notifying; their count, null on failure.</summary>
    private int? Rebuild()
    {
        try
        {
            lock (_drawLock)
            {
                if (_factory is null || _rows is null) return null;

                PaletteContext context = _host.CreateContext();
                string search = _search;
                PaletteIntent intent = PaletteInterpreter.Interpret(search, context, _host.Today);
                PaletteFavoritesState favorites = _host.ReadFavorites();
                // Fee and custom rates of the app, as in the main page and the app itself.
                // Past dates, 7-day tag, History and Move up / Move down.
                IReadOnlyList<PaletteRow> rows = _rows.Build(intent, favorites, context, CachedRate);
                // Search box suggestion: the last currency code of the query completed (favorites first).
                rows = QueryCompletion.Apply(rows, search, favorites.Favorites, _host.Catalog.All);
                var sync = PaletteCacheSync.From(_host.Rates);

                var items = new IListItem[rows.Count];
                // Favorite rows carry the stable id of their pair: they can be pinned to the Dock.
                for (int i = 0; i < rows.Count; i++) items[i] = DockPinning.Apply(_factory.Create(rows[i], sync), rows[i]);
                _items = items;
                return items.Length;
            }
        }
#pragma warning disable CA1031 // Called from GetItems, file watcher and sync events on any thread.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Favorites redraw failed: {ex.Message}");
            return null;
        }
    }

    /// <summary>Rate from the shared cache only (no network).</summary>
    private double? CachedRate(string from, string to) =>
        _host.Rates.GetCachedConversion(from, to)?.Rates is { Length: > 0 } rates ? rates[0].Rate : null;

    /// <summary>Background refresh of the shared cache when older than 1 h; the sync event redraws the page.</summary>
    private void RefreshIfStale()
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await _host.Rates.RefreshIfStaleAsync().ConfigureAwait(false);
            }
#pragma warning disable CA1031 // Background task: logged, never rethrown.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                System.Diagnostics.Debug.WriteLine($"Rates refresh failed: {ex.Message}");
            }
            UpdateLoading();
        });
    }

    private void UpdateLoading()
    {
        bool loading = _host.Rates.IsSyncing;
        if (IsLoading != loading) IsLoading = loading;
    }
}
