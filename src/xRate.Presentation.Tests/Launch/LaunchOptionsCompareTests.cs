using xRate.Core.History;
using xRate.Core.Hosting;
using xRate.Presentation.Launch;

namespace xRate.Presentation.Tests.Launch;

/// <summary>Phase 11 : options de démo --range=3m|max et --compare=A,B.</summary>
public class LaunchOptionsCompareTests
{
    [Fact]
    public void Compare_IsParsed()
    {
        var options = LaunchOptionsParser.Parse(["--demo", "--compare=GBP,JPY"], null);

        Assert.True(options.Demo);
        Assert.Equal(DemoProfile.Create(compare: ["GBP", "JPY"]), options.Profile);
        Assert.True(options.Profile?.IsChartCompare);
    }

    [Theory]
    [InlineData("--range=3m", HistoryRange.ThreeMonths)]
    [InlineData("--range=max", HistoryRange.Max)]
    public void NewRanges_AreParsed(string arg, HistoryRange expected)
    {
        var options = LaunchOptionsParser.Parse(["--demo", arg], null);

        Assert.Equal(expected, options.Profile?.ChartRange);
    }

    [Fact]
    public void Compare_WithMaxRange()
    {
        var options = LaunchOptionsParser.Parse(["--demo", "--range=max", "--compare=JPY,GBP"], null);

        Assert.Equal(DemoProfile.Create(range: HistoryRange.Max, compare: ["JPY", "GBP"]), options.Profile);
    }

    [Fact]
    public void Compare_IgnoredOutsideDemo()
    {
        Assert.Equal(LaunchOptions.Default, LaunchOptionsParser.Parse(["--compare=GBP,JPY"], null));
        Assert.Null(LaunchOptionsParser.Parse(["--lang=fr", "--compare=GBP"], null).Profile);
    }

    [Theory]
    [InlineData("--compare=GBP,ARS")]
    [InlineData("--compare=")]
    public void Compare_InvalidValue_FallsBackToSeed(string arg)
    {
        var options = LaunchOptionsParser.Parse(["--demo", arg], null);

        Assert.True(options.Profile is null || options.Profile == DemoProfile.Default, arg);
    }
}
