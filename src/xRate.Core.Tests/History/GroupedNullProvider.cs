using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Rates;

namespace xRate.Core.Tests.History;

/// <summary>
/// Provider whose grouped request always fails (null, like a 422 on one of the codes) while single-pair requests work.
/// Grouped calls are recorded in <see cref="FakeSeriesProvider.Calls"/> like the others.
/// </summary>
internal sealed class GroupedNullProvider : FakeSeriesProvider, IMultiSeriesProvider
{
    public async Task<IReadOnlyDictionary<string, RateSeries>?> GetMultiSeriesAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct)
    {
        await BeforeAnswerAsync(new SeriesCall(@base, [.. quotes.Select(q => q.Value)], from, to, grouping));
        return null;
    }
}
