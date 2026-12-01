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
    TooManyAlerts,

    /// <summary>The alert to update no longer exists (deleted meanwhile, possibly by another process).</summary>
    NotFound,

    /// <summary>Not written: alerts lock timed out (held by another process) or the file could not be saved.</summary>
    SaveFailed
}
