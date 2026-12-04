using xRate.Core.Currencies;

namespace xRate.Core.Alerts;

/// <summary>Validation rules of the alerts (creation, editing, loading and saving).</summary>
public static class AlertValidator
{
    /// <summary>Maximum number of alerts kept in alerts.json.</summary>
    public const int MaxAlerts = 50;

    /// <summary>
    /// Checks one alert: non-empty id, valid and distinct codes (<see cref="CurrencyCode.TryParse"/>),
    /// finite threshold &gt; 0, known direction.
    /// </summary>
    public static AlertValidationError Validate(RateAlert alert)
    {
        ArgumentNullException.ThrowIfNull(alert);

        if (alert.Id == Guid.Empty) return AlertValidationError.EmptyId;
        if (!CurrencyCode.TryParse(alert.Base, out var @base)) return AlertValidationError.InvalidBase;
        if (!CurrencyCode.TryParse(alert.Quote, out var quote)) return AlertValidationError.InvalidQuote;
        if (@base == quote) return AlertValidationError.SameCurrency;
        if (!double.IsFinite(alert.Threshold) || alert.Threshold <= 0) return AlertValidationError.InvalidThreshold;
        if (!Enum.IsDefined(alert.Direction)) return AlertValidationError.InvalidDirection;
        if (alert.LastSide is { } side && !Enum.IsDefined(side)) return AlertValidationError.InvalidDirection;
        return AlertValidationError.None;
    }

    /// <summary>Checks a whole list: at most <see cref="MaxAlerts"/>, unique ids, every alert valid.</summary>
    public static AlertValidationError ValidateList(IReadOnlyList<RateAlert> alerts)
    {
        ArgumentNullException.ThrowIfNull(alerts);

        if (alerts.Count > MaxAlerts) return AlertValidationError.TooManyAlerts;

        var ids = new HashSet<Guid>();
        foreach (var alert in alerts)
        {
            var error = Validate(alert);
            if (error != AlertValidationError.None) return error;
            if (!ids.Add(alert.Id)) return AlertValidationError.DuplicateId;
        }
        return AlertValidationError.None;
    }

    /// <summary>True when one more alert can be added to <paramref name="existingCount"/> alerts.</summary>
    public static bool CanAdd(int existingCount) => existingCount < MaxAlerts;

    /// <summary>Same alert with upper-case, trimmed codes. Call only on a valid alert.</summary>
    public static RateAlert Normalize(RateAlert alert)
    {
        ArgumentNullException.ThrowIfNull(alert);

        return alert with
        {
            Base = CurrencyCode.Parse(alert.Base).Value,
            Quote = CurrencyCode.Parse(alert.Quote).Value
        };
    }
}
