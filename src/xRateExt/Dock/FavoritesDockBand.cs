using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Models;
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
/// items (<see cref="DockPairIds"/>, unit rate and day change, no amount). Cache only, never any network: rates from the
/// shared cache (re-read when the app or the page refreshed it), the day change from the recent series already in the
/// local history cache (<see cref="IHistoryCacheReader"/>, read in the background once per day and favorites list, again
/// after a successful refresh). Rebuilt when the cache or the favorites change; values are computed under the lock, the
/// Toolkit objects are updated outside it. Never throws: a failure keeps the previous items. Right-click on a pair:
/// "Copy rate" / "Copy sentence" (<see cref="DockCopyActions"/>, decimal separator of the copies); the face is unchanged.
/// </summary>
internal sealed class FavoritesDockBand
{
    private const string FallbackGlyph = ""; // Calculator
    private static readonly PaletteFavoritesState NoFavorites = new(false, default, [], 0);

    private readonly PaletteHost _host;
    private readonly object _gate = new(); // _band, _pinned, _buildSeq
    private readonly object _applyGate = new(); // order of the Toolkit updates (never taken while holding _gate)
    private readonly LatestKeyFetch<IReadOnlyDictionary<string, RateSeries>> _series = new();
    private readonly Dictionary<string, CommandItem> _pinned = new(StringComparer.Ordinal);
    private WrappedDockItem? _band;
    private long _buildSeq; // guarded by _gate
    private long _appliedSeq; // guarded by _applyGate
    private int _subscribed;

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
                if (_band is not null) return _band;
            }

            Snapshot snapshot = ReadSnapshot();
            IListItem[] items = snapshot.Favorites is { } favorites ? CreateItems(BandEntries(favorites, snapshot), snapshot) : [];
            WrappedDockItem band;
            lock (_gate)
            {
                _band ??= new WrappedDockItem(items, ExtensionIdentity.DockBandId, _host.Texts.DockBandTitle);
                band = _band;
            }
            Subscribe();
            return band;
        }
    }

    /// <summary>Pinned pair item of <paramref name="id"/> (same instance for an id, kept up to date); null for another id.</summary>
    public ICommandItem? PinnedPair(string? id)
    {
        if (!DockPairIds.TryParse(id, out CurrencyCode from, out CurrencyCode to)) return null;
        lock (_gate)
        {
            if (_pinned.TryGetValue(id, out CommandItem? known)) return known;
        }

        Snapshot snapshot = ReadSnapshot();
        var item = new CommandItem(PairCommand(from, to));
        Fill(item, Entry(from, to, snapshot), snapshot);
        CommandItem result;
        lock (_gate)
        {
            if (!_pinned.TryGetValue(id, out CommandItem? existing))
            {
                _pinned[id] = item;
                existing = item;
            }
            result = existing;
        }
        Subscribe();
        return result;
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
            // The app or the extension page may have refreshed rates_all.json: re-read it (no network).
            _host.Rates.ReloadCacheIfFileChanged();
            Snapshot snapshot = ReadSnapshot(); // files read once, outside the lock

            WrappedDockItem? band;
            IReadOnlyList<DockTickerEntry>? bandEntries = null;
            var pinned = new List<(CommandItem Item, DockTickerEntry Entry)>();
            long seq;
            lock (_gate)
            {
                band = _band;
                if (band is not null && snapshot.Favorites is { } favorites) bandEntries = SafeBandEntries(favorites, snapshot);
                foreach (CommandItem item in _pinned.Values)
                {
                    if (DockPairIds.TryParse(item.Command?.Id, out CurrencyCode from, out CurrencyCode to))
                    {
                        pinned.Add((item, Entry(from, to, snapshot)));
                    }
                }
                seq = ++_buildSeq;
            }

            // Toolkit updates notify the host: outside _gate, in build order (an older build never overwrites a newer one).
            lock (_applyGate)
            {
                if (seq < _appliedSeq) return;
                _appliedSeq = seq;
                if (band is not null && bandEntries is not null) band.Items = CreateItems(bandEntries, snapshot);
                foreach ((CommandItem item, DockTickerEntry entry) in pinned) Fill(item, entry, snapshot);
            }
        }
#pragma warning disable CA1031 // Background event: the previous items stay.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Dock rebuild failed: {ex.Message}");
        }
    }

    /// <summary>Favorites (null when unreadable: the band keeps its items), culture and recent series, read once.</summary>
    private Snapshot ReadSnapshot()
    {
        PaletteFavoritesState? favorites;
        try
        {
            favorites = _host.ReadFavorites();
        }
#pragma warning disable CA1031 // The band keeps its items; pinned pairs show the rate alone.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Dock favorites failed: {ex.Message}");
            favorites = null;
        }

        CultureInfo culture;
        CultureInfo copyCulture;
        try
        {
            PaletteContext context = _host.CreateContext();
            culture = context.Culture;
            copyCulture = context.CopyCulture;
        }
#pragma warning disable CA1031 // Windows culture then.
        catch (Exception)
