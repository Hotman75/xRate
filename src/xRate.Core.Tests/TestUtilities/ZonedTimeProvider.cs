namespace xRate.Core.Tests.TestUtilities;

/// <summary>Horloge fixe dans un fuseau donné (date locale différente de la date UTC).</summary>
internal sealed class ZonedTimeProvider(DateTimeOffset utcNow, TimeSpan offset) : TimeProvider
{
    private readonly TimeZoneInfo _zone = TimeZoneInfo.CreateCustomTimeZone($"Test{offset.TotalHours:+0;-0}", offset, "Test", "Test");

    public override DateTimeOffset GetUtcNow() => utcNow;

    public override TimeZoneInfo LocalTimeZone => _zone;
}
