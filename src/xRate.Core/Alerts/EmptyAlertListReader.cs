namespace xRate.Core.Alerts;

/// <summary>No alert (default of <see cref="Hosting.CoreServices.AlertsReader"/> when not wired).</summary>
public sealed class EmptyAlertListReader : IAlertListReader
{
    public static EmptyAlertListReader Instance { get; } = new();

    private EmptyAlertListReader()
    {
    }

    public IReadOnlyList<RateAlert> Read() => [];
}
