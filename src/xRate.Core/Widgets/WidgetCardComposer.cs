using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Core.Text;

namespace xRate.Core.Widgets;

/// <summary>
/// Data JSON of the widget cards: source and favorites from the preferences (only the rows fitting the size),
/// rates of the shared cache (amount 1, no network call), 7-day sparklines of <see cref="IHistoryService"/>,
/// then <see cref="WidgetDataBuilder"/>. A failure of the history or of the refresh only removes the
/// sparklines or keeps the old rates; only a canceled token throws.
/// </summary>
public sealed class WidgetCardComposer : IWidgetCardComposer
{
    /// <summary>Age of the shared cache beyond which <c>refreshIfStale</c> refreshes it.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromHours(1);

    private static readonly CurrencyCode DefaultSource = CurrencyCode.Parse("EUR");

    private readonly IPreferencesService _preferences;
    private readonly IRatesService _rates;
    private readonly IHistoryService _history;
    private readonly ICurrencyCatalog _catalog;
    private readonly TimeProvider _time;
    private readonly WidgetTexts _texts;
    private readonly TimeZoneInfo _zone;
    private readonly Func<CultureInfo> _culture;

    /// <param name="time">Clock; <see cref="TimeProvider.System"/> by default.</param>
    /// <param name="texts">Card texts; <see cref="WidgetTexts.English"/> by default.</param>
    public WidgetCardComposer(
        IPreferencesService preferences,
        IRatesService rates,
        IHistoryService history,
        ICurrencyCatalog catalog,
        TimeProvider? time = null,
        WidgetTexts? texts = null)
        : this(preferences, rates, history, catalog, time, texts ?? WidgetTexts.English, null, null)
    {
    }

    /// <summary>Sync texts, time zone and culture injectable (unit tests); English, local time and current culture by default.</summary>
    internal WidgetCardComposer(
        IPreferencesService preferences,
        IRatesService rates,
        IHistoryService history,
        ICurrencyCatalog catalog,
        TimeProvider? time,
        ISyncTexts? texts,
        TimeZoneInfo? zone,
        Func<CultureInfo>? culture)
        : this(preferences, rates, history, catalog, time,
            texts is null ? WidgetTexts.English : WidgetTexts.English with { Sync = texts }, zone, culture)
    {
    }

    /// <summary>Card texts, time zone and culture injectable (unit tests); local time and current culture by default.</summary>
    internal WidgetCardComposer(
        IPreferencesService preferences,
        IRatesService rates,
        IHistoryService history,
        ICurrencyCatalog catalog,
        TimeProvider? time,
        WidgetTexts texts,
        TimeZoneInfo? zone,
        Func<CultureInfo>? culture)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(rates);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(catalog);

