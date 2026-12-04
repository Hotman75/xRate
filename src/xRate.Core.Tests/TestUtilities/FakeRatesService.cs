using xRate.Core.Models;
using xRate.Core.Rates;
using xRate.Core.Services;

namespace xRate.Core.Tests.TestUtilities;

/// <summary>Shared rates cache scripted by the test (rates indexed by "BASE/QUOTE"), without network.</summary>
internal sealed class FakeRatesService : IRatesService
{
    public Dictionary<string, double> Rates { get; } = new(StringComparer.OrdinalIgnoreCase);

    public SyncStatus LastSyncStatus { get; set; } = SyncStatus.Ok;
    public DateTime? LastSyncUtc { get; set; }
    public DateOnly? RatesDate { get; set; }
    public string RatesSource { get; set; } = RateSourceNames.Frankfurter;
    public bool IsSyncing { get; set; }

    /// <summary>Thrown by <see cref="GetCachedRates"/> when set.</summary>
    public Exception? CachedRatesError { get; set; }

    /// <summary>Run by <see cref="ForceRefreshAsync"/> (e.g. fills <see cref="Rates"/>); may throw.</summary>
    public Action? OnForceRefresh { get; set; }

    public int ForceRefreshCount { get; private set; }
    public int CachedRatesCalls { get; private set; }

    public event EventHandler? SyncStateChanged;

    public Task<SyncStatus> ForceRefreshAsync(CancellationToken ct = default)
    {
        ForceRefreshCount++;
        OnForceRefresh?.Invoke();
        SyncStateChanged?.Invoke(this, EventArgs.Empty);
        return Task.FromResult(LastSyncStatus);
    }

    public Task<ConversionResult?> GetConversionAsync(string from, string to) => Task.FromResult<ConversionResult?>(null);

    public ConversionResult? GetCachedConversion(string from, string to) => null;

    public IReadOnlyDictionary<string, double> GetCachedRates(string from, IReadOnlyCollection<string> quotes)
    {
        CachedRatesCalls++;
        if (CachedRatesError is not null) throw CachedRatesError;

        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var quote in quotes)
        {
            if (Rates.TryGetValue($"{from}/{quote}", out double rate)) result[quote] = rate;
        }
        return result;
    }
}
