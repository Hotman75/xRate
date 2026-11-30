namespace xRate.Core.Alerts;

/// <summary>Persistence of the alerts (alerts.json, shared with the background task).</summary>
public interface IAlertStore
{
    /// <summary>All alerts; empty when the file is missing or invalid.</summary>
    Task<IReadOnlyList<RateAlert>> LoadAsync(CancellationToken ct);

    /// <summary>Replaces all alerts (atomic write).</summary>
    Task SaveAsync(IReadOnlyList<RateAlert> alerts, CancellationToken ct);
}
