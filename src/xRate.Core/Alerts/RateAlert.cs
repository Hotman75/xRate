namespace xRate.Core.Alerts;

/// <summary>Rate alert: notify when 1 <paramref name="Base"/> crosses <paramref name="Threshold"/> <paramref name="Quote"/>.</summary>
/// <param name="Id">Unique identifier.</param>
/// <param name="Base">Base currency code.</param>
/// <param name="Quote">Quote currency code.</param>
/// <param name="Direction">Triggers when the rate is above or below the threshold.</param>
/// <param name="Threshold">Threshold rate.</param>
/// <param name="IsEnabled">False = paused.</param>
/// <param name="Rearm">True = triggers again after the rate went back to the other side; false = one shot.</param>
/// <param name="LastTriggeredUtc">Last notification (UTC); null = never.</param>
/// <param name="LastSide">Side of the threshold at the last check; null = never checked.</param>
public sealed record RateAlert(
    Guid Id,
    string Base,
    string Quote,
    AlertDirection Direction,
    double Threshold,
    bool IsEnabled,
    bool Rearm,
    DateTime? LastTriggeredUtc,
    AlertDirection? LastSide);
