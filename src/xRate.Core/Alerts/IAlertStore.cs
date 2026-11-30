namespace xRate.Core.Alerts;

/// <summary>Persistence of the alerts (alerts.json, shared with the background task).</summary>
public interface IAlertStore
{
    /// <summary>All alerts; empty when the file is missing or invalid.</summary>
    Task<IReadOnlyList<RateAlert>> LoadAsync(CancellationToken ct);

    /// <summary>Replaces all alerts (atomic write).</summary>
    Task SaveAsync(IReadOnlyList<RateAlert> alerts, CancellationToken ct);

    /// <summary>
    /// Runs <paramref name="action"/> under the cross-process alerts lock (app + background task), so that a
    /// load-modify-save cycle is never interleaved with another one. Not reentrant.
    /// Throws <see cref="TimeoutException"/> when the lock stays held by another process too long.
    /// </summary>
    Task<T> WithLockAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct);
}
