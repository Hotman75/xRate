using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Models;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Markup;
using xRate.Presentation.Palette.Search;
using xRateExt.Hosting;
using xRateExt.Items;

namespace xRateExt.Search;

/// <summary>
/// Query pipeline of the main "xRate" page: interpretation (shared parser, v1 fallback), fresh cache shown at once;
/// a stale but complete cache is shown at once too, tagged with its age, while the rates are refreshed in the
/// background; otherwise pending row, 400 ms debounce and rates acquisition, then result rows; home view with a silent refresh
/// of the default pair; redraw on sync or favorites changes. Items are handed to the page through callbacks.
/// </summary>
/// <remarks>
/// Every publication goes through <see cref="PaletteSearchSession.TryPublish"/>: a computation whose generation is no
/// longer current never overwrites the result of a newer search (v1 N4). No method throws (COM callers).
/// A dated query ("… on 2024-03-01") gets dated rates only (a redraw never swaps them for current ones);
/// results carry the fee and custom rates of preferences.json, redrawn when the app changes them.
/// </remarks>
internal sealed partial class ConversionSearchController : IDisposable
{
    private readonly PaletteHost _host;
    private readonly ListItemFactory _items;
    private readonly PaletteSearchSession _session = new();
    private readonly LoadingIndicator _loading;
    private readonly Action<IListItem[]> _setItems;
    private readonly Action<int> _raiseItemsChanged;
    private readonly Func<PaletteContext, IReadOnlyList<PaletteRow>>? _emptyView;
    private readonly HomeFavoritesSource _homeFavorites;
    private readonly WeekSeriesFetch _resultWeek;

    // Written under the session lock (TryPublish), read without it.
    private volatile ShownConversion? _shown;
    private volatile PaletteContext? _lastContext;
    private int _started;

    // Depth of this controller's Search calls on the current thread (reentrant FavoritesChanged, see OnFavoritesChanged).
    private readonly ThreadLocal<int> _searchDepth = new();

    /// <param name="setItems">Stores the items of the page (called under the session lock, must not call back).</param>
    /// <param name="raiseItemsChanged">Notifies the host (called outside the lock).</param>
    /// <param name="setLoading">Sets the page <c>IsLoading</c>.</param>
    /// <param name="replaceQuery">Replaces the search text of the page ("Swap currencies"); null: no-op.</param>
    /// <param name="emptyView">
    /// Rows of an empty query instead of the home view (clipboard page; no default pair fetch); null: home view
    /// followed by the extra links.
    /// </param>
    public ConversionSearchController(
        PaletteHost host,
        PaletteComposition composition,
        Action<IListItem[]> setItems,
        Action<int> raiseItemsChanged,
        Action<bool> setLoading,
        Action<string>? replaceQuery = null,
        Func<PaletteContext, IReadOnlyList<PaletteRow>>? emptyView = null)
    {
        _host = host;
        _setItems = setItems;
        _raiseItemsChanged = raiseItemsChanged;
        _emptyView = emptyView;
        // Home favorite rows and 7-day tags of the results: series fetched in the background, redraw when loaded.
        _homeFavorites = new HomeFavoritesSource(host, Redraw);
        _resultWeek = new WeekSeriesFetch(host, Redraw);
        _items = composition.CreateItemFactory(Redraw, replaceQuery, onRefreshSucceeded: () =>
        {
            _homeFavorites.Invalidate();
            _resultWeek.Invalidate();
        });
        _loading = new LoadingIndicator(host.Rates, setLoading);
    }

    /// <summary>First use: subscriptions, then the home view (v1 constructor). Later calls do nothing.</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0) return;

