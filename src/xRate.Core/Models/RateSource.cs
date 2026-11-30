namespace xRate.Core.Models;

/// <summary>Origin of the rate carried by a <see cref="ConversionResult"/>.</summary>
public enum RateSource
{
    /// <summary>Fetched from the API for this request.</summary>
    Live,

    /// <summary>Computed from the shared local cache.</summary>
    Cache,

    /// <summary>Same currency on both sides (rate = 1, no data needed).</summary>
    Identity
}
