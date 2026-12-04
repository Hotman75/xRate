namespace xRate.Core.Alerts;

/// <summary>An alert triggered by a check, with the rate that triggered it (shown in the notification).</summary>
/// <param name="Alert">Triggered alert, in its updated (saved) state.</param>
/// <param name="Rate">Rate of 1 <see cref="RateAlert.Base"/> in <see cref="RateAlert.Quote"/> at the check.</param>
public sealed record AlertHit(RateAlert Alert, double Rate);
