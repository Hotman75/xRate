using xRate.Core.Models;
using xRate.Core.Services;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Alerts;

/// <summary>
/// Body of the hourly background task (xRate.RateCheck): refreshes the shared cache, then checks the alerts and
/// notifies (<see cref="AlertCheckPipeline"/>), then pushes the widgets. A failed refresh stops there (no check on
/// old rates, no widget push). The whole run is bounded by <see cref="Budget"/> (Windows stops the task at 30 s).
/// </summary>
public sealed class BackgroundAlertRun
{
    /// <summary>Default time budget of one run.</summary>
    public static readonly TimeSpan Budget = TimeSpan.FromSeconds(25);

    private readonly IRatesService _rates;
    private readonly AlertCheckPipeline _pipeline;
    private readonly IWidgetRefresher _widgets;
    private readonly TimeSpan _budget;

    /// <param name="rates">Rates service (shared cache).</param>
    /// <param name="pipeline">Check and notifications.</param>
    /// <param name="widgets">Widgets to push after the check.</param>
    /// <param name="budget">Time budget (tests); <see cref="Budget"/> by default.</param>
    public BackgroundAlertRun(IRatesService rates, AlertCheckPipeline pipeline, IWidgetRefresher widgets, TimeSpan? budget = null)
    {
        ArgumentNullException.ThrowIfNull(rates);
        ArgumentNullException.ThrowIfNull(pipeline);
        ArgumentNullException.ThrowIfNull(widgets);
        if (budget is { } b && b <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(budget));
        _rates = rates;
        _pipeline = pipeline;
        _widgets = widgets;
        _budget = budget ?? Budget;
    }

    /// <summary>
    /// Runs the task once. True when the rates were refreshed (then checked and pushed); false when the refresh
    /// failed, was canceled or ran out of time. Never throws.
    /// </summary>
    public async Task<bool> RunAsync(CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_budget);
        var token = timeout.Token;

        try
        {
            var status = await _rates.ForceRefreshAsync(token).ConfigureAwait(false);
            if (status != SyncStatus.Ok) return false;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"BackgroundAlertRun: refresh failed: {ex.Message}");
            return false;
        }

        await _pipeline.RunAsync(token).ConfigureAwait(false);

        try
        {
            await _widgets.RefreshAllAsync(token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"BackgroundAlertRun: widgets not pushed: {ex.Message}");
        }
        return true;
    }
}
