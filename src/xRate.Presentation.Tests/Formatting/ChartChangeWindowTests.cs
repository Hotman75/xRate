using System.Globalization;
using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Presentation.Formatting;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Formatting;

/// <summary>7d / 30d change pills of the chart legend.</summary>
public class ChartChangeWindowTests
{
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");
    private static readonly DateOnly Start = new(2026, 10, 1);

    private static RatePoint[] Daily(params double[] rates) =>
        rates.Select((r, i) => new RatePoint(Start.AddDays(i), r)).ToArray();

    /// <summary>41 days: 1.00 up to day 10, 1.04 from day 11 to day 33, 1.0296 from day 34.</summary>
    private static RatePoint[] FortyOneDays() =>
        Daily(Enumerable.Range(0, 41).Select(i => i <= 10 ? 1.00 : i <= 33 ? 1.04 : 1.0296).ToArray());

    [Fact]
    public void Week_UsesTheLatestPointOnOrBeforeTheWindowStart()
    {
        var pill = ChartChangeWindow.Of(FortyOneDays(), 7, EnglishAppTexts.Instance, EnUs)!;

        Assert.Equal(7, pill.Days);
        Assert.Equal(TrendDirection.Down, pill.Direction);
        Assert.Equal("1.00% 7d", pill.Text);
        Assert.Equal("down 1.00% over the last 7 days", pill.AccessibleName);
    }

    [Fact]
    public void Month_Up()
    {
        var pill = ChartChangeWindow.Of(FortyOneDays(), 30, EnglishAppTexts.Instance, EnUs)!;

        Assert.Equal(TrendDirection.Up, pill.Direction);
        Assert.Equal("2.96% 30d", pill.Text);
        Assert.Equal("up 2.96% over the last 30 days", pill.AccessibleName);
    }

    [Fact]
    public void Flat_KeepsItsText()
    {
        var pill = ChartChangeWindow.Of(Daily(Enumerable.Repeat(1.1, 10).ToArray()), 7, EnglishAppTexts.Instance, EnUs)!;

        Assert.Equal(TrendDirection.Flat, pill.Direction);
        Assert.Equal("0.00% 7d", pill.Text);
        Assert.Equal("unchanged over the last 7 days", pill.AccessibleName);
    }

    [Fact]
    public void WindowNotCovered_GivesNoPill()
    {
        // 20 days of data: enough for 7 days, not for 30 (a 19-day change would be mislabeled "30d").
        var points = Daily(Enumerable.Range(0, 20).Select(i => 1 + i / 100.0).ToArray());

        Assert.NotNull(ChartChangeWindow.Of(points, 7, EnglishAppTexts.Instance, EnUs));
        Assert.Null(ChartChangeWindow.Of(points, 30, EnglishAppTexts.Instance, EnUs));
    }

    [Fact]
    public void WindowStartOnAWeekend_UsesTheFridayBefore()
    {
        // Last point Monday Oct 12; limit Oct 5 (Monday) has no point but Friday Oct 2 does.
        var points = new[]
        {
            new RatePoint(new DateOnly(2026, 10, 2), 1.00),
            new RatePoint(new DateOnly(2026, 10, 6), 1.50),
            new RatePoint(new DateOnly(2026, 10, 12), 1.01),
        };

        var pill = ChartChangeWindow.Of(points, 7, EnglishAppTexts.Instance, EnUs)!;

        Assert.Equal("1.00% 7d", pill.Text);
        Assert.Equal(TrendDirection.Up, pill.Direction);
    }

    [Fact]
    public void NoOrSinglePoint_GivesNoPill()
    {
        Assert.Null(ChartChangeWindow.Of([], 7, EnglishAppTexts.Instance, EnUs));
        Assert.Null(ChartChangeWindow.Of(Daily(1.1), 7, EnglishAppTexts.Instance, EnUs));
    }

    [Fact]
    public void FollowsTheCulture()
    {
        var fr = CultureInfo.GetCultureInfo("fr-FR");

        var pill = ChartChangeWindow.Of(FortyOneDays(), 30, EnglishAppTexts.Instance, fr)!;

        Assert.StartsWith("2,96", pill.Text, StringComparison.Ordinal);
        Assert.EndsWith("% 30d", pill.Text, StringComparison.Ordinal);
    }
}
