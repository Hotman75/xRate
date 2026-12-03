using System.Globalization;
using xRate.Core.Charting;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Tests.Formatting;

/// <summary>Phase 11 : textes du zoom (annonce, bulle de sélection) et du mode Compare (pourcentages, début tardif).</summary>
public sealed class ChartTextFormatterZoomCompareTests
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    [Theory]
    [InlineData(1.2, "+1.20%")]
    [InlineData(-0.35, "-0.35%")]
    [InlineData(0, "0.00%")]
    [InlineData(0.001, "0.00%")]
    [InlineData(-0.004, "0.00%")]
    [InlineData(12.345, "+12.35%")]
    public void SignedPercent_En(double percent, string expected) =>
        Assert.Equal(expected, ChartTextFormatter.SignedPercent(percent, En));

    [Fact]
    public void SignedPercent_UsesTheCulturePattern()
    {
        string text = ChartTextFormatter.SignedPercent(1.2, Fr);

        Assert.StartsWith("+1,20", text, StringComparison.Ordinal);
        Assert.EndsWith("%", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void SignedPercent_NotFinite_IsEmpty(double percent) =>
        Assert.Empty(ChartTextFormatter.SignedPercent(percent, En));

    [Theory]
    [InlineData(2, 0, "+2%")]
    [InlineData(0, 0, "0%")]
    [InlineData(-1.5, 1, "-1.5%")]
    public void AxisPercent_En(double percent, int decimals, string expected) =>
        Assert.Equal(expected, ChartTextFormatter.AxisPercent(percent, decimals, En));

    [Fact]
    public void PercentLabels_FlagTheZeroTick()
    {
        var labels = ChartTextFormatter.PercentLabels(
            [new ChartValueTick(-2, 90), new ChartValueTick(0, 50), new ChartValueTick(2, 10)], 0, En);

        Assert.Equal(["-2%", "0%", "+2%"], labels.Select(l => l.Text));
        Assert.Equal([90.0, 50.0, 10.0], labels.Select(l => l.Y));
        Assert.Equal([false, true, false], labels.Select(l => l.IsZero));
    }

    [Fact]
    public void ZoomDates_SameYear_YearOnTheLastDateOnly()
    {
        var (from, to) = ChartTextFormatter.ZoomDates(new DateOnly(2026, 12, 3), new DateOnly(2026, 11, 12), En);

        Assert.Equal("Nov 12", from);
        Assert.Equal("Dec 3, 2026", to);
    }

    [Fact]
    public void ZoomDates_AcrossYears_BothYears()
    {
        var (from, to) = ChartTextFormatter.ZoomDates(new DateOnly(2025, 11, 12), new DateOnly(2026, 1, 3), En);

        Assert.Equal("Nov 12, 2025", from);
        Assert.Equal("Jan 3, 2026", to);
    }

    [Fact]
    public void SelectionSpan_AnyOrder()
    {
        Assert.Equal("Nov 12 – Dec 3",
            ChartTextFormatter.SelectionSpan(new DateOnly(2026, 12, 3), new DateOnly(2026, 11, 12), En));
        Assert.Equal("Nov 12, 2025 – Jan 3, 2026",
            ChartTextFormatter.SelectionSpan(new DateOnly(2025, 11, 12), new DateOnly(2026, 1, 3), En));
    }

    [Fact]
    public void SelectionSpan_Fr()
    {
        string text = ChartTextFormatter.SelectionSpan(new DateOnly(2026, 11, 12), new DateOnly(2026, 12, 3), Fr);

        Assert.StartsWith("12 ", text, StringComparison.Ordinal);
        Assert.Contains(ChartTextFormatter.SpanSeparator, text, StringComparison.Ordinal);
        Assert.DoesNotContain("2026", text, StringComparison.Ordinal);
    }

    [Fact]
    public void SeriesStart_MonthAndYear() =>
        Assert.Equal("Mar 2021", ChartTextFormatter.SeriesStart(new DateOnly(2021, 3, 15), En));
}
