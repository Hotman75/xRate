namespace xRate.Core.Alerts;

/// <summary>Reason why an alert (or a list of alerts) is rejected.</summary>
public enum AlertValidationError
{
    None,
    InvalidBase,
    InvalidQuote,
    SameCurrency,
    InvalidThreshold,
    InvalidDirection,
    EmptyId,
    DuplicateId,
    TooManyAlerts
}
