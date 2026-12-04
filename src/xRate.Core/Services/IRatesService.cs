using xRate.Core.Models;

namespace xRate.Core.Services;

/// <summary>
/// Public instance members of <see cref="CurrencyService"/>, so it can be replaced
/// in tests (ViewModels of xRate.Presentation). See <see cref="CurrencyService"/>
/// for the detailed contract of each member.
/// </summary>
public interface IRatesService
{
    /// <summary>
    /// Raised when the sync starts, ends or changes state. May be raised from
    /// any thread: the UI must switch back to its own thread before updating.
    /// </summary>
    event EventHandler? SyncStateChanged;

    /// <summary>Result of the last attempt to contact the API.</summary>
    SyncStatus LastSyncStatus { get; }

    /// <summary>Date (UTC) of the last sync of the shared cache; null if never synced.</summary>
    DateTime? LastSyncUtc { get; }

    /// <summary>Publication date of the shared cache rates; null if unknown.</summary>
    DateOnly? RatesDate { get; }

    /// <summary>Rate source of the shared cache.</summary>
    string RatesSource { get; }

    /// <summary>True while the global cache is being refreshed.</summary>
    bool IsSyncing { get; }

    /// <summary>Refreshes the global cache regardless of its freshness.</summary>
    Task<SyncStatus> ForceRefreshAsync(CancellationToken ct = default);

    /// <summary>Conversion (network if the cache is not fresh).</summary>
    Task<ConversionResult?> GetConversionAsync(string from, string to);

    /// <summary>Conversion from the cache only (no network call).</summary>
    ConversionResult? GetCachedConversion(string from, string to);

    /// <summary>Cross rates 1 <paramref name="from"/> = rate × currency, from the shared cache.</summary>
    IReadOnlyDictionary<string, double> GetCachedRates(string from, IReadOnlyCollection<string> quotes);
}
