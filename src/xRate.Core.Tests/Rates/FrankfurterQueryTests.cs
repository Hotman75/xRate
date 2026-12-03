using xRate.Core.Rates;
using static xRate.Core.Tests.Rates.RateTestHelpers;

namespace xRate.Core.Tests.Rates;

/// <summary>URLs Frankfurter v2 et lecture des messages d'erreur 422.</summary>
public class FrankfurterQueryTests
{
    [Fact]
    public void Latest_AllEurRates_UsesSameUrlAsV1()
    {
        Assert.Equal("rates", FrankfurterQuery.Latest(Code("EUR"), null));
    }

    [Fact]
    public void Latest_OtherBaseWithoutQuotes_HasBaseOnly()
    {
        Assert.Equal("rates?base=USD", FrankfurterQuery.Latest(Code("USD"), null));
    }

    [Fact]
    public void Latest_WithQuotes_JoinsThemWithCommas()
    {
        Assert.Equal("rates?base=EUR&quotes=GBP,USD", FrankfurterQuery.Latest(Code("EUR"), ["GBP", "USD"]));
    }

    [Theory]
    [InlineData(SeriesGrouping.Day, "rates?from=2026-01-02&to=2026-11-30&base=EUR&quotes=USD")]
    [InlineData(SeriesGrouping.Week, "rates?from=2026-01-02&to=2026-11-30&base=EUR&quotes=USD&group=week")]
    [InlineData(SeriesGrouping.Month, "rates?from=2026-01-02&to=2026-11-30&base=EUR&quotes=USD&group=month")]
    public void Series_BuildsRangeAndGroup(SeriesGrouping grouping, string expected)
    {
        Assert.Equal(expected, FrankfurterQuery.Series(Code("EUR"), Code("USD"), new DateOnly(2026, 1, 2), new DateOnly(2026, 11, 30), grouping));
    }

    [Theory]
    [InlineData(SeriesGrouping.Day, "rates?from=1999-01-04&to=2026-11-30&base=EUR&quotes=GBP,JPY,USD")]
    [InlineData(SeriesGrouping.Month, "rates?from=1999-01-04&to=2026-11-30&base=EUR&quotes=GBP,JPY,USD&group=month")]
    public void MultiSeries_JoinsQuotesAndGroup(SeriesGrouping grouping, string expected)
    {
        Assert.Equal(expected, FrankfurterQuery.MultiSeries(Code("EUR"), ["GBP", "JPY", "USD"], new DateOnly(1999, 1, 4), new DateOnly(2026, 11, 30), grouping));
    }

    [Theory]
    [InlineData("invalid currency: ZZZ", "ZZZ")]
    [InlineData("  Invalid Currency:   usdt ", "USDT")]
    [InlineData("invalid currency: 1INCH", null)]
    [InlineData("invalid currency:", null)]
    [InlineData("invalid date", null)]
    [InlineData("conflicting params", null)]
    [InlineData(null, null)]
    public void InvalidCurrency_ExtractsTheNamedCode(string? message, string? expected)
    {
        Assert.Equal(expected, FrankfurterQuery.InvalidCurrency(message));
    }

    [Theory]
    [InlineData("2026-11-30", true)]
    [InlineData("2026-02-30", false)]
    [InlineData("30/11/2026", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void TryParseDate_AcceptsIsoDatesOnly(string? text, bool expected)
    {
        Assert.Equal(expected, FrankfurterQuery.TryParseDate(text, out _));
    }

    [Fact]
    public void Format_IsInvariantIso()
    {
        Assert.Equal("2026-03-07", FrankfurterQuery.Format(new DateOnly(2026, 3, 7)));
    }
}
