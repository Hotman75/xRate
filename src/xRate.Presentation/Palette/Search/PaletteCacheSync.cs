using xRate.Core.Models;
using xRate.Core.Services;

namespace xRate.Presentation.Palette.Search;

/// <summary>
/// Sync state of the shared rates cache as a <see cref="ConversionResult"/>, for rows computed from the cache that
/// show the sync suffix and badges without a single pair (source row of the favorites page).
/// </summary>
public static class PaletteCacheSync
{
    /// <summary>Rates date, last sync and status of <paramref name="rates"/>; no rate.</summary>
    public static ConversionResult From(IRatesService rates)
    {
        ArgumentNullException.ThrowIfNull(rates);
        DateTime? lastSync = rates.LastSyncUtc;
        return new ConversionResult
        {
            Rates = [],
            IsOffline = true,
            OfflineDate = lastSync?.ToLocalTime(),
            Source = RateSource.Cache,
            SourceName = rates.RatesSource,
            RatesDate = rates.RatesDate,
            FetchedAtUtc = lastSync,
            Status = rates.LastSyncStatus,
        };
    }
}
