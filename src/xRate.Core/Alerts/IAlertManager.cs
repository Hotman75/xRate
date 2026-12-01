namespace xRate.Core.Alerts;

/// <summary>
/// Alert edits made by the UI: each write is a load-modify-save cycle under the cross-process alerts lock
/// (<see cref="IAlertStore.WithLockAsync{T}"/>), validated by <see cref="AlertValidator"/>.
/// </summary>
public interface IAlertManager
{
    /// <summary>Raised after a successful write (add, update, delete, enable/disable). May be raised on any thread.</summary>
    event EventHandler? Changed;

    /// <summary>All alerts; empty when the file is missing or unreadable.</summary>
    Task<IReadOnlyList<RateAlert>> ListAsync(CancellationToken ct);

    /// <summary>
    /// Adds an enabled alert. <c>LastSide</c> = side of <paramref name="currentRate"/> (null when unknown).
    /// Refused (nothing written) when the draft is invalid or the list is full.
    /// </summary>
    Task<AlertSaveResult> AddAsync(AlertDraft d, double? currentRate, CancellationToken ct);

    /// <summary>
    /// Replaces the alert <paramref name="id"/>: <c>LastSide</c> recomputed from <paramref name="currentRate"/>,
    /// <c>LastTriggeredUtc</c> cleared, alert enabled again.
    /// </summary>
    Task<AlertSaveResult> UpdateAsync(Guid id, AlertDraft d, double? currentRate, CancellationToken ct);

    /// <summary>Deletes the alert <paramref name="id"/>; false when absent or not written.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Enables or disables the alert <paramref name="id"/> (enabling recomputes <c>LastSide</c> from
    /// <paramref name="currentRate"/>); false when absent or not written.
    /// </summary>
    Task<bool> SetEnabledAsync(Guid id, bool enabled, double? currentRate, CancellationToken ct);
}
