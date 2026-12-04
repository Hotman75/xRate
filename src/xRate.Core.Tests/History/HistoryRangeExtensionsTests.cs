using xRate.Core.History;
using xRate.Core.Parsing;
using xRate.Core.Rates;

namespace xRate.Core.Tests.History;

/// <summary>Phase 11 : début et regroupement de chaque plage, 3M et Max compris.</summary>
public sealed class HistoryRangeExtensionsTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    [Theory]
    [InlineData(HistoryRange.Week, 2026, 11, 23)]
    [InlineData(HistoryRange.Month, 2026, 10, 30)]
    [InlineData(HistoryRange.ThreeMonths, 2026, 8, 30)]
    [InlineData(HistoryRange.Year, 2025, 11, 30)]
    [InlineData(HistoryRange.FiveYears, 2021, 11, 30)]
    public void From_IsRelativeToToday(HistoryRange range, int year, int month, int day)
    {
        Assert.Equal(new DateOnly(year, month, day), range.From(Today));
    }

    [Fact]
    public void From_ThreeMonths_ClampsToTheEndOfShorterMonths()
    {
        Assert.Equal(new DateOnly(2026, 2, 28), HistoryRange.ThreeMonths.From(new DateOnly(2026, 5, 31)));
    }

    [Fact]
    public void From_Max_IsTheFirstDateOfTheData()
    {
        Assert.Equal(QueryDateParser.MinDate, HistoryRange.Max.From(Today));
        Assert.Equal(QueryDateParser.MinDate, HistoryRange.Max.From(new DateOnly(2040, 1, 1)));
    }

    [Fact]
    public void From_IsDefinedForEveryValue()
    {
        foreach (var range in Enum.GetValues<HistoryRange>())
            Assert.True(range.From(Today) < Today);
    }

    [Fact]
    public void From_UnknownValue_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ((HistoryRange)42).From(Today));
    }

    [Theory]
    [InlineData(HistoryRange.Week, SeriesGrouping.Day)]
    [InlineData(HistoryRange.Month, SeriesGrouping.Day)]
    [InlineData(HistoryRange.ThreeMonths, SeriesGrouping.Day)]
    [InlineData(HistoryRange.Year, SeriesGrouping.Day)]
    [InlineData(HistoryRange.FiveYears, SeriesGrouping.Month)]
    [InlineData(HistoryRange.Max, SeriesGrouping.Month)]
    [InlineData((HistoryRange)42, SeriesGrouping.Day)]
    public void Grouping_DailyUpToOneYear_MonthlyBeyond(HistoryRange range, SeriesGrouping expected)
    {
        Assert.Equal(expected, range.Grouping());
    }

    [Fact]
    public void NewValues_AreAppendedAfterTheV2Values()
    {
        // Values written as numbers by older builds keep their meaning.
        Assert.Equal(0, (int)HistoryRange.Week);
        Assert.Equal(1, (int)HistoryRange.Month);
        Assert.Equal(2, (int)HistoryRange.Year);
        Assert.Equal(3, (int)HistoryRange.FiveYears);
        Assert.Equal(4, (int)HistoryRange.ThreeMonths);
        Assert.Equal(5, (int)HistoryRange.Max);
    }
}
