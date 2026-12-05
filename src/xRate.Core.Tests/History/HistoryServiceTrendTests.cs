using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Rates;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.History;

/// <summary>Sparklines of the "Trend period" setting: daily history cache, downsampled for the mini curve.</summary>
public sealed class HistoryServiceTrendTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");
    private static readonly CurrencyCode Gbp = CurrencyCode.Parse("GBP");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly TempDirectory _temp = new();
    private readonly ManualTimeProvider _clock = new(Start);

    public void Dispose() => _temp.Dispose();

    private HistoryService Service(FakeSeriesProvider provider) =>
        new(provider, new HistoryStore(_temp.File("history")), _clock);

    /// <summary>One point per day over 500 days ending today for USD and GBP.</summary>
    private static FakeMultiSeriesProvider Provider()
    {
        var provider = new FakeMultiSeriesProvider();
        foreach (var quote in new[] { "USD", "GBP" })
        {
            provider.SetData(quote, SeriesGrouping.Day,
                Enumerable.Range(0, 500).Select(i => new RatePoint(Today.AddDays(i - 499), 1 + i / 1000.0)));
        }
        return provider;
    }

    [Fact]
    public async Task Year_DailyRangeRequested_DownsampledWithEndsKept()
    {
        var provider = Provider();

        var result = await Service(provider).GetSparklinesAsync(Eur, [Usd, Gbp], TrendPeriod.Year, Ct);

        var call = Assert.Single(provider.Calls);
        Assert.Equal((HistoryRange.Year.From(Today), Today, SeriesGrouping.Day), (call.From, call.To, call.Grouping));
        Assert.Equal(["GBP", "USD"], result.Keys.Order(StringComparer.Ordinal));
        var usd = result["USD"];
        Assert.Equal(Usd, usd.Quote);
        Assert.Equal(new HistoryServiceOptions().MaxSparklinePoints, usd.Points.Count);
        Assert.Equal(HistoryRange.Year.From(Today), usd.Points[0].Date);
        Assert.Equal(Today, usd.Points[^1].Date);
    }

    [Fact]
    public async Task Month_FewPoints_NotDownsampled()
    {
        var result = await Service(Provider()).GetSparklinesAsync(Eur, [Usd], TrendPeriod.Month, Ct);

        var usd = result["USD"];
        Assert.Equal(HistoryRange.Month.From(Today).DayNumber, usd.Points[0].Date.DayNumber);
        Assert.Equal(Today.DayNumber - HistoryRange.Month.From(Today).DayNumber + 1, usd.Points.Count);
    }

    [Fact]
    public async Task Year_SecondCall_ServedFromTheCache()
    {
        var provider = Provider();
        var service = Service(provider);
        await service.GetSparklinesAsync(Eur, [Usd], TrendPeriod.Year, Ct);

        var again = await service.GetSparklinesAsync(Eur, [Usd], TrendPeriod.ThreeMonths, Ct);

        Assert.Single(provider.Calls);
        Assert.Equal(HistoryRange.ThreeMonths.From(Today), again["USD"].Points[0].Date);
    }

    [Fact]
    public async Task Week_SameAsTheSevenDayPath()
    {
        var provider = Provider();
        var week = await Service(provider).GetSparklinesAsync(Eur, [Usd], TrendPeriod.Week, Ct);

        using var other = new TempDirectory();
        var reference = await new HistoryService(Provider(), new HistoryStore(other.File("history")), _clock)
            .GetSparklinesAsync(Eur, [Usd], Ct);

        Assert.Single(provider.Calls);
        Assert.Equal(reference["USD"].Points, week["USD"].Points);
        Assert.Equal(Today, week["USD"].Points[^1].Date);
    }
}
