namespace xRate.Core.Alerts;

/// <summary>
/// Alert edits made by the UI. Each write = <see cref="IAlertStore.WithLockAsync{T}"/> (cross-process mutex
/// shared with the background task), reload, mutation, save; <see cref="Changed"/> is raised after the lock
/// is released. Never throws except for a canceled token: a lock timeout or a write failure gives
/// <see cref="AlertValidationError.SaveFailed"/> (or false).
/// </summary>
public sealed class AlertManager : IAlertManager
{
    private readonly IAlertStore _store;

    public AlertManager(IAlertStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    public event EventHandler? Changed;

    public async Task<IReadOnlyList<RateAlert>> ListAsync(CancellationToken ct)
    {
        try
        {
            return await _store.LoadAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"AlertManager: list failed: {ex.Message}");
            return [];
        }
    }

    public async Task<AlertSaveResult> AddAsync(AlertDraft d, double? currentRate, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(d);

        var candidate = FromDraft(Guid.NewGuid(), d);
        var error = AlertValidator.Validate(candidate);
        if (error != AlertValidationError.None) return new AlertSaveResult(error, null);

        var alert = AlertValidator.Normalize(candidate) with { LastSide = SideOf(candidate, currentRate) };

        var result = await WriteAsync(async c =>
        {
            var alerts = await _store.LoadAsync(c).ConfigureAwait(false);
            if (!AlertValidator.CanAdd(alerts.Count))
                return (new AlertSaveResult(AlertValidationError.TooManyAlerts, null), false);

            await _store.SaveAsync([.. alerts, alert], c).ConfigureAwait(false);
            return (new AlertSaveResult(AlertValidationError.None, alert), true);
        }, new AlertSaveResult(AlertValidationError.SaveFailed, null), ct).ConfigureAwait(false);

        return result;
    }

    public async Task<AlertSaveResult> UpdateAsync(Guid id, AlertDraft d, double? currentRate, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(d);

        var candidate = FromDraft(id, d);
        var error = AlertValidator.Validate(candidate);
        if (error != AlertValidationError.None) return new AlertSaveResult(error, null);

        var alert = AlertValidator.Normalize(candidate) with { LastSide = SideOf(candidate, currentRate) };

        return await WriteAsync(async c =>
        {
            var alerts = await _store.LoadAsync(c).ConfigureAwait(false);
            int index = IndexOf(alerts, id);
            if (index < 0) return (new AlertSaveResult(AlertValidationError.NotFound, null), false);

            var updated = alerts.ToList();
            updated[index] = alert;
            await _store.SaveAsync(updated, c).ConfigureAwait(false);
            return (new AlertSaveResult(AlertValidationError.None, alert), true);
        }, new AlertSaveResult(AlertValidationError.SaveFailed, null), ct).ConfigureAwait(false);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken ct) =>
        WriteAsync(async c =>
        {
            var alerts = await _store.LoadAsync(c).ConfigureAwait(false);
            int index = IndexOf(alerts, id);
            if (index < 0) return (false, false);

            var updated = alerts.ToList();
            updated.RemoveAt(index);
            await _store.SaveAsync(updated, c).ConfigureAwait(false);
            return (true, true);
        }, false, ct);

    public Task<bool> SetEnabledAsync(Guid id, bool enabled, double? currentRate, CancellationToken ct) =>
        WriteAsync(async c =>
        {
            var alerts = await _store.LoadAsync(c).ConfigureAwait(false);
            int index = IndexOf(alerts, id);
            if (index < 0) return (false, false);

            var alert = alerts[index];
            if (alert.IsEnabled == enabled) return (true, false);   // already in that state: nothing to write

            var updated = alerts.ToList();
            updated[index] = enabled
                ? alert with { IsEnabled = true, LastSide = SideOf(alert, currentRate) }
                : alert with { IsEnabled = false };
            await _store.SaveAsync(updated, c).ConfigureAwait(false);
            return (true, true);
        }, false, ct);

    /// <summary>
    /// Runs <paramref name="mutation"/> under the alerts lock; it returns the result and whether something
    /// was written. Raises <see cref="Changed"/> after the lock when written; <paramref name="failed"/> on any
    /// failure but cancellation.
    /// </summary>
    private async Task<T> WriteAsync<T>(Func<CancellationToken, Task<(T Result, bool Written)>> mutation, T failed, CancellationToken ct)
    {
        (T Result, bool Written) outcome;
        try
        {
            outcome = await _store.WithLockAsync(mutation, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"AlertManager: write failed: {ex.Message}");
            return failed;
        }

        if (outcome.Written) Changed?.Invoke(this, EventArgs.Empty);
        return outcome.Result;
    }

    /// <summary>Enabled alert from the draft, never triggered, side unknown.</summary>
    private static RateAlert FromDraft(Guid id, AlertDraft d) =>
        new(id, d.Base?.Trim() ?? string.Empty, d.Quote?.Trim() ?? string.Empty, d.Direction, d.Threshold,
            IsEnabled: true, d.Rearm, LastTriggeredUtc: null, LastSide: null);

    /// <summary>Side of <paramref name="rate"/> for <paramref name="alert"/>; null when the rate is unknown or invalid.</summary>
    private static AlertDirection? SideOf(RateAlert alert, double? rate) =>
        rate is { } r && AlertEvaluator.IsValidRate(r) ? AlertEvaluator.SideOf(alert, r) : null;

    private static int IndexOf(IReadOnlyList<RateAlert> alerts, Guid id)
    {
        for (int i = 0; i < alerts.Count; i++)
        {
            if (alerts[i].Id == id) return i;
        }
        return -1;
    }
}
