using xRate.Core.Alerts;

namespace xRate.Core.Hosting;

/// <summary>
/// <see cref="IAlertStore"/> kept in memory only (demo <c>--samples</c>, <see cref="DemoSampleData"/>): same validation
/// as <see cref="AlertStore"/>, an in-process lock instead of the cross-process mutex, nothing ever written.
/// </summary>
internal sealed class DemoAlertStore : IAlertStore
{
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IReadOnlyList<RateAlert> _alerts;

    public DemoAlertStore(IReadOnlyList<RateAlert> initial)
    {
        ArgumentNullException.ThrowIfNull(initial);
        _alerts = Validated(initial);
    }

    public Task<IReadOnlyList<RateAlert>> LoadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate) return Task.FromResult(_alerts);
    }

    public Task SaveAsync(IReadOnlyList<RateAlert> alerts, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(alerts);
        ct.ThrowIfCancellationRequested();
        var copy = Validated(alerts);
        lock (_gate) _alerts = copy;
        return Task.CompletedTask;
    }

    public async Task<T> WithLockAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(action);
        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await action(ct).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    private static IReadOnlyList<RateAlert> Validated(IReadOnlyList<RateAlert> alerts)
    {
        var error = AlertValidator.ValidateList(alerts);
        if (error != AlertValidationError.None)
            throw new ArgumentException($"Invalid alerts: {error}.", nameof(alerts));
        return [.. alerts.Select(AlertValidator.Normalize)];
    }
}
