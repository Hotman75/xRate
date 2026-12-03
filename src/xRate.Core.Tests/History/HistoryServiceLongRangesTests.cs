using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Parsing;
using xRate.Core.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.History;

/// <summary>Phase 11 : plages 3M (tranche du cache quotidien) et Max (tête de la section mensuelle jusqu'à 1999).</summary>
public sealed class HistoryServiceLongRangesTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly TempDirectory _temp = new();
    private readonly ManualTimeProvider _clock = new(Start);
    private readonly HistoryStore _store;
    private readonly FakeMultiSeriesProvider _provider = new();
    private readonly HistoryService _service;

    public HistoryServiceLongRangesTests()
    {
        _store = new HistoryStore(_temp.File("history"));
        _service = new HistoryService(_provider, _store, _clock);
    }

    public void Dispose() => _temp.Dispose();

    /// <summary>One point on the 1st of each month from <paramref name="first"/> to November 2026.</summary>
    internal static IEnumerable<RatePoint> Monthly(DateOnly first)
    {
        var date = new DateOnly(first.Year, first.Month, 1);
        for (int i = 0; date <= Today; i++, date = date.AddMonths(1))
            yield return new RatePoint(date, 1.0 + i % 23 * 0.01);
    }

    [Fact]
    public async Task Max_RequestsMonthlyBackToMinDate_ThenServesCache()
    {
        _provider.SetData("USD", SeriesGrouping.Month, Monthly(new DateOnly(1999, 1, 1)));

        var series = await _service.GetSeriesAsync(Eur, Usd, HistoryRange.Max, Ct);
        var again = await _service.GetSeriesAsync(Eur, Usd, HistoryRange.Max, Ct);

        var call = Assert.Single(_provider.Calls);
        Assert.Equal((QueryDateParser.MinDate, Today, SeriesGrouping.Month), (call.From, call.To, call.Grouping));
        Assert.NotNull(series);
        Assert.InRange(series.Points.Count, 2, 200); // 335 mois échantillonnés pour l'affichage
        Assert.Equal(new DateOnly(1999, 1, 1), series.Points[0].Date);
        Assert.Equal(new DateOnly(2026, 11, 1), series.Points[^1].Date);
        Assert.Equal(series.Points, again!.Points);
    }

    [Fact]
    public async Task Max_AfterFiveYears_DownloadsOnlyTheHead()
    {
        _provider.SetData("USD", SeriesGrouping.Month, Monthly(new DateOnly(1999, 1, 1)));
        await _service.GetSeriesAsync(Eur, Usd, HistoryRange.FiveYears, Ct);

        var series = await _service.GetSeriesAsync(Eur, Usd, HistoryRange.Max, Ct);

        Assert.Equal(2, _provider.Calls.Count);
        var head = _provider.Calls[1];
        Assert.Equal((QueryDateParser.MinDate, SeriesGrouping.Month), (head.From, head.Grouping));
        Assert.True(head.To <= new DateOnly(2021, 12, 1), $"head ends {head.To}");
        Assert.Equal(new DateOnly(1999, 1, 1), series!.Points[0].Date);
        Assert.Equal(335, _store.Load(Eur, Usd)!.Monthly!.Points.Count);
    }

    [Fact]
    public async Task Max_SeriesStartingLate_CoverageRemembered_NoRefetch()
    {
        _provider.SetData("USD", SeriesGrouping.Month, Monthly(new DateOnly(2010, 6, 1)));

        var first = await _service.GetSeriesAsync(Eur, Usd, HistoryRange.Max, Ct);
        var second = await _service.GetSeriesAsync(Eur, Usd, HistoryRange.Max, Ct);

        Assert.Single(_provider.Calls); // la tête vide 1999-2010 n'est pas redemandée
        Assert.Equal(new DateOnly(2010, 6, 1), first!.Points[0].Date);
        Assert.Equal(first.Points, second!.Points);
    }

    [Fact]
    public async Task ThreeMonths_AfterYear_ServedFromDailyCacheWithoutRequest()
    {
        _provider.SetData("USD", SeriesGrouping.Day, TimeseriesFixtures.Daily(new DateOnly(2025, 10, 1), new DateOnly(2026, 11, 29)));
        await _service.GetSeriesAsync(Eur, Usd, HistoryRange.Year, Ct);

        var series = await _service.GetSeriesAsync(Eur, Usd, HistoryRange.ThreeMonths, Ct);

        Assert.Single(_provider.Calls);
        Assert.NotNull(series);
        Assert.Equal(HistoryRange.ThreeMonths.From(Today), series.Points[0].Date);
        Assert.Equal(new DateOnly(2026, 11, 29), series.Points[^1].Date);
    }

    [Fact]
    public async Task ThreeMonths_Alone_DailyRequestFromItsStart()
    {
        _provider.SetData("USD", SeriesGrouping.Day, TimeseriesFixtures.Daily(new DateOnly(2026, 6, 1), new DateOnly(2026, 11, 29)));

        var series = await _service.GetSeriesAsync(Eur, Usd, HistoryRange.ThreeMonths, Ct);

        var call = Assert.Single(_provider.Calls);
        Assert.Equal((HistoryRange.ThreeMonths.From(Today), Today, SeriesGrouping.Day), (call.From, call.To, call.Grouping));
        Assert.NotNull(series);
    }
}