#pragma warning restore CA1031
        {
            culture = CultureInfo.CurrentCulture;
            copyCulture = culture;
        }

        return new Snapshot(favorites, culture, SeriesOf(favorites ?? NoFavorites)) { CopyCulture = copyCulture };
    }

    private IReadOnlyList<DockTickerEntry>? SafeBandEntries(PaletteFavoritesState favorites, Snapshot snapshot)
    {
        try
        {
            return BandEntries(favorites, snapshot);
        }
#pragma warning disable CA1031 // The band keeps its items.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Dock items failed: {ex.Message}");
            return null;
        }
    }

    private IReadOnlyList<DockTickerEntry> BandEntries(PaletteFavoritesState favorites, Snapshot snapshot) =>
        DockTicker.Entries(favorites, CachedRate, snapshot.Series, snapshot.Culture);

    private IListItem[] CreateItems(IReadOnlyList<DockTickerEntry> entries, Snapshot snapshot)
    {
        var items = new IListItem[entries.Count];
        for (int i = 0; i < entries.Count; i++)
        {
            var item = new ListItem(PairCommand(entries[i].From, entries[i].To));
            Fill(item, entries[i], snapshot);
            items[i] = item;
        }
        return items;
    }

    private DockTickerEntry Entry(CurrencyCode from, CurrencyCode to, Snapshot snapshot)
    {
        // The recent series are those of the favorites source: other pinned pairs show the rate alone.
        IReadOnlyDictionary<string, RateSeries>? series = snapshot.Series;
        RateSeries? pairSeries = series is not null && series.TryGetValue(to.Value, out RateSeries? s) && s.Base == from ? s : null;
        return DockTicker.Entry(from, to, CachedRate(from.Value, to.Value), pairSeries, snapshot.Culture);
    }

    private void Fill(CommandItem item, DockTickerEntry entry, Snapshot snapshot)
    {
        item.Title = entry.Title;
        item.Subtitle = entry.Value;
        item.Icon = CurrencyIconProvider.Resolve(entry.To.Value, entry.Title, FallbackGlyph).Icon;
        item.MoreCommands = CopyMenu(entry, snapshot);
    }

    /// <summary>Right-click menu: "Copy rate" and "Copy sentence" (<see cref="DockCopyActions"/>), empty without a rate.</summary>
    private IContextItem[] CopyMenu(DockTickerEntry entry, Snapshot snapshot)
    {
        IPaletteTexts texts = _host.Texts;
        IReadOnlyList<PaletteAction> actions = DockCopyActions.For(entry, texts, snapshot.Culture, snapshot.CopyCulture);
        var menu = new IContextItem[actions.Count];
        for (int i = 0; i < actions.Count; i++)
        {
            menu[i] = new CommandContextItem(PaletteCommandFactory.Copy(actions[i].Name, actions[i].Text, texts));
        }
        return menu;
    }

    /// <summary>
    /// Recent series of the favorites from the local history cache only (read in the background, once per day, source
    /// and list, again after a successful refresh); null meanwhile or without a cache reader.
    /// </summary>
    private IReadOnlyDictionary<string, RateSeries>? SeriesOf(PaletteFavoritesState favorites)
    {
        try
        {
            if (!favorites.Available || favorites.Source.IsEmpty) return null;
            IReadOnlyList<CurrencyCode> quotes = DockTicker.Quotes(favorites);
            if (quotes.Count == 0) return null;
            if (_host.Services.History is not IHistoryCacheReader cache) return null;

            CurrencyCode source = favorites.Source;
            string key = string.Create(CultureInfo.InvariantCulture, $"{_host.Today:yyyy-MM-dd}|{source.Value}|{string.Join(',', quotes.Select(q => q.Value))}");
            return _series.Get(
                key,
                _ => Task.FromResult<IReadOnlyDictionary<string, RateSeries>?>(cache.ReadCachedSparklines(source, [.. quotes])),
                Rebuild,
                out _);
        }
#pragma warning disable CA1031 // The pairs then show the rate alone.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Dock series failed: {ex.Message}");
            return null;
        }
    }

    private double? CachedRate(string from, string to) =>
        _host.Rates.GetCachedConversion(from, to)?.Rates is { Length: > 0 } rates ? rates[0].Rate : null;

    /// <summary>Redraws on cache sync and favorites edits (page and services share the process lifetime).</summary>
    private void Subscribe()
    {
        if (Interlocked.Exchange(ref _subscribed, 1) != 0) return;
        try
        {
            _host.Rates.SyncStateChanged += OnSyncStateChanged;
            _host.FavoritesChanged += OnFavoritesChanged;
        }
#pragma warning disable CA1031 // No live update then; the values of the first build stay.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Dock subscription failed: {ex.Message}");
        }
    }

    private void OnSyncStateChanged(object? sender, EventArgs e)
    {
        try
        {
            // After a successful refresh the local history may be newer too: read the series again (an empty or
            // offline result is retried).
            if (!_host.Rates.IsSyncing && _host.Rates.LastSyncStatus == SyncStatus.Ok) _series.Invalidate();
        }
#pragma warning disable CA1031 // Background event.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Dock sync event failed: {ex.Message}");
        }
        Rebuild();
    }

    private void OnFavoritesChanged(object? sender, EventArgs e) => Rebuild();

    /// <param name="Favorites">Favorites state; null when it could not be read.</param>
    /// <param name="Culture">Culture of the numbers.</param>
    /// <param name="Series">Recent series per quote code, from the favorites source; null when not loaded.</param>
    private sealed record Snapshot(PaletteFavoritesState? Favorites, CultureInfo Culture, IReadOnlyDictionary<string, RateSeries>? Series)
    {
        /// <summary>Culture of the copies of the right-click menu (decimal separator of the copies).</summary>
        public required CultureInfo CopyCulture { get; init; }
    }
}
