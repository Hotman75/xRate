using xRate.Core.Alerts;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Alert factory for the tests.</summary>
internal static class TestAlerts
{
    public static RateAlert Create(
        string @base = "EUR", string quote = "USD", AlertDirection direction = AlertDirection.Above,
        double threshold = 1.1, bool enabled = true, bool rearm = false, DateTime? triggered = null) =>
        new(Guid.NewGuid(), @base, quote, direction, threshold, enabled, rearm, triggered, null);

    public static AlertHit Hit(string quote, double rate, AlertDirection direction = AlertDirection.Above, double threshold = 1.1) =>
        new(Create(quote: quote, direction: direction, threshold: threshold), rate);
}
