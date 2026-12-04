using xRate.Core.Alerts;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Alerts store in memory (no lock, no file).</summary>
internal sealed class FakeAlertStore : IAlertStore
{
    public List<RateAlert> Alerts { get; } = [];

    /// <summary>Exception thrown by LoadAsync; null = success.</summary>
    public Exception? LoadFailure { get; set; }

    public int LoadCount { get; private set; }

    public Task<IReadOnlyList<RateAlert>> LoadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        LoadCount++;
        if (LoadFailure is { } failure) throw failure;
        return Task.FromResult<IReadOnlyList<RateAlert>>(Alerts.ToList());
    }

    public Task SaveAsync(IReadOnlyList<RateAlert> alerts, CancellationToken ct)
    {
        Alerts.Clear();
        Alerts.AddRange(alerts);
        return Task.CompletedTask;
    }

    public Task<T> WithLockAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct) => action(ct);
}