        _preferences = preferences;
        _rates = rates;
        _history = history;
        _catalog = catalog;
        _time = time ?? TimeProvider.System;
        _texts = texts;
        _zone = zone ?? TimeZoneInfo.Local;
        _culture = culture ?? (static () => CultureInfo.CurrentCulture);
    }

    public Task<string> ComposeJsonAsync(WidgetSize size, bool refreshIfStale, CancellationToken ct) =>
        ComposeJsonAsync(size, WidgetViewState.Default, refreshIfStale, ct);

    /// <summary>
    /// Card of a widget in <paramref name="state"/>: the small card shows the favorite at
    /// <see cref="WidgetViewState.PairIndex"/> (wrapped by the favorites count), the other way when
    /// <see cref="WidgetViewState.Inverted"/>; medium and large ignore the state.
    /// </summary>
    public async Task<string> ComposeJsonAsync(WidgetSize size, WidgetViewState state, bool refreshIfStale, CancellationToken ct)
    {
        int maxRows = WidgetDataBuilder.MaxRows(size);   // throws for an unknown size
        ct.ThrowIfCancellationRequested();

        if (refreshIfStale && IsStale()) await RefreshAsync(ct).ConfigureAwait(false);

        var prefs = _preferences.Current;
        var source = CurrencyCode.TryParse(prefs.SourceCurrency, out var parsed) ? parsed : DefaultSource;
        List<CurrencyInfo> favorites;
        int favoriteCount;
        if (size == WidgetSize.Small)
        {
            // Every favorite known to the catalog, then the one of the state (the first by default).
            var all = FavoritesOf(prefs, int.MaxValue);
            favoriteCount = all.Count;
            state = state with { PairIndex = state.EffectiveIndex(favoriteCount) };
            favorites = favoriteCount == 0 ? all : [all[state.PairIndex]];
        }
        else
        {
            favorites = FavoritesOf(prefs, maxRows);
            favoriteCount = favorites.Count;
            state = WidgetViewState.Default;
        }
        var codes = favorites.ConvertAll(f => f.Code);

        var cached = CachedRates(source, codes);
        var sparklines = await SparklinesAsync(source, codes, ct).ConfigureAwait(false);

        var quotes = BoardBuilder.Build(source, 1, favorites,
            (_, to) => cached.TryGetValue(to, out double rate) ? rate : null, sparklines);

        DateTime nowUtc = _time.GetUtcNow().UtcDateTime;
        string? sourceName = string.IsNullOrWhiteSpace(_rates.RatesSource) ? null : _rates.RatesSource;
        var input = new WidgetCardInput(size, source, 1, quotes, sourceName, _rates.RatesDate, _rates.LastSyncUtc, nowUtc)
        {
            EqualsText = _texts.EqualsText,
            EmptyText = _texts.EmptyText,
            RefreshText = _texts.RefreshText,
            SwapText = _texts.SwapText,
            NextText = _texts.NextText,
            State = state,
            FavoriteCount = favoriteCount,
        };

        return WidgetDataBuilder.ToJson(WidgetDataBuilder.Build(input, _culture(), _texts.Sync, _zone));
    }

    /// <summary>True when the shared cache was never synced or is older than <see cref="StaleAfter"/>.</summary>
    internal bool IsStale()
    {
        if (_rates.LastSyncUtc is not { } last) return true;
        DateTime lastUtc = last.Kind == DateTimeKind.Local ? last.ToUniversalTime() : DateTime.SpecifyKind(last, DateTimeKind.Utc);
        return _time.GetUtcNow().UtcDateTime - lastUtc > StaleAfter;
    }

    private async Task RefreshAsync(CancellationToken ct)
    {
        if (_rates.IsSyncing) return;
        try
        {
            await _rates.ForceRefreshAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            System.Diagnostics.Debug.WriteLine($"WidgetCardComposer: refresh failed: {ex.Message}");
        }
    }

    /// <summary>First favorites known to the catalog, at most <paramref name="max"/>, duplicates skipped.</summary>
    private List<CurrencyInfo> FavoritesOf(AppPreferences prefs, int max)
    {
        var result = new List<CurrencyInfo>(Math.Min(max, prefs.Favorites?.Count ?? 0));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in prefs.Favorites ?? [])
        {
            if (result.Count == max) break;
            if (string.IsNullOrWhiteSpace(code) || !_catalog.TryGet(code, out var info)) continue;
            if (seen.Add(info.Code.Value)) result.Add(info);
        }
        return result;
    }

    private IReadOnlyDictionary<string, double> CachedRates(CurrencyCode source, List<CurrencyCode> codes)
    {
        if (codes.Count == 0) return new Dictionary<string, double>();
        try
        {
            return _rates.GetCachedRates(source.Value, codes.ConvertAll(c => c.Value));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"WidgetCardComposer: cached rates unavailable: {ex.Message}");
            return new Dictionary<string, double>();
        }
    }

    private async Task<IReadOnlyDictionary<string, RateSeries>?> SparklinesAsync(
        CurrencyCode source, List<CurrencyCode> codes, CancellationToken ct)
    {
        if (codes.Count == 0) return null;
        try
        {
            return await _history.GetSparklinesAsync(source, codes, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            System.Diagnostics.Debug.WriteLine($"WidgetCardComposer: sparklines unavailable: {ex.Message}");
            return null;
        }
    }
}
