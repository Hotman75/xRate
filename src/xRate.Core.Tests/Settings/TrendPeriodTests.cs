using System.Text.Json;
using xRate.Core.History;
using xRate.Core.Settings;

namespace xRate.Core.Tests.Settings;

/// <summary>"Trend period" setting: tolerant read (unknown value → 1 week), written by name, mapping to a range.</summary>
public sealed class TrendPeriodTests
{
    private static AppPreferences Read(string json) =>
        JsonSerializer.Deserialize(json, PreferencesJsonContext.Default.AppPreferences)!;

    [Fact]
    public void Default_IsOneWeek()
    {
        Assert.Equal(TrendPeriod.Week, new AppPreferences().TrendPeriod);
        Assert.Equal(TrendPeriod.Week, Read("{}").TrendPeriod);
    }

    [Theory]
    [InlineData("\"Week\"", TrendPeriod.Week)]
    [InlineData("\"Month\"", TrendPeriod.Month)]
    [InlineData("\"ThreeMonths\"", TrendPeriod.ThreeMonths)]
    [InlineData("\"Year\"", TrendPeriod.Year)]
    [InlineData("\" year \"", TrendPeriod.Year)]
    [InlineData("1", TrendPeriod.Month)]
    public void KnownValue_IsRead(string value, TrendPeriod expected)
    {
        Assert.Equal(expected, Read($$"""{ "TrendPeriod": {{value}} }""").TrendPeriod);
    }

    [Theory]
    [InlineData("\"FiveYears\"")]
    [InlineData("\"Day\"")]
    [InlineData("\"\"")]
    [InlineData("42")]
    [InlineData("-1")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("{}")]
    public void UnknownValue_ReadsAsOneWeek_WithoutLosingOtherSettings(string value)
    {
        var p = Read($$"""{ "TrendPeriod": {{value}}, "ShowSparklines": false }""");

        Assert.Equal(TrendPeriod.Week, p.TrendPeriod);
        Assert.False(p.ShowSparklines);
    }

    [Fact]
    public void RoundTrip_WrittenByName()
    {
        var json = JsonSerializer.Serialize(new AppPreferences { TrendPeriod = TrendPeriod.ThreeMonths },
            PreferencesJsonContext.Default.AppPreferences);

        Assert.Contains("\"TrendPeriod\": \"ThreeMonths\"", json.Replace("\":\"", "\": \"", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Equal(TrendPeriod.ThreeMonths, Read(json).TrendPeriod);
    }

    [Fact]
    public void Sanitizer_UndefinedValue_BecomesOneWeek()
    {
        var p = PreferencesSanitizer.Sanitize(new AppPreferences { TrendPeriod = (TrendPeriod)42 });

        Assert.Equal(TrendPeriod.Week, p.TrendPeriod);
    }

    [Theory]
    [InlineData(TrendPeriod.Week, HistoryRange.Week)]
    [InlineData(TrendPeriod.Month, HistoryRange.Month)]
    [InlineData(TrendPeriod.ThreeMonths, HistoryRange.ThreeMonths)]
    [InlineData(TrendPeriod.Year, HistoryRange.Year)]
    [InlineData((TrendPeriod)42, HistoryRange.Week)]
    public void ToHistoryRange_MapsEachPeriod(TrendPeriod period, HistoryRange expected)
    {
        Assert.Equal(expected, period.ToHistoryRange());
    }

    [Fact]
    public void OrDefault_UndefinedValue_IsOneWeek()
    {
        Assert.Equal(TrendPeriod.Year, TrendPeriod.Year.OrDefault());
        Assert.Equal(TrendPeriod.Week, ((TrendPeriod)(-1)).OrDefault());
    }
}
