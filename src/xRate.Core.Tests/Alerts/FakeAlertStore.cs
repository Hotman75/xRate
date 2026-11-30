using xRate.Core.Alerts;

namespace xRate.Core.Tests.Alerts;

/// <summary>In-memory store whose failures are configurable.</summary>
internal sealed class FakeAlertStore(IReadOnlyList<RateAlert> alerts) : IAlertStore
{
    public IReadOnlyList<RateAlert> Alerts { get; set; } = alerts;
    public Exception? LoadError { get; set; }
    public Exception? SaveError { get; set; }
    public Exception? LockError { get; set; }
    public int SaveCount { get; private set; }

    /// <summary>Called inside the lock before the action (simulates an edit by the other process).</summary>
    public Action? OnLockAcquired { get; set; }

    public Task<IReadOnlyList<RateAlert>> LoadAsync(CancellationToken ct) =>
        LoadError is null ? Task.FromResult(Alerts) : Task.FromException<IReadOnlyList<RateAlert>>(LoadError);

    public Task SaveAsync(IReadOnlyList<RateAlert> alerts, CancellationToken ct)
    {
        if (SaveError is not null) return Task.FromException(SaveError);
        SaveCount++;
        Alerts = alerts;
        return Task.CompletedTask;
    }

    public Task<T> WithLockAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
    {
        if (LockError is not null) return Task.FromException<T>(LockError);
        OnLockAcquired?.Invoke();
        return action(ct);
    }
}
