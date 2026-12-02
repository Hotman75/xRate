using System.Globalization;
using xRate.Core.Helpers;

namespace xRate.Core.Tests.Helpers;

public class SyncStatusFormatterTests
{
    private static readonly DateTime Now = new(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly CultureInfo British = CultureInfo.GetCultureInfo("en-GB");
    private static readonly CultureInfo American = CultureInfo.GetCultureInfo("en-US");

    [Theory]
    [InlineData(0)]
    [InlineData(59)]
    [InlineData(-30)]      // futur (horloge décalée)
    [InlineData(-7200)]
    public void FormatRelative_UnderOneMinuteOrFuture_ReturnsJustNow(int secondsAgo)
    {
        Assert.Equal("just now", SyncStatusFormatter.FormatRelative(Now.AddSeconds(-secondsAgo), Now, French));
    }

    [Theory]
    [InlineData(1, "1 min ago")]
    [InlineData(5, "5 min ago")]
    [InlineData(59, "59 min ago")]
    [InlineData(60, "1 h ago")]
    [InlineData(185, "3 h ago")]
    [InlineData(23 * 60 + 59, "23 h ago")]
    public void FormatRelative_Recent_ReturnsMinutesOrHours(int minutesAgo, string expected)
    {
        Assert.Equal(expected, SyncStatusFormatter.FormatRelative(Now.AddMinutes(-minutesAgo), Now, French));
    }

    [Fact]
    public void FormatRelative_OlderThanOneDay_ReturnsDayMonthAndTimeOfCulture()
    {
        var when = new DateTime(2026, 11, 27, 14, 5, 0, DateTimeKind.Utc);

        Assert.Equal("on 27/11 at 14:05", SyncStatusFormatter.FormatRelative(when, Now, French, TimeZoneInfo.Utc));
        Assert.Equal("on 27/11 at 14:05", SyncStatusFormatter.FormatRelative(when, Now, British, TimeZoneInfo.Utc));

        string expectedTime = when.ToString(American.DateTimeFormat.ShortTimePattern, American);
        Assert.Equal($"on 11/27 at {expectedTime}", SyncStatusFormatter.FormatRelative(when, Now, American, TimeZoneInfo.Utc));
    }

    [Fact]
    public void FormatRelative_OlderThanOneDay_UsesDisplayTimeZone()
    {
        var when = new DateTime(2026, 11, 27, 23, 30, 0, DateTimeKind.Utc);
        var plusTwo = TimeZoneInfo.CreateCustomTimeZone("UTC+2", TimeSpan.FromHours(2), "UTC+2", "UTC+2");

        Assert.Equal("on 28/11 at 01:30", SyncStatusFormatter.FormatRelative(when, Now, French, plusTwo));
    }

    [Fact]
    public void FormatRatesDate_SameYear_OmitsYear()
    {
        var today = new DateOnly(2026, 11, 29);
        var date = new DateOnly(2026, 11, 27);

        Assert.Equal("27/11", SyncStatusFormatter.FormatRatesDate(date, today, French));
        Assert.Equal("11/27", SyncStatusFormatter.FormatRatesDate(date, today, American));
    }

    [Fact]
    public void FormatRatesDate_OtherYear_IncludesYear()
    {
        var today = new DateOnly(2026, 1, 2);
        var date = new DateOnly(2025, 12, 31);

        Assert.Equal("31/12/2025", SyncStatusFormatter.FormatRatesDate(date, today, French));
    }

    [Theory]
    [InlineData("fr-FR", "dd/MM")]
    [InlineData("en-US", "M/d")]
    [InlineData("ja-JP", "MM/dd")]
    [InlineData("de-DE", "dd.MM.")]
    public void DayMonthPattern_RemovesYearFromShortDate(string cultureName, string expected)
    {
        Assert.Equal(expected, SyncStatusFormatter.DayMonthPattern(CultureInfo.GetCultureInfo(cultureName)));
    }
}
