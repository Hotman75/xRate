using xRate.Core.Models;
using xRate.Core.Services;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>
/// Rates service whose cache and network answers are set pair by pair ("USD>EUR"), with the date of each rate;
/// records the network calls. <see cref="NetworkGate"/> holds the network answers until it completes.
/// </summary>
internal sealed class ScriptedRatesService : IRatesService
{
    public event EventHandler? SyncStateChanged;

    /// <summary>Cached rates: key "FROM>TO".</summary>
    public Dictionary<string, (double Rate, DateTime FetchedAtUtc)> Cache { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Network answers: key "FROM>TO". A pair absent here returns the cache (offline, v1 N12).</summary>
    public Dictionary<string, (double Rate, DateTime FetchedAtUtc)> Network { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Network calls, in order ("FROM>TO").</summary>
    public List<string> NetworkCalls { get; } = [];

    /// <summary>When set, network answers wait for this task.</summary>
    public Task? NetworkGate { get; set; }

    public SyncStatus LastSyncStatus { get; set; } = SyncStatus.Ok;

    public DateTime? LastSyncUtc { get; set; }

    public DateOnly? RatesDate { get; set; }

    public string RatesSource { get; set; } = "Frankfurter";

    public bool IsSyncing { get; set; }

    public void RaiseSyncStateChanged() => SyncStateChanged?.Invoke(this, EventArgs.Empty);

    public Task<SyncStatus> ForceRefreshAsync(CancellationToken ct = default) => Task.FromResult(SyncStatus.Ok);

    public async Task<ConversionResult?> GetConversionAsync(string from, string to)
    {
        string key = Key(from, to);
        lock (NetworkCalls) NetworkCalls.Add(key);
        if (NetworkGate is { } gate) await gate.ConfigureAwait(false);
        return Network.TryGetValue(key, out var live) ? Result(live, RateSource.Live, to) : GetCachedConversion(from, to);
    }

    public ConversionResult? GetCachedConversion(string from, string to) =>
        Cache.TryGetValue(Key(from, to), out var cached) ? Result(cached, RateSource.Cache, to) : null;

    public IReadOnlyDictionary<string, double> GetCachedRates(string from, IReadOnlyCollection<string> quotes)
    {
        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var quote in quotes)
        {
            if (Cache.TryGetValue(Key(from, quote), out var cached)) result[quote] = cached.Rate;
        }
        return result;
    }

    public static string Key(string from, string to) => $"{from.ToUpperInvariant()}>{to.ToUpperInvariant()}";

    private ConversionResult Result((double Rate, DateTime FetchedAtUtc) entry, RateSource source, string to) => new()
    {
        Rates = [new RateResponse { Rate = entry.Rate, Quote = to.ToUpperInvariant() }],
        Source = source,
        FetchedAtUtc = entry.FetchedAtUtc,
        Status = LastSyncStatus,
        RatesDate = RatesDate,
    };
}
