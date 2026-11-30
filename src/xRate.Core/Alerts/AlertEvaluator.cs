namespace xRate.Core.Alerts;

/// <summary>
/// Pure evaluation of one alert against the current rate.
/// <list type="bullet">
/// <item>The alert triggers when the rate CROSSES the threshold: <see cref="RateAlert.LastSide"/> goes from the
/// other side to <see cref="RateAlert.Direction"/>. No new trigger while the rate stays on the same side.</item>
/// <item>Sides are inclusive towards the target: for <see cref="AlertDirection.Above"/>, rate &gt;= threshold is
/// "Above"; for <see cref="AlertDirection.Below"/>, rate &lt;= threshold is "Below".</item>
/// <item>First observed rate (<c>LastSide == null</c>): only initializes <c>LastSide</c>, never triggers,
/// even if the threshold is already crossed. Choice: an alert means "tell me when it happens", and the user
/// creating an already-crossed alert sees the current rate on screen; triggering at once would be noise.
/// The UI may initialize <c>LastSide</c> at creation with the displayed rate (see <see cref="SideOf"/>).</item>
/// <item><c>Rearm == false</c>: the alert is disabled after its trigger (one shot).</item>
/// <item>Invalid rate (&lt;= 0, NaN, infinite) or disabled alert: ignored, alert unchanged.</item>
/// <item>Anti-spam: no two triggers less than <see cref="Cooldown"/> apart for the same alert. A crossing
/// during the cooldown is deferred (<c>LastSide</c> is kept), so it triggers at the first check after the
/// cooldown if the rate is still beyond the threshold.</item>
/// </list>
/// </summary>
public static class AlertEvaluator
{
    /// <summary>Minimum delay between two triggers of the same alert.</summary>
    public static readonly TimeSpan Cooldown = TimeSpan.FromHours(1);

    /// <summary>Evaluates <paramref name="alert"/> with <paramref name="rate"/> (1 Base = rate Quote).</summary>
    public static AlertEvaluation Evaluate(RateAlert alert, double rate, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(alert);

        if (!alert.IsEnabled || !IsValidRate(rate)) return new AlertEvaluation(false, alert);

        AlertDirection side = SideOf(alert, rate);

        if (alert.LastSide is not { } lastSide)
            return new AlertEvaluation(false, alert with { LastSide = side });

        bool crossed = side == alert.Direction && lastSide != alert.Direction;
        if (!crossed)
            return new AlertEvaluation(false, side == lastSide ? alert : alert with { LastSide = side });

        if (IsInCooldown(alert.LastTriggeredUtc, nowUtc))
            return new AlertEvaluation(false, alert);

        return new AlertEvaluation(true, alert with
        {
            LastSide = side,
            LastTriggeredUtc = nowUtc,
            IsEnabled = alert.Rearm
        });
    }

    /// <summary>Side of the threshold for <paramref name="rate"/>, inclusive towards the alert direction.</summary>
    public static AlertDirection SideOf(RateAlert alert, double rate)
    {
        ArgumentNullException.ThrowIfNull(alert);

        return alert.Direction == AlertDirection.Above
            ? (rate >= alert.Threshold ? AlertDirection.Above : AlertDirection.Below)
            : (rate <= alert.Threshold ? AlertDirection.Below : AlertDirection.Above);
    }

    /// <summary>True for a finite rate &gt; 0.</summary>
    public static bool IsValidRate(double rate) => double.IsFinite(rate) && rate > 0;

    /// <summary>
    /// A last trigger in the future (clock moved back) does not block the alert: only
    /// 0 &lt;= elapsed &lt; <see cref="Cooldown"/> counts as cooldown.
    /// </summary>
    private static bool IsInCooldown(DateTime? lastTriggeredUtc, DateTime nowUtc)
    {
        if (lastTriggeredUtc is not { } last) return false;
        TimeSpan elapsed = nowUtc - last;
        return elapsed >= TimeSpan.Zero && elapsed < Cooldown;
    }
}
