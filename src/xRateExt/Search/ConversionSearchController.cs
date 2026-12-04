using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using xRate.Core.Models;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using xRateExt.Hosting;
using xRateExt.Items;

namespace xRateExt.Search;

/// <summary>
/// Query pipeline of the main "xRate" page: interpretation (shared parser, v1 fallback), fresh cache shown at once,
/// otherwise pending row, 400 ms debounce and rates acquisition, then result rows; home view with a silent refresh
/// of the default pair; redraw on sync or favorites changes. Items are handed to the page through callbacks.
/// </summary>
/// <remarks>
/// Every publication goes through <see cref="PaletteSearchSession.TryPublish"/>: a computation whose generation is no
/// longer current never overwrites the result of a newer search (v1 N4). No method throws (COM callers).
/// Phase 7b: a dated query ("… on 2024-03-01") gets dated rates only (a redraw never swaps them for current ones);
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

    // Written under the session lock (TryPublish), read without it.
    private volatile ShownConversion? _shown;
    private volatile PaletteContext? _lastContext;
    private int _started;

    /// <param name="setItems">Stores the items of the page (called under the session lock, must not call back).</param>
    /// <param name="raiseItemsChanged">Notifies the host (called outside the lock).</param>
    /// <param name="setLoading">Sets the page <c>IsLoading</c>.</param>
    /// <param name="replaceQuery">Replaces the search text of the page ("Swap currencies", Lot E E4); null: no-op.</param>
    /// <param name="emptyView">
    /// Rows of an empty query instead of the home view (Lot E E8, clipboard page; no default pair fetch); null: home view
    /// followed by the Lot E links.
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
        _items = composition.CreateItemFactory(Redraw, replaceQuery);
        _loading = new LoadingIndicator(host.Rates, setLoading);
    }

    /// <summary>First use: subscriptions, then the home view (v1 constructor). Later calls do nothing.</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0) return;

        // The page and the services share the process lifetime: these subscriptions cannot outlive the page.
        _host.Rates.SyncStateChanged += OnExternalChange;
        _host.FavoritesChanged += OnExternalChange; // favorites, source, selection only (not every app write)
        _host.AdjustmentChanged += OnExternalChange; // fee or custom rates changed in the app (phase 7b)
        Search(string.Empty);
    }

    /// <summary>New search text (v1 <c>UpdateSearchText</c>).</summary>
    public void Search(string? text)
    {
        try
        {
            PaletteContext context = _host.CreateContext(); // settings.json re-read at each query (v1 N13)
            _lastContext = context;
            PaletteSearchTicket ticket = _session.Begin(text);
            PaletteIntent intent = PaletteInterpreter.Interpret(text, context, _host.Today);

            switch (intent.Kind)
            {
                case PaletteIntentKind.Empty:
                    _loading.SetFetching(false);
                    ShowHome(ticket, context, allowFetch: true);
                    return;

                case PaletteIntentKind.Error:
                    _loading.SetFetching(false);
                    Publish(ticket.Generation, ConversionRowComposer.Error(intent, context), null, null); // phase 11 V11: ambiguity candidates
                    return;
            }

            PaletteRateSet? fresh = _host.Acquirer.TryFresh(intent, context);
            if (fresh is not null)
            {
                _loading.SetFetching(false);
                ShowResult(ticket.Generation, intent, context, fresh);
                return;
            }

            // While fetching, progress is shown through the page's IsLoading indicator (v1).
            Publish(ticket.Generation, ConversionRowComposer.Pending(intent, context), null, null);
            _loading.SetFetching(true);
            _ = Task.Run(() => FetchAsync(ticket, intent, context));
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _loading.SetFetching(false); // no fetch left running: hide the progress indicator
            System.Diagnostics.Debug.WriteLine($"Search failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Redraws the current view from the latest known data, without network nor settings re-read
    /// (sync state change, favorites change, manual refresh, favorite edit).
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
                ShowResult(ticket.Generation, shown.Intent, shown.Context, _host.Acquirer.RefreshFromCache(shown.Rates));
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
            _host.FavoritesChanged -= OnExternalChange;
            _host.AdjustmentChanged -= OnExternalChange;
        }
        _session.Dispose();
    }

    private void OnExternalChange(object? sender, EventArgs e) => Redraw();

    private async Task FetchAsync(PaletteSearchTicket ticket, PaletteIntent intent, PaletteContext context)
    {
        try
        {
            if (!await _session.DebounceAsync(ticket).ConfigureAwait(false)) return;

            PaletteRateSet rates = await _host.Acquirer.AcquireAsync(intent, context, ticket.Token).ConfigureAwait(false);
            if (ticket.Token.IsCancellationRequested) return;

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
        }
        finally
        {
            // A newer search owns the indicator once this one is cancelled (v1).
            if (!ticket.Token.IsCancellationRequested) _loading.SetFetching(false);
        }
    }

    /// <summary>Home rows: "Enter Amount...", default pair rate from the cache, "Favorites"; silent fetch if stale (v1).</summary>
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

        // Lot E: links to the new pages after the v1 home rows (unchanged).
        Publish(ticket.Generation, HomeLinksComposer.Apply(ConversionRowComposer.Home(context, rate), context), cache, null);

        if (allowFetch && (cache is null || cache.IsStale))
        {
            FetchHomeSilently(ticket, from, to);
        }
    }

    private void FetchHomeSilently(PaletteSearchTicket ticket, string from, string to)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                ConversionResult? result = await _host.Rates.GetConversionAsync(from, to).WaitAsync(ticket.Token).ConfigureAwait(false);
                if (!ticket.Token.IsCancellationRequested && result is not null)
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

    private void ShowResult(int generation, PaletteIntent intent, PaletteContext context, PaletteRateSet rates)
    {
        PaletteFavoritesState favorites = _host.ReadFavorites();
        // Fee and custom rates re-read on each result and redraw (preferences.json may have changed since the search).
        AdjustedResult result = AdjustedResult.Compute(intent, context, rates, _host.ReadAdjustment(), favorites);
        // Lot E (E2, E4): History and Swap currencies on the result and rate rows of a single pair.
        IReadOnlyList<PaletteRow> rows = PairResultActions.Apply(result.Rows, intent, result.Computation, context);
        Publish(generation, rows, rates.Sync, new ShownConversion(generation, intent, context, rates));
    }

    /// <summary>Maps <paramref name="rows"/> to items and publishes them if <paramref name="generation"/> is current.</summary>
    private void Publish(int generation, IReadOnlyList<PaletteRow> rows, ConversionResult? sync, ShownConversion? shown)
    {
        var items = new IListItem[rows.Count];
        for (int i = 0; i < rows.Count; i++) items[i] = _items.Create(rows[i], sync);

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
}
