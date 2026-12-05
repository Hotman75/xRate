using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRateExt.Helpers;
using xRateExt.Hosting;

namespace xRateExt.Search;

/// <summary>
/// 7-day series of one source and its quotes (<see cref="IHistoryService.GetSparklinesAsync"/>), fetched once per
/// day, source and quotes in the background (<see cref="LatestKeyFetch{T}"/>); <c>loaded</c> of the constructor runs
/// when a fetch ends, so the page redraws with the tags. Same pattern as the favorites page. Never throws.
/// </summary>
internal sealed class WeekSeriesFetch
{
    private readonly PaletteHost _host;
    private readonly Action _loaded;
    private readonly LatestKeyFetch<IReadOnlyDictionary<string, RateSeries>> _week = new();

    public WeekSeriesFetch(PaletteHost host, Action loaded)
    {
        _host = host;
        _loaded = loaded;
    }

    /// <summary>After a successful "Refresh rates": the current series are fetched again on the next <see cref="Get"/>.</summary>
    public void Invalidate() => _week.Invalidate();

    /// <summary>
    /// Series of <paramref name="source"/> → <paramref name="quotes"/> keyed by uppercase quote code; null while they
    /// load (fetch started) or when the fetch gave nothing.
    /// </summary>
    public IReadOnlyDictionary<string, RateSeries>? Get(CurrencyCode source, IReadOnlyList<CurrencyCode> quotes)
    {
        if (source.IsEmpty || quotes.Count == 0) return null;
        try
        {
            CurrencyCode[] codes = quotes.Where(q => !q.IsEmpty && q != source).Distinct().ToArray();
            if (codes.Length == 0) return null;

            IHistoryService history = _host.Services.History;
            string key = string.Create(
                CultureInfo.InvariantCulture, $"{_host.Today:yyyy-MM-dd}|{source.Value}|{string.Join(',', codes.Select(q => q.Value))}");
            return _week.Get(
                key,
                async ct => await history.GetSparklinesAsync(source, codes, ct).ConfigureAwait(false),
                _loaded,
                out _);
        }
#pragma warning disable CA1031 // Optional tags: the rows are shown without them.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"7-day series request failed: {ex.Message}");
            return null;
        }
    }
}
