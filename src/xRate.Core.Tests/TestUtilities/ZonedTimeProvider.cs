namespace xRate.Core.Tests.TestUtilities;

/// <summary>Fixed clock in a given time zone (local date different from the UTC date).</summary>
internal sealed class ZonedTimeProvider(DateTimeOffset utcNow, TimeSpan offset) : TimeProvider
{
    private readonly TimeZoneInfo _zone = TimeZoneInfo.CreateCustomTimeZone($"Test{offset.TotalHours:+0;-0}", offset, "Test", "Test");

    public override DateTimeOffset GetUtcNow() => utcNow;

    public override TimeZoneInfo LocalTimeZone => _zone;
}
