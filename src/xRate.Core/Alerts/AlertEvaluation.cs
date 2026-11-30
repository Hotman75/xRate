namespace xRate.Core.Alerts;

/// <summary>Result of <see cref="AlertEvaluator.Evaluate"/>.</summary>
/// <param name="Triggered">True = notify the user.</param>
/// <param name="Alert">Alert to persist (same instance when nothing changed).</param>
public readonly record struct AlertEvaluation(bool Triggered, RateAlert Alert);
