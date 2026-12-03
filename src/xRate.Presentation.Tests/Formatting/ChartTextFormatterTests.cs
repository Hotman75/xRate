using System.Globalization;
using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Formatting;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Formatting;

public class ChartTextFormatterTests
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly CultureInfo Ja = CultureInfo.GetCultureInfo("ja-JP");
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");
    private static readonly DateOnly Nov12 = new(2025, 11, 12);

    private static Trend TrendOf(double percent, TrendDirection direction) =>
        new(new RatePoint(Nov12, 1), new RatePoint(Nov12.AddDays(30), 1 + percent / 100), percent / 100, percent, direction);

    [Fact]
    public void Pair_ArrowBetweenCodes() => Assert.Equal("EUR → USD", ChartTextFormatter.Pair(Eur, Usd));

    [Fact]
    public void Rate_SameRulesAsAmountFormatter()
    {
        Assert.Equal("1,0969", ChartTextFormatter.Rate(1.0969, Fr));
        Assert.Equal("1.0969", ChartTextFormatter.Rate(1.0969, En));
        Assert.Equal(AmountFormatter.FormatRate(0.00002134, Fr), ChartTextFormatter.Rate(0.00002134, Fr));
        Assert.Equal(AmountFormatter.Unknown, ChartTextFormatter.Rate(null, En));
        Assert.Equal(AmountFormatter.Unknown, ChartTextFormatter.Rate(double.NaN, En));
    }

    [Fact]
    public void TrendPill_SignedTwoDecimals_CulturePercent()
    {
        Assert.Equal("+" + 0.004.ToString("P2", Fr), ChartTextFormatter.TrendPill(TrendOf(0.4, TrendDirection.Up), Fr));
        Assert.Equal("+0.40%", ChartTextFormatter.TrendPill(TrendOf(0.4, TrendDirection.Up), En));
        Assert.Equal("-1.25%", ChartTextFormatter.TrendPill(TrendOf(-1.25, TrendDirection.Down), En));
        Assert.Equal("0.00%", ChartTextFormatter.TrendPill(TrendOf(0.004, TrendDirection.Flat), En));
        Assert.Equal(string.Empty, ChartTextFormatter.TrendPill(null, En));
    }

    [Fact]
    public void Percent_NoSign() => Assert.Equal("1.25%", ChartTextFormatter.Percent(-1.25, En));

    [Theory]
    [InlineData(HistoryRange.Week, "12 nov.")]
    [InlineData(HistoryRange.Month, "12 nov.")]
    [InlineData(HistoryRange.Year, "nov.")]
    [InlineData(HistoryRange.FiveYears, "2025")]
    [InlineData(HistoryRange.ThreeMonths, "12 nov.")]
    [InlineData(HistoryRange.Max, "2025")]
    public void AxisDate_French_ByRange(HistoryRange range, string expected) =>
        Assert.Equal(expected, ChartTextFormatter.AxisDate(Nov12, range, Fr));

    [Theory]
    [InlineData(HistoryRange.Month, "Nov 12")]
    [InlineData(HistoryRange.Year, "Nov")]
    [InlineData(HistoryRange.FiveYears, "2025")]
    [InlineData(HistoryRange.ThreeMonths, "Nov 12")]
    [InlineData(HistoryRange.Max, "2025")]
    public void AxisDate_English_FollowsCultureOrder(HistoryRange range, string expected) =>
        Assert.Equal(expected, ChartTextFormatter.AxisDate(Nov12, range, En));

    [Fact]
    public void AxisDate_Japanese_MonthDayPattern() =>
        Assert.Equal("11月12日", ChartTextFormatter.AxisDate(Nov12, HistoryRange.Week, Ja));

    [Fact]
    public void AxisLabels_KeepTickPositions()
    {
        ChartDateTick[] ticks = [new(Nov12, 10), new(Nov12.AddDays(7), 120.5)];

        var labels = ChartTextFormatter.AxisLabels(ticks, HistoryRange.Month, Fr);

        Assert.Equal([new ChartAxisLabel("12 nov.", 10), new ChartAxisLabel("19 nov.", 120.5)], labels);
    }

    [Theory]
    [InlineData(HistoryRange.Week, "12 nov.")]
    [InlineData(HistoryRange.Month, "12 nov.")]
    [InlineData(HistoryRange.Year, "12 nov. 2025")]
    [InlineData(HistoryRange.FiveYears, "nov. 2025")]
    [InlineData(HistoryRange.ThreeMonths, "12 nov.")]
    [InlineData(HistoryRange.Max, "nov. 2025")]
    public void HoverDate_French_YearWhenAmbiguous(HistoryRange range, string expected) =>
        Assert.Equal(expected, ChartTextFormatter.HoverDate(Nov12, range, Fr));

    [Theory]
    [InlineData(HistoryRange.Year, "Nov 12, 2025")]
    [InlineData(HistoryRange.FiveYears, "Nov 2025")]
    [InlineData(HistoryRange.ThreeMonths, "Nov 12")]
    [InlineData(HistoryRange.Max, "Nov 2025")]
    public void HoverDate_English(HistoryRange range, string expected) =>
        Assert.Equal(expected, ChartTextFormatter.HoverDate(Nov12, range, En));

    [Fact]
    public void Hover_DateDotRate()
    {
        var hit = new ChartHit(3, new ChartSample(3, Nov12, 1.0942, new ChartPoint(0, 0)));

        Assert.Equal("12 nov. · 1,0942", ChartTextFormatter.Hover(hit, HistoryRange.Month, Fr));
        Assert.Equal(string.Empty, ChartTextFormatter.Hover(null, HistoryRange.Month, Fr));
    }

    [Fact]
    public void AccessibleSummary_NameRangeRateChange()
    {
        var texts = EnglishAppTexts.Instance;

        Assert.Equal(
            "EUR to USD history chart, 1 month, 1.0969, up 0.40%",
            ChartTextFormatter.AccessibleSummary(texts, Eur, Usd, HistoryRange.Month, 1.0969, TrendOf(0.4, TrendDirection.Up), En));
        Assert.Equal(
            "EUR to USD history chart, 5 years",
            ChartTextFormatter.AccessibleSummary(texts, Eur, Usd, HistoryRange.FiveYears, null, null, En));
    }
}
