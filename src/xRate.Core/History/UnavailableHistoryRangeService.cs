using xRate.Core.Currencies;

namespace xRate.Core.History;

/// <summary>
/// Neutral <see cref="IHistoryRangeService"/>: no series (null), no network call.
/// Lot 0 placeholder, replaced by <c>HistoryRangeService</c> (Lot A, T6).
/// </summary>
internal sealed class UnavailableHistoryRangeService : IHistoryRangeService
{
    public static UnavailableHistoryRangeService Instance { get; } = new();

    private UnavailableHistoryRangeService()
    {
    }

    public Task<RateSeries?> GetRangeAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, HistoryDetail detail, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<RateSeries?>(null);
    }

    public Task<IReadOnlyDictionary<string, RateSeries>> GetManyAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, DateOnly from, DateOnly to, HistoryDetail detail, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyDictionary<string, RateSeries>>(new Dictionary<string, RateSeries>());
    }
}
