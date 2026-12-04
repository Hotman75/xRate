using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Rates;
using static xRate.Core.Tests.Board.BoardTestData;

namespace xRate.Core.Tests.Board;

public class DemoRateProviderTests
{
    private const double Tolerance = 1e-9;
    private static readonly DemoRateProvider Demo = new();
    private static readonly CancellationToken Ct = CancellationToken.None;

    [Fact]
    public async Task GetLatest_EurRates_MatchMockups()
    {
        var snapshot = (await Demo.GetLatestAsync(Eur, null, Ct))!;

        Assert.Equal("Frankfurter", snapshot.Source);
        Assert.Equal(new DateOnly(2026, 11, 29), snapshot.RatesDate);
        Assert.Equal(DemoRateProvider.FetchedAtUtc, snapshot.FetchedAtUtc);
        Assert.Equal(1.0969, snapshot.Rates["USD"]);
        Assert.Equal(0.8350, snapshot.Rates["GBP"]);
        Assert.Equal(0.9300, snapshot.Rates["CHF"]);
        Assert.False(snapshot.Rates.ContainsKey("EUR"));
    }

    [Fact]
    public async Task GetLatest_CrossRatesAndFilteredQuotes()
    {
        var snapshot = (await Demo.GetLatestAsync(Usd, [Eur, CurrencyCode.Parse("GBP"), CurrencyCode.Parse("ZZZ")], Ct))!;

        Assert.Equal(2, snapshot.Rates.Count);
        Assert.Equal(1 / 1.0969, snapshot.Rates["EUR"], Tolerance);
        Assert.Equal(0.8350 / 1.0969, snapshot.Rates["GBP"], Tolerance);
    }

    /// <summary>Demo profiles ja/pt-BR/zh (source JPY, BRL, CNY) served through cross rates via the euro.</summary>
    [Theory]
    [InlineData("JPY", 164.2496)]
    [InlineData("BRL", 6.1450)]
    [InlineData("CNY", 7.8810)]
    public async Task GetLatest_NonEuroBase_CrossRatesForAllDemoCurrencies(string code, double eurRate)
    {
        var @base = CurrencyCode.Parse(code);
        var snapshot = (await Demo.GetLatestAsync(@base, null, Ct))!;

        Assert.Equal(@base, snapshot.Base);
        Assert.Equal(27, snapshot.Rates.Count);
        Assert.Equal(1 / eurRate, snapshot.Rates["EUR"], Tolerance);
        Assert.Equal(1.0969 / eurRate, snapshot.Rates["USD"], Tolerance);
        Assert.All(snapshot.Rates.Values, r => Assert.True(r > 0 && double.IsFinite(r)));

        var to = DemoRateProvider.RatesDate;
        var series = (await Demo.GetSeriesAsync(@base, Usd, to.AddYears(-1), to, SeriesGrouping.Week, Ct))!;
        Assert.Equal(1.0969 / eurRate, series.Points[^1].Rate, Tolerance);
    }

    [Fact]
    public async Task GetLatest_UnknownBase_Null()
    {
        Assert.Null(await Demo.GetLatestAsync(CurrencyCode.Parse("ZZZ"), null, Ct));
    }

    [Fact]
    public async Task Board_FromDemo_MatchesMockupRows()
    {
        var snapshot = (await Demo.GetLatestAsync(Eur, null, Ct))!;
        var sparklines = new Dictionary<string, RateSeries>();
        var to = DemoRateProvider.RatesDate;
        foreach (var fav in Favorites)
            sparklines[fav.Code.Value] = (await Demo.GetSeriesAsync(Eur, fav.Code, to.AddDays(-7), to, SeriesGrouping.Day, Ct))!;

        var quotes = BoardBuilder.Build(Eur, 1250, Favorites,
            (from, q) => snapshot.Rates.TryGetValue(q, out var r) ? r : null, sparklines);

        Assert.Equal(1371.125, quotes[0].Amount!.Value, Tolerance);       // reference design: 1,371.13
        Assert.Equal(205312.0, quotes[2].Amount!.Value, Tolerance);       // reference design: 205,312
        Assert.Equal(1162.5, quotes[3].Amount!.Value, Tolerance);         // reference design: 1,162.50
        Assert.Equal(0.4821, quotes[4].Amount!.Value, Tolerance);         // reference design: 0.4821 oz
        Assert.Equal([0.4, -0.2, 0.6, -0.1, 1.8], quotes.Select(q => Math.Round(q.ChangePercent7d!.Value, 6)));
        Assert.All(quotes, q => Assert.Equal(8, q.Sparkline!.Points.Count));
    }

