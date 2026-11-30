using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.Core.Tests.Charting;

public class TrendCalculatorTests
{
    private const double Tolerance = 1e-9;
    private static readonly DateOnly Day = new(2026, 11, 2);

    [Fact]
    public void Compute_FirstToLast_ReturnsAbsoluteAndPercentChange()
    {
        var trend = TrendCalculator.Compute(MockupSeries.Daily([1.0925, 1.0942, 1.0969]))!.Value;

        Assert.Equal(1.0925, trend.From.Rate);
        Assert.Equal(1.0969, trend.To.Rate);
        Assert.Equal(0.0044, trend.Change, Tolerance);
        Assert.Equal(0.0044 / 1.0925 * 100, trend.ChangePercent, Tolerance);
        Assert.Equal(TrendDirection.Up, trend.Direction);
    }

    [Fact]
    public void Compute_Decrease_IsDown()
    {
        var trend = TrendCalculator.Compute(MockupSeries.Daily([2.0, 1.5]))!.Value;

        Assert.Equal(-0.5, trend.Change, Tolerance);
        Assert.Equal(-25, trend.ChangePercent, Tolerance);
        Assert.Equal(TrendDirection.Down, trend.Direction);
    }

    [Theory]
    [InlineData(1.0, 1.0, TrendDirection.Flat)]
    [InlineData(1.0, 1.00005, TrendDirection.Flat)]   // +0.005 % ≤ 0.01 %
    [InlineData(1.0, 0.99995, TrendDirection.Flat)]
    [InlineData(1.0, 1.0002, TrendDirection.Up)]
    [InlineData(1.0, 0.9998, TrendDirection.Down)]
    public void Compute_SmallChanges_UseFlatTolerance(double from, double to, TrendDirection expected)
    {
        Assert.Equal(expected, TrendCalculator.Compute(MockupSeries.Daily([from, to]))!.Value.Direction);
    }

    [Fact]
    public void Compute_CustomTolerance_IsApplied()
    {
        var trend = TrendCalculator.Compute(MockupSeries.Daily([1.0, 1.004]), flatTolerancePercent: 0.5)!.Value;

        Assert.Equal(TrendDirection.Flat, trend.Direction);
        Assert.Equal(0.4, trend.ChangePercent, Tolerance);
    }

    [Fact]
    public void Compute_EmptyOrSinglePoint_ReturnsNull()
    {
        Assert.Null(TrendCalculator.Compute([]));
        Assert.Null(TrendCalculator.Compute([new RatePoint(Day, 1.1)]));
        Assert.Null(TrendCalculator.Compute([new RatePoint(Day, 1.1), new RatePoint(Day.AddDays(1), double.NaN)]));
    }

    [Fact]
    public void Compute_IgnoresInvalidEnds()
    {
        RatePoint[] points =
        [
            new(Day, 0), new(Day.AddDays(1), 1.0), new(Day.AddDays(2), 1.1), new(Day.AddDays(3), double.NaN),
        ];

        var trend = TrendCalculator.Compute(points)!.Value;

        Assert.Equal(Day.AddDays(1), trend.From.Date);
        Assert.Equal(Day.AddDays(2), trend.To.Date);
    }

    [Fact]
    public void ComputeWeek_LongSeries_ComparesWithPointSevenDaysBefore()
    {
        var points = MockupSeries.Daily([1.00, 1.01, 1.02, 1.03, 1.04, 1.05, 1.06, 1.07, 1.08, 1.09, 1.10], Day);

        var trend = TrendCalculator.ComputeWeek(points)!.Value;

        Assert.Equal(Day.AddDays(3), trend.From.Date);
        Assert.Equal(1.03, trend.From.Rate);
        Assert.Equal(1.10, trend.To.Rate);
    }

    [Fact]
    public void ComputeWeek_WeekendGap_UsesLatestPointOnOrBeforeLimit()
    {
        // Last point Monday 16; limit Monday 9 is missing → Friday 6.
        RatePoint[] points =
        [
            new(new DateOnly(2026, 11, 5), 1.00),
            new(new DateOnly(2026, 11, 6), 1.01),
            new(new DateOnly(2026, 11, 10), 1.02),
            new(new DateOnly(2026, 11, 16), 1.05),
        ];

        var trend = TrendCalculator.ComputeWeek(points)!.Value;

        Assert.Equal(new DateOnly(2026, 11, 6), trend.From.Date);
    }

    [Fact]
    public void ComputeWeek_ShorterSeries_FallsBackToFirstPoint()
    {
        var trend = TrendCalculator.ComputeWeek(MockupSeries.Daily([1.0, 1.1, 1.2], Day))!.Value;

        Assert.Equal(Day, trend.From.Date);
        Assert.Equal(20, trend.ChangePercent, Tolerance);
    }

    [Fact]
    public void ComputeOverDays_InvalidArguments_Throw()
    {
        var points = MockupSeries.Daily([1.0, 1.1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => TrendCalculator.ComputeOverDays(points, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => TrendCalculator.Compute(points, -1));
    }

    [Theory]
    [InlineData(0.0, TrendDirection.Flat)]
    [InlineData(double.NaN, TrendDirection.Flat)]
    [InlineData(0.01, TrendDirection.Flat)]
    [InlineData(0.011, TrendDirection.Up)]
    [InlineData(-0.011, TrendDirection.Down)]
    public void DirectionOf_DefaultTolerance(double percent, TrendDirection expected)
    {
        Assert.Equal(expected, TrendCalculator.DirectionOf(percent));
    }
}
