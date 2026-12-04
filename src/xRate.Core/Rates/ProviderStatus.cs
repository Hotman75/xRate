namespace xRate.Core.Rates;

/// <summary>Outcome of a provider call, used by <see cref="FailoverRateProvider"/> to decide on a fallback.</summary>
internal enum ProviderStatus
{
    /// <summary>Data returned.</summary>
    Ok,

    /// <summary>The source answered but has no data (unknown code, empty range, unsupported request): no fallback.</summary>
    NoData,

    /// <summary>The source could not be reached or answered with an error (timeout, 5xx, 429, invalid body): fallback.</summary>
    Unavailable
}