    [Theory]
    [InlineData(SeriesGrouping.Day)]
    [InlineData(SeriesGrouping.Week)]
    [InlineData(SeriesGrouping.Month)]
    public async Task GetSeries_IsDeterministic_EndsOnFrozenRate_AllPositive(SeriesGrouping grouping)
    {
        var from = DemoRateProvider.RatesDate.AddYears(-5);
        var a = (await Demo.GetSeriesAsync(Eur, Usd, from, DemoRateProvider.RatesDate, grouping, Ct))!;
        var b = (await new DemoRateProvider().GetSeriesAsync(Eur, Usd, from, DemoRateProvider.RatesDate, grouping, Ct))!;

        Assert.Equal(a.Points, b.Points);
        Assert.Equal(from, a.Points[0].Date);
        Assert.Equal(new RatePoint(DemoRateProvider.RatesDate, 1.0969), a.Points[^1]);
        Assert.All(a.Points, p => Assert.True(p.Rate > 0 && double.IsFinite(p.Rate)));
        Assert.True(a.Points.Zip(a.Points.Skip(1)).All(p => p.First.Date < p.Second.Date));
        Assert.False(a.IsStale);
    }

    [Fact]
    public async Task GetSeries_ClampsToFrozenDate_RejectsInvalidRequests()
    {
        var to = DemoRateProvider.RatesDate;
        var clamped = (await Demo.GetSeriesAsync(Eur, Usd, to.AddDays(-2), to.AddDays(30), SeriesGrouping.Day, Ct))!;

        Assert.Equal(3, clamped.Points.Count);
        Assert.Equal(to, clamped.Points[^1].Date);
        Assert.Null(await Demo.GetSeriesAsync(Eur, Usd, to.AddDays(5), to.AddDays(9), SeriesGrouping.Day, Ct));
        Assert.Null(await Demo.GetSeriesAsync(Eur, Eur, to.AddDays(-7), to, SeriesGrouping.Day, Ct));
        Assert.Null(await Demo.GetSeriesAsync(Eur, CurrencyCode.Parse("ZZZ"), to.AddDays(-7), to, SeriesGrouping.Day, Ct));
    }

    [Fact]
    public async Task GetCurrencies_ContainsFiatMetalAndCrypto()
    {
        var list = (await Demo.GetCurrenciesAsync(Ct))!;

        Assert.Contains(list, c => c.Code.Value == "EUR" && c.Kind == CurrencyKind.Fiat);
        Assert.Contains(list, c => c.Code.Value == "XAU" && c.Kind == CurrencyKind.Metal);
        Assert.Contains(list, c => c.Code.Value == "BTC" && c.Kind == CurrencyKind.Crypto);
        Assert.Equal(list.Count, list.Select(c => c.Code).Distinct().Count());
    }

    [Fact]
    public void Clock_IsFrozen()
    {
        Assert.Equal(new DateTimeOffset(2026, 11, 29, 13, 32, 0, TimeSpan.Zero), DemoRateProvider.Clock.GetUtcNow());
        Assert.Equal(DemoRateProvider.Clock.GetUtcNow(), DemoRateProvider.Clock.GetUtcNow());
        Assert.Equal(TimeSpan.FromMinutes(2), DemoRateProvider.NowUtc - DemoRateProvider.FetchedAtUtc);
    }

    [Fact]
    public async Task Cancelled_Throws()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => Demo.GetLatestAsync(Eur, null, cts.Token));
    }
}
