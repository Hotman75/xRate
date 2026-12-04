using System;

namespace xRate.Core.Models;

public class ConversionResult
{
    /// <summary>Age from which <see cref="IsStale"/> becomes true.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(60);

    public RateResponse[]? Rates { get; set; }

    public bool IsOffline { get; set; }

    public DateTime? OfflineDate { get; set; }

    /// <summary>Origin of the rate (API, local cache, or same currency).</summary>
    public RateSource Source { get; set; }

    /// <summary>
    /// Provider that produced the rate (<c>RateSourceNames</c>: "Frankfurter", or "fawazahmed0" after a fallback).
    /// Live: source of the response; cache: source stored in the cache (Frankfurter for an old cache);
    /// null for <see cref="RateSource.Identity"/>.
    /// </summary>
    public string? SourceName { get; set; }

    /// <summary>Publication date of the rates (live: date returned by the API; cache: date stored in the cache).</summary>
    public DateOnly? RatesDate { get; set; }

    /// <summary>When the rates were fetched, in UTC (live: now; cache: last sync). Null if unknown or for <see cref="RateSource.Identity"/>.</summary>
    public DateTime? FetchedAtUtc { get; set; }

    /// <summary>Network status observed while producing this result.</summary>
    public SyncStatus Status { get; set; }

    /// <summary>Clock skew tolerated before a timestamp in the future is considered stale.</summary>
    public static readonly TimeSpan FutureTolerance = TimeSpan.FromMinutes(5);

    /// <summary>
    /// <see cref="IsStaleAt"/> evaluated against the current UTC time on each read.
    /// </summary>
    public bool IsStale => IsStaleAt(DateTime.UtcNow);

    /// <summary>
    /// True when <see cref="FetchedAtUtc"/> is unknown, older than <see cref="StaleAfter"/>,
    /// or more than <see cref="FutureTolerance"/> in the future (clock skew), compared with
    /// <paramref name="nowUtc"/>. Always false for <see cref="RateSource.Identity"/>.
    /// </summary>
    public bool IsStaleAt(DateTime nowUtc)
    {
        if (Source == RateSource.Identity) return false;
        if (FetchedAtUtc is not { } fetched) return true;

        var age = nowUtc - fetched;
        return age >= StaleAfter || age < -FutureTolerance;
    }
}
