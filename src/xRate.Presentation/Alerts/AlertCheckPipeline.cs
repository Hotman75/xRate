using xRate.Core.Alerts;
using xRate.Core.Helpers;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Alerts;

/// <summary>
/// One alert check followed by its notifications, shared by the app (after a sync) and the background task:
/// <list type="number">
/// <item><see cref="IAlertChecker.CheckWithRatesAsync"/> (cross-process lock and reload inside the checker);</item>
/// <item>at most <see cref="MaxToastsPerRun"/> notifications, one per alert; beyond, one summary notification
/// counting the others ("2 rate alerts reached"); nothing shown when the notifier is unavailable;</item>
/// <item>resynchronization of the background task (a one-shot alert may have turned itself off).</item>
/// </list>
/// <see cref="RunAsync"/> never throws.
/// </summary>
public sealed class AlertCheckPipeline
{
    /// <summary>Maximum individual notifications per check.</summary>
    public const int MaxToastsPerRun = 3;

    private readonly IAlertChecker _checker;
    private readonly AlertNotificationComposer _composer;
    private readonly IAlertNotifier _notifier;
    private readonly AlertScheduleSynchronizer _schedule;

    public AlertCheckPipeline(
        IAlertChecker checker,
        AlertNotificationComposer composer,
        IAlertNotifier notifier,
        AlertScheduleSynchronizer schedule)
    {
        ArgumentNullException.ThrowIfNull(checker);
        ArgumentNullException.ThrowIfNull(composer);
        ArgumentNullException.ThrowIfNull(notifier);
        ArgumentNullException.ThrowIfNull(schedule);
        _checker = checker;
        _composer = composer;
        _notifier = notifier;
        _schedule = schedule;
    }

    /// <summary>Runs one check; returns the triggered alerts (empty on failure or cancellation). Never throws.</summary>
    public async Task<IReadOnlyList<AlertHit>> RunAsync(CancellationToken ct)
    {
        IReadOnlyList<AlertHit> hits;
        try
        {
            hits = await _checker.CheckWithRatesAsync(ct).ConfigureAwait(false) ?? [];
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AlertCheckPipeline: check failed: {ex.Message}");
            hits = [];
        }

        if (hits.Count > 0) Notify(hits);

        try
        {
            await _schedule.SyncAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AlertCheckPipeline: schedule not synchronized: {ex.Message}");
        }
        return hits;
    }

    private void Notify(IReadOnlyList<AlertHit> hits)
    {
        try
        {
            if (!_notifier.IsAvailable) return;

            var culture = UserCulture.Current;
            int shown = Math.Min(hits.Count, MaxToastsPerRun);
            for (int i = 0; i < shown; i++) _notifier.Show(_composer.Compose(hits[i], culture));

            int rest = hits.Count - shown;
            if (rest > 0) _notifier.Show(_composer.Summary(rest));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AlertCheckPipeline: notification failed: {ex.Message}");
        }
    }
}
