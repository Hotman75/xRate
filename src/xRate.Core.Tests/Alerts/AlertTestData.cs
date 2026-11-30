using xRate.Core.Alerts;

namespace xRate.Core.Tests.Alerts;

/// <summary>Builders shared by the alert tests.</summary>
internal static class AlertTestData
{
    public static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    public static RateAlert Alert(
        string @base = "EUR",
        string quote = "USD",
        AlertDirection direction = AlertDirection.Above,
        double threshold = 1.10,
        bool isEnabled = true,
        bool rearm = true,
        DateTime? lastTriggeredUtc = null,
        AlertDirection? lastSide = null,
        Guid? id = null) =>
        new(id ?? Guid.NewGuid(), @base, quote, direction, threshold, isEnabled, rearm, lastTriggeredUtc, lastSide);

    /// <summary>Unique lock name so parallel tests never share a mutex.</summary>
    public static string UniqueLockName() => $@"Local\xRate.Tests.Alerts.{Guid.NewGuid():N}";
}
