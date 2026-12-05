using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Dock;
using xRateExt.Commands;
using xRateExt.Helpers;
using xRateExt.Hosting;
using xRateExt.Items;

namespace xRateExt.Dock;

/// <summary>
/// Dock of PowerToys 0.97+ (<see cref="CommandProvider.GetDockBands"/>, never called by an older host): the favorites
/// ticker band ("EUR/USD" / "1.0834 ▲0.42 %", round flag of the quote, <see cref="DockTicker"/>) and the pinned pair
/// items (<see cref="DockPairIds"/>, unit rate and day change, no amount). Rates come from the cache only; the day change
/// from the recent series fetched in the background (once per day and favorites list). Rebuilt when the cache or the
/// favorites change. Never throws: a failure keeps the previous items.
/// </summary>
internal sealed class FavoritesDockBand
{
    private const string FallbackGlyph = "\uE8EF"; // Calculator

    private readonly PaletteHost _host;
    private readonly object _gate = new();
    private readonly LatestKeyFetch<IReadOnlyDictionary<string, RateSeries>> _series = new();
    private readonly Dictionary<string, CommandItem> _pinned = new(StringComparer.Ordinal);
    private WrappedDockItem? _band;
    private bool _subscribed;

    public FavoritesDockBand(PaletteHost host)
    {
        _host = host;
    }

    /// <summary>The ticker band (built on first call, then kept up to date).</summary>
    public ICommandItem Band
    {
        get
        {
            lock (_gate)
            {
                if (_band is null)
                {
                    _band = new WrappedDockItem(SafeItems(), ExtensionIdentity.DockBandId, _host.Texts.DockBandTitle);
                    Subscribe();
                }
                return _band;
            }
        }
    }

    /// <summary>Pinned pair item of <paramref name="id"/> (same instance for an id, kept up to date); null for another id.</summary>
    public ICommandItem? PinnedPair(string? id)
    {
        if (!DockPairIds.TryParse(id, out CurrencyCode from, out CurrencyCode to)) return null;
        lock (_gate)
        {
            if (!_pinned.TryGetValue(id, out CommandItem? item))
            {
                item = new CommandItem(PairCommand(from, to));
                Fill(item, Entry(from, to, CurrentSeries()), to);
                _pinned[id] = item;
                Subscribe();
            }
            return item;
        }
    }

    /// <summary>Command of a pinned pair id (open the pair in the app); null for another id.</summary>
    public ICommand? PairCommand(string? id) =>
        DockPairIds.TryParse(id, out CurrencyCode from, out CurrencyCode to) ? PairCommand(from, to) : null;

    private OpenPairCommand PairCommand(CurrencyCode from, CurrencyCode to) =>
        new(DockTicker.Title(from, to), from, to, _host.Texts) { Id = DockPairIds.Of(from, to) };

    /// <summary>Cache or favorites changed: new band items and pinned values.</summary>
    private void Rebuild()
    {
        try
        {
            lock (_gate)
            {
                if (_band is not null) _band.Items = SafeItems();
                IReadOnlyDictionary<string, RateSeries>? series = CurrentSeries();
                foreach (CommandItem item in _pinned.Values)
                {
                    if (DockPairIds.TryParse(item.Command?.Id, out CurrencyCode from, out CurrencyCode to)) Fill(item, Entry(from, to, series), to);
                }
            }
        }
#pragma warning disable CA1031 // Background event: the previous items stay.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Dock rebuild failed: {ex.Message}");
        }
    }

    private IListItem[] SafeItems()
    {
        try
        {
            PaletteFavoritesState favorites = _host.ReadFavorites();
            IReadOnlyList<DockTickerEntry> entries = DockTicker.Entries(favorites, CachedRate, SeriesOf(favorites), Culture);
            var items = new IListItem[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                var item = new ListItem(PairCommand(entries[i].From, entries[i].To));
                Fill(item, entries[i], entries[i].To);
                items[i] = item;
            }
            return items;
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Dock items failed: {ex.Message}");
            return _band?.Items ?? [];
        }
    }

    private DockTickerEntry Entry(CurrencyCode from, CurrencyCode to, IReadOnlyDictionary<string, RateSeries>? series)
    {
        // The recent series are those of the favorites source: other pinned pairs show the rate alone.
        RateSeries? pairSeries = series is not null && series.TryGetValue(to.Value, out RateSeries? s) && s.Base == from ? s : null;
        return DockTicker.Entry(from, to, CachedRate(from.Value, to.Value), pairSeries, Culture);
    }

    private static void Fill(CommandItem item, DockTickerEntry entry, CurrencyCode quote)
    {
        item.Title = entry.Title;
        item.Subtitle = entry.Value;
        item.Icon = CurrencyIconProvider.Resolve(quote.Value, entry.Title, FallbackGlyph).Icon;
    }

    /// <summary>Recent series of the favorites (background fetch, once per day, source and list); null meanwhile.</summary>
    private IReadOnlyDictionary<string, RateSeries>? SeriesOf(PaletteFavoritesState favorites)
    {
        if (!favorites.Available || favorites.Source.IsEmpty) return null;
        IReadOnlyList<CurrencyCode> quotes = DockTicker.Quotes(favorites);
        if (quotes.Count == 0) return null;

        CurrencyCode source = favorites.Source;
        IHistoryService history = _host.Services.History;
        string key = string.Create(CultureInfo.InvariantCulture, $"{_host.Today:yyyy-MM-dd}|{source.Value}|{string.Join(',', quotes.Select(q => q.Value))}");
        return _series.Get(
            key,
            async ct => await history.GetSparklinesAsync(source, [.. quotes], ct).ConfigureAwait(false),
            Rebuild,
            out _);
    }

    private IReadOnlyDictionary<string, RateSeries>? CurrentSeries()
    {
        try
        {
            return SeriesOf(_host.ReadFavorites());
        }
#pragma warning disable CA1031 // The pinned pairs then show the rate alone.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }

    private double? CachedRate(string from, string to) =>
        _host.Rates.GetCachedConversion(from, to)?.Rates is { Length: > 0 } rates ? rates[0].Rate : null;

    private CultureInfo Culture => _host.CreateContext().Culture;

    /// <summary>Redraws on cache sync and favorites edits (page and services share the process lifetime).</summary>
    private void Subscribe()
    {
        if (_subscribed) return;
        _subscribed = true;
        try
        {
            _host.Rates.SyncStateChanged += OnChanged;
            _host.FavoritesChanged += OnChanged;
        }
#pragma warning disable CA1031 // No live update then; the values of the first build stay.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Dock subscription failed: {ex.Message}");
        }
    }

    private void OnChanged(object? sender, EventArgs e) => Rebuild();
}