        // The page and the services share the process lifetime: these subscriptions cannot outlive the page.
        _host.Rates.SyncStateChanged += OnExternalChange;
        _host.FavoritesChanged += OnFavoritesChanged; // favorites, source, selection only (not every app write)
        _host.AdjustmentChanged += OnExternalChange; // fee or custom rates changed in the app
        Search(string.Empty);
    }

    /// <summary>New search text (v1 <c>UpdateSearchText</c>).</summary>
    public void Search(string? text)
    {
        // Reading the preferences below may raise FavoritesChanged on this thread (OnFavoritesChanged): this search
        // publishes its own rows, the handler then only refreshes the context.
        _searchDepth.Value++;
        try
        {
            // Default pair re-resolved at each query (preferences.json, then settings.json v1, then the region).
            PaletteContext context = _host.CreateContext();
            _lastContext = context;
            PaletteSearchTicket ticket = _session.Begin(text);
            PaletteIntent intent = PaletteInterpreter.Interpret(text, context, _host.Today);

            // xRate page: an amount without currency ("100") converts to the favorites (clipboard page: unchanged).
            if (_emptyView is null) intent = PaletteAmountOnly.ToFavorites(intent, _host.ReadFavorites(), context);

            // "112 eur = 120 usd" (paid = received): markup of the bank against the market rate.
            intent = BankMarkupReader.Apply(intent, text, context, _host.Today);

            switch (intent.Kind)
            {
                case PaletteIntentKind.Empty:
                    _loading.SetFetching(false);
                    ShowHome(ticket, context, allowFetch: true);
                    return;

                case PaletteIntentKind.Error:
                    _loading.SetFetching(false);
                    Publish(ticket.Generation, ConversionRowComposer.Error(intent, context), null, null); // ambiguity candidates
                    return;
            }

            PaletteRateSet? fresh = _host.Acquirer.TryFresh(intent, context);
            if (fresh is not null)
            {
                _loading.SetFetching(false);
                ShowResult(ticket.Generation, intent, context, fresh);
                return;
            }

            // Stale but complete cache: the result is shown at once with its age, then refreshed in the background
            // (same debounce and acquisition as below; the fresh result replaces these rows).
            PaletteRateSet? stale = _host.Acquirer.TryCached(intent, context);
            if (stale is not null)
            {
                ShowResult(ticket.Generation, intent, context, stale, refreshPending: true);
                _loading.SetFetching(true);
                _ = Task.Run(() => FetchAsync(ticket, intent, context, stale));
                return;
            }

            // While fetching, progress is shown through the page's IsLoading indicator (v1).
            Publish(ticket.Generation, ConversionRowComposer.Pending(intent, context), null, null);
            _loading.SetFetching(true);
            _ = Task.Run(() => FetchAsync(ticket, intent, context, shownFromCache: null));
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _loading.SetFetching(false); // no fetch left running: hide the progress indicator
            System.Diagnostics.Debug.WriteLine($"Search failed: {ex.Message}");
        }
        finally
        {
            _searchDepth.Value--;
        }
    }

    /// <summary>
    /// Redraws the current view from the latest known data and the last context, without network (sync state change,
    /// manual refresh, favorite edit; a favorites change refreshes the context first, <see cref="OnFavoritesChanged"/>).
    /// </summary>
    public void Redraw()
    {
        try
        {
            PaletteSearchTicket ticket = _session.Current();
            PaletteContext context = _lastContext ?? _host.CreateContext();
            ShownConversion? shown = _shown;

            if (PaletteInterpreter.Interpret(_session.CurrentText, context, _host.Today).Kind == PaletteIntentKind.Empty)
            {
                ShowHome(ticket, context, allowFetch: false);
            }
            else if (shown is not null && shown.Generation == ticket.Generation)
            {
                ShowResult(
                    ticket.Generation, shown.Intent, shown.Context, _host.Acquirer.RefreshFromCache(shown.Rates), shown.RefreshPending);
            }
            // Otherwise: an error row (nothing to update) or a search still computing (it publishes its own items).
        }
#pragma warning disable CA1031 // Called from sync events on any thread.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"View refresh failed: {ex.Message}");
        }

        _loading.Update();
    }

    /// <summary>Stops the external subscriptions and cancels the pending search (process end in practice).</summary>
    public void Dispose()
    {
        if (Volatile.Read(ref _started) == 1)
        {
            _host.Rates.SyncStateChanged -= OnExternalChange;
            _host.FavoritesChanged -= OnFavoritesChanged;
            _host.AdjustmentChanged -= OnExternalChange;
        }
        _session.Dispose();
    }

    private void OnExternalChange(object? sender, EventArgs e) => Redraw();

    /// <summary>
    /// Favorites or source changed in preferences.json: the default pair is resolved again (source → first favorite). On
    /// the home view a new pair is shown at once and its rate fetched when not cached; otherwise a plain redraw.
    /// </summary>
    private void OnFavoritesChanged(object? sender, EventArgs e)
    {
        try
        {
            PaletteContext context = _host.CreateContext();
            PaletteContext? previous = _lastContext;
            _lastContext = context;

            // Raised from inside Search (its own preferences read): the search publishes and fetches for itself.
            if (_searchDepth.Value > 0) return;

            bool pairChanged = previous is null
                || previous.DefaultSource != context.DefaultSource
                || previous.DefaultTarget != context.DefaultTarget;
            if (pairChanged
                && _emptyView is null
                && PaletteInterpreter.Interpret(_session.CurrentText, context, _host.Today).Kind == PaletteIntentKind.Empty)
            {
                ShowHome(_session.Current(), context, allowFetch: true);
                _loading.Update();
                return;
            }
        }
#pragma warning disable CA1031 // Raised on a thread-pool thread: logged, then the plain redraw.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Default pair refresh failed: {ex.Message}");
        }

        Redraw();
    }

    /// <param name="shownFromCache">Stale rates already shown (refresh in the background); null after a pending row.</param>
    private async Task FetchAsync(
        PaletteSearchTicket ticket, PaletteIntent intent, PaletteContext context, PaletteRateSet? shownFromCache)
    {
        try
        {
            if (!await _session.DebounceAsync(ticket).ConfigureAwait(false)) return;

            PaletteRateSet rates = await _host.Acquirer.AcquireAsync(intent, context, ticket.Token).ConfigureAwait(false);
            if (ticket.Token.IsCancellationRequested) return;

            // Fresh rates, or the cache with its Offline / Update failed badge: the "updating…" tag goes away.
            ShowResult(ticket.Generation, intent, context, rates);
        }
        catch (OperationCanceledException)
        {
        }
#pragma warning disable CA1031 // Background task: logged, never rethrown.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Conversion fetch failed: {ex.Message}");
            if (shownFromCache is not null && !ticket.Token.IsCancellationRequested)
            {
                ShowCachedWithoutRefresh(ticket.Generation, intent, context, shownFromCache);
            }
        }
        finally
        {
            // A newer search owns the indicator once this one is cancelled (v1).
            if (!ticket.Token.IsCancellationRequested) _loading.SetFetching(false);
        }
    }

    /// <summary>
    /// Home rows: "Enter Amount...", the favorite pairs (default source → each favorite, 7-day tag) or, without
    /// favorite pair, the default pair rate (v1), from the cache; examples and links; silent fetch if a rate is stale or missing.
    /// </summary>
    private void ShowHome(PaletteSearchTicket ticket, PaletteContext context, bool allowFetch)
    {
        if (_emptyView is not null)
        {
            Publish(ticket.Generation, _emptyView(context), null, null);
            return;
        }

        string from = context.DefaultSource.Value;
        string to = context.DefaultTarget.Value;
        ConversionResult? cache = _host.Rates.GetCachedConversion(from, to);
        double? rate = cache?.Rates is { Length: > 0 } rates ? rates[0].Rate : null;

        // Favorite pairs in place of the default pair rate (kept without favorite pair).
        IReadOnlyList<PaletteRow> favoriteRows = _homeFavorites.Build(context, out bool favoritesNeedFetch);
        IReadOnlyList<PaletteRow> home = HomeFavoritesComposer.Apply(ConversionRowComposer.Home(context, rate), favoriteRows);

        // Links to the new pages after the home rows.
        // Sections (Favorites, Examples, Tools) over the same rows.
        Publish(
            ticket.Generation,
            HomeSectionsComposer.Apply(HomeLinksComposer.Apply(home, context), context),
            cache,
            null);

        if (allowFetch && (cache is null || cache.IsStale || favoritesNeedFetch))
        {
            FetchHomeSilently(ticket, context, from, to);
        }
    }

    private void FetchHomeSilently(PaletteSearchTicket ticket, PaletteContext context, string from, string to)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                ConversionResult? result = await _host.Rates.GetConversionAsync(from, to).WaitAsync(ticket.Token).ConfigureAwait(false);
                // Favorite pairs: one cache refresh, then the pairs it lacks (failures logged, the default pair still shows).
                bool favoritesFetched = await FetchHomeFavoritesAsync(context, ticket.Token).ConfigureAwait(false);
                if (!ticket.Token.IsCancellationRequested && (result is not null || favoritesFetched))
                {
                    // No new fetch from here: a still-stale cache (offline) would otherwise loop (v1).
                    ShowHome(ticket, _host.CreateContext(), allowFetch: false);
                }
            }
            catch (OperationCanceledException)
            {
            }
