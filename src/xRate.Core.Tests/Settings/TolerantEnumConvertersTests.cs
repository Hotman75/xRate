using System.Text.Json;
using xRate.Core.History;
using xRate.Core.Settings;

namespace xRate.Core.Tests.Settings;

/// <summary>
/// ChartRange and Theme are read tolerantly (unknown value → fallback value, never an exception)
/// and are written by name, as before, with the generated JSON context.
/// </summary>
public sealed class TolerantEnumConvertersTests
{
    private static AppPreferences Read(string json) =>
        JsonSerializer.Deserialize(json, PreferencesJsonContext.Default.AppPreferences)!;

    [Theory]
    [InlineData("\"Week\"", HistoryRange.Week)]
    [InlineData("\"Month\"", HistoryRange.Month)]
    [InlineData("\"ThreeMonths\"", HistoryRange.ThreeMonths)]
    [InlineData("\"Year\"", HistoryRange.Year)]
    [InlineData("\"FiveYears\"", HistoryRange.FiveYears)]
    [InlineData("\"Max\"", HistoryRange.Max)]
    [InlineData("\"threemonths\"", HistoryRange.ThreeMonths)]
    [InlineData("\" max \"", HistoryRange.Max)]
    [InlineData("2", HistoryRange.Year)]
    [InlineData("5", HistoryRange.Max)]
    public void ChartRange_KnownValue_IsRead(string value, HistoryRange expected)
    {
        Assert.Equal(expected, Read($$"""{ "ChartRange": {{value}} }""").ChartRange);
    }

    [Theory]
    [InlineData("\"Day\"")]
    [InlineData("\"TenYears\"")]
    [InlineData("\"\"")]
    [InlineData("\"3\"")]
    [InlineData("\"Week, Month\"")]
    [InlineData("42")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("null")]
    [InlineData("true")]
    [InlineData("{ \"x\": 1 }")]
    [InlineData("[1, 2]")]
    public void ChartRange_UnknownValue_ReadsAsMonth_AndKeepsTheRest(string value)
    {
        var p = Read($$"""{ "SourceCurrency": "GBP", "ChartRange": {{value}}, "Favorites": ["USD"] }""");

        Assert.Equal(HistoryRange.Month, p.ChartRange);
        Assert.Equal("GBP", p.SourceCurrency);
        Assert.Equal(["USD"], p.Favorites);
    }

    [Theory]
    [InlineData(HistoryRange.ThreeMonths, "\"ChartRange\": \"ThreeMonths\"")]
    [InlineData(HistoryRange.Max, "\"ChartRange\": \"Max\"")]
    [InlineData(HistoryRange.FiveYears, "\"ChartRange\": \"FiveYears\"")]
    [InlineData((HistoryRange)42, "\"ChartRange\": \"Month\"")]
    public void ChartRange_IsWrittenByName(HistoryRange range, string expected)
    {
        string json = JsonSerializer.Serialize(new AppPreferences { ChartRange = range }, PreferencesJsonContext.Default.AppPreferences);
        Assert.Contains(expected, json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"Comma\"", CopyDecimalSeparator.Comma)]
    [InlineData("\"period\"", CopyDecimalSeparator.Period)]
    [InlineData("\"Automatic\"", CopyDecimalSeparator.Automatic)]
    [InlineData("\"Semicolon\"", CopyDecimalSeparator.Automatic)]
    [InlineData("42", CopyDecimalSeparator.Automatic)]
    [InlineData("null", CopyDecimalSeparator.Automatic)]
    [InlineData("{ \"x\": 1 }", CopyDecimalSeparator.Automatic)]
    public void CopyDecimalSeparator_IsReadWithTolerance(string value, CopyDecimalSeparator expected)
    {
        var p = Read($$"""{ "CopyDecimalSeparator": {{value}}, "SourceCurrency": "CAD" }""");

        Assert.Equal(expected, p.CopyDecimalSeparator);
        Assert.Equal("CAD", p.SourceCurrency);
    }

    [Fact]
    public void CopyDecimalSeparator_MissingField_IsAutomatic_AndWrittenByName()
    {
        Assert.Equal(CopyDecimalSeparator.Automatic, Read("""{ "SourceCurrency": "CAD" }""").CopyDecimalSeparator);

        string json = JsonSerializer.Serialize(new AppPreferences { CopyDecimalSeparator = CopyDecimalSeparator.Comma }, PreferencesJsonContext.Default.AppPreferences);
        Assert.Contains("\"CopyDecimalSeparator\": \"Comma\"", json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"Dark\"", AppTheme.Dark)]
    [InlineData("\"light\"", AppTheme.Light)]
    [InlineData("\"Neon\"", AppTheme.System)]
    [InlineData("42", AppTheme.System)]
    [InlineData("null", AppTheme.System)]
    [InlineData("[\"Dark\"]", AppTheme.System)]
    public void Theme_IsReadWithTolerance(string value, AppTheme expected)
    {
        var p = Read($$"""{ "Theme": {{value}}, "SourceCurrency": "CAD" }""");

        Assert.Equal(expected, p.Theme);
        Assert.Equal("CAD", p.SourceCurrency);
    }

    [Fact]
    public void Theme_IsWrittenByName()
    {
        string json = JsonSerializer.Serialize(new AppPreferences { Theme = AppTheme.Dark }, PreferencesJsonContext.Default.AppPreferences);
        Assert.Contains("\"Theme\": \"Dark\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Converters_FallBackToTheDefaultsOfAppPreferences()
    {
        var defaults = new AppPreferences();
        Assert.Equal(defaults.ChartRange, new HistoryRangeJsonConverter().Fallback);
        Assert.Equal(defaults.Theme, new AppThemeJsonConverter().Fallback);
    }
}
