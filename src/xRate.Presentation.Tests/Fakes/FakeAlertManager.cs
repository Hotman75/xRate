using xRate.Core.Alerts;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>
/// Alert manager in memory: records the calls, writes into the shared <see cref="FakeAlertStore"/> and raises
/// <see cref="Changed"/> after each successful write.
/// </summary>
internal sealed class FakeAlertManager(FakeAlertStore store) : IAlertManager
{
    public event EventHandler? Changed;

    public List<string> Calls { get; } = [];

    /// <summary>Last current rate received by a write.</summary>
    public double? LastRate { get; private set; }

    /// <summary>Error returned by AddAsync / UpdateAsync instead of writing; None = write.</summary>
    public AlertValidationError ForcedError { get; set; }

    /// <summary>Exception thrown by the writes; null = success.</summary>
    public Exception? WriteFailure { get; set; }

    public int ListCount { get; private set; }

    public Task<IReadOnlyList<RateAlert>> ListAsync(CancellationToken ct)
    {
        ListCount++;
        return store.LoadAsync(ct);
    }

    public Task<AlertSaveResult> AddAsync(AlertDraft d, double? currentRate, CancellationToken ct)
    {
        Calls.Add(FormattableString.Invariant($"Add:{d.Base}/{d.Quote}:{d.Direction}:{d.Threshold}:{d.Rearm}"));
        LastRate = currentRate;
        if (WriteFailure is { } failure) throw failure;
        if (ForcedError != AlertValidationError.None) return Task.FromResult(new AlertSaveResult(ForcedError, null));
        if (!AlertValidator.CanAdd(store.Alerts.Count))
            return Task.FromResult(new AlertSaveResult(AlertValidationError.TooManyAlerts, null));

        var alert = new RateAlert(Guid.NewGuid(), d.Base, d.Quote, d.Direction, d.Threshold, true, d.Rearm, null, null);
        store.Alerts.Add(alert);
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.FromResult(new AlertSaveResult(AlertValidationError.None, alert));
    }

    public Task<AlertSaveResult> UpdateAsync(Guid id, AlertDraft d, double? currentRate, CancellationToken ct)
    {
        Calls.Add(FormattableString.Invariant($"Update:{id}:{d.Direction}:{d.Threshold}:{d.Rearm}"));
        LastRate = currentRate;
        if (WriteFailure is { } failure) throw failure;
        if (ForcedError != AlertValidationError.None) return Task.FromResult(new AlertSaveResult(ForcedError, null));
        int index = store.Alerts.FindIndex(a => a.Id == id);
        if (index < 0) return Task.FromResult(new AlertSaveResult(AlertValidationError.EmptyId, null));

        var alert = store.Alerts[index] with
        {
            Direction = d.Direction,
            Threshold = d.Threshold,
            Rearm = d.Rearm,
            IsEnabled = true,
            LastTriggeredUtc = null
        };
        store.Alerts[index] = alert;
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.FromResult(new AlertSaveResult(AlertValidationError.None, alert));
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken ct)
    {
        Calls.Add($"Delete:{id}");
        if (WriteFailure is { } failure) throw failure;
        bool removed = store.Alerts.RemoveAll(a => a.Id == id) > 0;
        if (removed) Changed?.Invoke(this, EventArgs.Empty);
        return Task.FromResult(removed);
    }

    public Task<bool> SetEnabledAsync(Guid id, bool enabled, double? currentRate, CancellationToken ct)
    {
        Calls.Add($"SetEnabled:{id}:{enabled}");
        LastRate = currentRate;
        if (WriteFailure is { } failure) throw failure;
        int index = store.Alerts.FindIndex(a => a.Id == id);
        if (index < 0) return Task.FromResult(false);
        store.Alerts[index] = store.Alerts[index] with { IsEnabled = enabled };
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.FromResult(true);
    }

    /// <summary>Simulates a write by the other process.</summary>
    public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
