using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.History;
using xRateExt.Helpers;
using xRateExt.Hosting;
using xRateExt.Items;

namespace xRateExt.Pages;

/// <summary>
/// History of one pair, one row per range (<see cref="HistoryRowComposer"/>: every <see cref="HistoryRange"/>
/// value, no exhaustive list). The series are loaded in the background on first display (shared history cache of
/// <see cref="IHistoryService"/>, Frankfurter when missing), in the order of <see cref="HistoryLoadPlan"/>, each row
/// redrawn as its series arrives. Read only.
/// </summary>
internal sealed partial class HistoryPage : ListPage
{
    private readonly PaletteHost _host;
    private readonly PaletteComposition _composition;
    private readonly CurrencyCode _base;
    private readonly CurrencyCode _quote;
    private readonly object _gate = new();
    private readonly ConcurrentDictionary<HistoryRange, RateSeries?> _series = new();
    private ListItemFactory? _factory;
    private volatile IListItem[] _items = [];
    private int _started;

    public HistoryPage(PaletteHost host, PaletteComposition composition, CurrencyCode @base, CurrencyCode quote)
    {
        _host = host;
        _composition = composition;
        _base = @base;
        _quote = quote;

        // One page per pair: the pair in the Id keeps two history pages distinct for the host.
        this.Id = $"{ExtensionIdentity.HistoryCommandId}.{@base.Value}.{quote.Value}";
        this.Name = host.Texts.History;
        this.Title = $"{host.Texts.History} · {@base.Value}/{quote.Value}";
        this.Icon = new IconInfo("\uE9D2");
        this.AccentColor = BrandAccent.Color;
        // No search match: sentence, hint and "Refresh rates" (rates service built on first Enter only).
        this.EmptyContent = EmptyContentFactory.Create(
            PaletteEmptyStates.History(host.Texts), () => new RefreshRatesCommand(host.Rates, Redraw, host.Texts), host.Texts);
    }

    public override IListItem[] GetItems()
    {
        try
        {
            if (Interlocked.Exchange(ref _started, 1) == 0) Start();
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"History page start failed: {ex.Message}");
        }
        return _items;
    }

    /// <summary>
    /// First display (once): first rows ("Loading…") for this very <see cref="GetItems"/>, without notifying the host
    /// (never RaiseItemsChanged nor IsLoading during GetItems), then the loads in the background.
    /// </summary>
    private void Start()
    {
        lock (_gate) _factory = _composition.CreateItemFactory(Redraw);
        HistoryLoadPlan plan = HistoryLoadPlan.Of(HistoryRowComposer.Ranges(_host.Today));
        Rebuild();
        if (plan.Count == 0) return;

        IHistoryService history = _host.Services.History;
        _ = Task.Run(() => LoadAllAsync(history, plan));
    }

    /// <summary>
    /// Year, then the shorter ranges from the cache it filled; side by side, Max then FiveYears. Two
    /// requests at a time at most, instead of one request and one cache write per range at once.
    /// </summary>
    private async Task LoadAllAsync(IHistoryService history, HistoryLoadPlan plan)
    {
        SetLoading(true);
        try
        {
            await Task.WhenAll(LoadInOrderAsync(history, plan.YearChain), LoadInOrderAsync(history, plan.LongChain)).ConfigureAwait(false);
        }
        finally
        {
            SetLoading(false);
        }
    }

    private async Task LoadInOrderAsync(IHistoryService history, IReadOnlyList<HistoryRange> ranges)
    {
        foreach (HistoryRange range in ranges) await LoadAsync(history, range).ConfigureAwait(false);
    }

    /// <summary>Loads one range, then redraws. Never throws.</summary>
    private async Task LoadAsync(IHistoryService history, HistoryRange range)
    {
        RateSeries? series = null;
        try
        {
            series = await history.GetSeriesAsync(_base, _quote, range, CancellationToken.None).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Background task: a failed range reads "History unavailable".
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"History {range} failed: {ex.Message}");
        }

        _series[range] = series;
        Redraw();
    }

    private void SetLoading(bool loading)
    {
        try
        {
            if (IsLoading != loading) IsLoading = loading;
        }
#pragma warning disable CA1031 // Background task: the indicator only.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"History loading indicator failed: {ex.Message}");
        }
    }

    /// <summary>Rebuilds the rows from the series loaded so far, then notifies the host (background and commands only).</summary>
    private void Redraw()
    {
        if (Rebuild() is { } count) RaiseItemsChanged(count);
    }

    /// <summary>Rebuilds the rows from the series loaded so far, without notifying; their count, null on failure.</summary>
    private int? Rebuild()
    {
        try
        {
            lock (_gate)
            {
                if (_factory is null) return null;
                PaletteContext context = _host.CreateContext();
                var snapshot = new Dictionary<HistoryRange, RateSeries?>(_series);
                IReadOnlyList<PaletteRow> rows = HistoryRowComposer.Build(_base, _quote, snapshot, context, _host.Today);

                var items = new IListItem[rows.Count];
                for (int i = 0; i < rows.Count; i++) items[i] = _factory.Create(rows[i]);
                _items = items;
                return items.Length;
            }
        }
#pragma warning disable CA1031 // Called from GetItems and background tasks.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"History redraw failed: {ex.Message}");
            return null;
        }
    }
}
