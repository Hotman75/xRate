namespace xRate.Core.Alerts;

/// <summary>What the user entered in the alert editor (before validation and save by <see cref="IAlertManager"/>).</summary>
/// <param name="Base">Base currency code.</param>
/// <param name="Quote">Quote currency code.</param>
/// <param name="Direction">Triggers when the rate goes above or below <paramref name="Threshold"/>.</param>
/// <param name="Threshold">Threshold rate.</param>
/// <param name="Rearm">True = "Notify me every time"; false = one shot.</param>
public sealed record AlertDraft(string Base, string Quote, AlertDirection Direction, double Threshold, bool Rearm);
