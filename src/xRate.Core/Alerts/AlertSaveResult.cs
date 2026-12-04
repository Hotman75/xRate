namespace xRate.Core.Alerts;

/// <summary>Outcome of an add or update by <see cref="IAlertManager"/>.</summary>
/// <param name="Error"><see cref="AlertValidationError.None"/> when saved; otherwise why it was refused.</param>
/// <param name="Alert">Saved alert; null when refused.</param>
public readonly record struct AlertSaveResult(AlertValidationError Error, RateAlert? Alert);