#pragma warning disable CA1031 // Background task: logged, never rethrown.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                System.Diagnostics.Debug.WriteLine($"Default rate fetch failed: {ex.Message}");
            }
        });
    }

    /// <summary>Rates of the home favorite pairs (<see cref="HomeFavoritesSource.FetchMissingAsync"/>); false when it failed.</summary>
    private async Task<bool> FetchHomeFavoritesAsync(PaletteContext context, CancellationToken ct)
    {
        try
        {
            await _homeFavorites.FetchMissingAsync(context, ct).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // Background task: logged, the home shows what is known.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Favorite rates fetch failed: {ex.Message}");
            return false;
        }
    }

    /// <summary>Failed background refresh: the cached result stays, without the "updating…" tag. Never throws.</summary>
    private void ShowCachedWithoutRefresh(int generation, PaletteIntent intent, PaletteContext context, PaletteRateSet shown)
    {
        try
        {
            ShowResult(generation, intent, context, _host.Acquirer.RefreshFromCache(shown));
        }
#pragma warning disable CA1031 // Background task: logged, never rethrown.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Cached result redraw failed: {ex.Message}");
        }
    }

    /// <param name="refreshPending">
    /// Shown from a stale cache while a background refresh runs: "Cached … · updating…" tag while the rates stay stale.
    /// </param>
    private void ShowResult(int generation, PaletteIntent intent, PaletteContext context, PaletteRateSet rates, bool refreshPending = false)
    {
        IReadOnlyList<PaletteRow> rows;
        if (intent.BankMarkup is not null)
        {
            // Bank markup: plain market rate, no fee nor custom rate (same computation as the root fallback).
            rows = AdjustedResult.ComputeBankMarkup(intent, context, rates).Rows;
        }
        else
        {
            PaletteFavoritesState favorites = _host.ReadFavorites();
            // Fee and custom rates re-read on each result and redraw (preferences.json may have changed since the search).
            // History and Swap currencies on the result and rate rows of each single pair.
            AdjustedResult result = AdjustedResult.Compute(intent, context, rates, _host.ReadAdjustment(), favorites, withPairActions: true);
            rows = result.Rows;
            // 7-day tag of each converted pair (current rates only), shown once its series is loaded.
            if (rates.AsOf is null) rows = WithWeekTrend(rows, context);
        }
        if (refreshPending) rows = StaleRatesMarker.Apply(rows, rates.Sync, DateTime.UtcNow, context);
        Publish(generation, rows, rates.Sync, new ShownConversion(generation, intent, context, rates, refreshPending));
    }

    /// <summary>Result rows with the 7-day tags of <see cref="ResultTrendComposer"/> when their series are loaded.</summary>
    private IReadOnlyList<PaletteRow> WithWeekTrend(IReadOnlyList<PaletteRow> rows, PaletteContext context)
    {
        if (ResultTrendComposer.SeriesRequest(rows, context) is not { } request) return rows;
        IReadOnlyDictionary<string, RateSeries>? series = _resultWeek.Get(request.Source, request.Quotes);
        return series is null ? rows : ResultTrendComposer.Apply(rows, series, context);
    }

    /// <summary>
    /// Maps <paramref name="rows"/> to items, with a header before each section (<see cref="SectionHeaders"/>), and
    /// publishes them if <paramref name="generation"/> is current.
    /// </summary>
    private void Publish(int generation, IReadOnlyList<PaletteRow> rows, ConversionResult? sync, ShownConversion? shown)
    {
        rows = WithSuggestions(rows);
        IListItem[] items = SectionHeaders.Build(rows, row => _items.Create(row, sync));

        if (_session.TryPublish(generation, () =>
        {
            _setItems(items);
            _shown = shown;
        }))
        {
            // Raised outside the lock: the host may call GetItems back synchronously.
            _raiseItemsChanged(items.Length);
        }
    }

    /// <summary>
    /// Search box suggestions of the xRate page (<see cref="QueryCompletion"/>: last currency code
    /// completed); the clipboard page keeps its rows as they are. A text that is no longer current is harmless: its
    /// rows are not published (<see cref="PaletteSearchSession.TryPublish"/>).
    /// </summary>
    private IReadOnlyList<PaletteRow> WithSuggestions(IReadOnlyList<PaletteRow> rows)
    {
        if (_emptyView is not null) return rows;

        try
        {
            string text = _session.CurrentText;
            // Only when there is a word to complete; favorites from memory (already read by Search / ShowResult, no file check).
            bool empty = string.IsNullOrWhiteSpace(text);
            IReadOnlyList<CurrencyCode> favorites = empty ? [] : _host.PeekFavorites()?.Favorites ?? [];
            IReadOnlyList<CurrencyInfo> catalog = empty ? [] : _host.Catalog.All;
            return QueryCompletion.Apply(rows, text, favorites, catalog);
        }
#pragma warning disable CA1031 // Suggestions are optional: the rows are published without them.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Search suggestions failed: {ex.Message}");
            return rows;
        }
    }
}
