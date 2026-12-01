namespace xRate.Core.Alerts;

/// <summary>One alert check (app after a sync, or background task), returning the triggered alerts with their rate.</summary>
public interface IAlertChecker
{
    /// <summary>
    /// Runs one check: evaluates the active alerts, saves the changes and returns the triggered alerts
    /// with the rate that triggered each of them. Never throws: any failure gives an empty list.
    /// </summary>
    Task<IReadOnlyList<AlertHit>> CheckWithRatesAsync(CancellationToken ct);
}
