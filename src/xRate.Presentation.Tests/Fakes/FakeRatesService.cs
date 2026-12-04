using xRate.Core.Models;
using xRate.Core.Services;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Service de taux de test : taux en mémoire (1 EUR = taux × devise), aucun réseau.</summary>
internal sealed class FakeRatesService : IRatesService
{
    public event EventHandler? SyncStateChanged;

    /// <summary>Taux par rapport à l'euro (clé : code en majuscules).</summary>
    public Dictionary<string, double> RatesFromEur { get; } = new(StringComparer.OrdinalIgnoreCase) { ["EUR"] = 1 };

    public SyncStatus LastSyncStatus { get; set; } = SyncStatus.Ok;

    public DateTime? LastSyncUtc { get; set; }

    public DateOnly? RatesDate { get; set; }

    public string RatesSource { get; set; } = "Frankfurter";

    public bool IsSyncing { get; set; }

    /// <summary>Statut renvoyé par <see cref="ForceRefreshAsync"/>.</summary>
    public SyncStatus RefreshResult { get; set; } = SyncStatus.Ok;

    public int RefreshCount { get; private set; }

    public void RaiseSyncStateChanged() => SyncStateChanged?.Invoke(this, EventArgs.Empty);

    public Task<SyncStatus> ForceRefreshAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        RefreshCount++;
        LastSyncStatus = RefreshResult;
        return Task.FromResult(RefreshResult);
    }

    public Task<ConversionResult?> GetConversionAsync(string from, string to) =>
        Task.FromResult(GetCachedConversion(from, to));

    public ConversionResult? GetCachedConversion(string from, string to)
    {
        if (!TryCross(from, to, out var rate)) return null;
        return new ConversionResult
        {
            Rates = [new RateResponse { Rate = rate, Quote = to.ToUpperInvariant() }],
            Status = LastSyncStatus,
        };
    }

    public IReadOnlyDictionary<string, double> GetCachedRates(string from, IReadOnlyCollection<string> quotes)
    {
        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (!RatesFromEur.ContainsKey(from)) return result;
        result[from.ToUpperInvariant()] = 1;
        foreach (var quote in quotes)
        {
            if (TryCross(from, quote, out var rate)) result[quote.ToUpperInvariant()] = rate;
        }
        return result;
    }

    private bool TryCross(string from, string to, out double rate)
    {
        rate = 0;
        if (!RatesFromEur.TryGetValue(from, out var f) || !RatesFromEur.TryGetValue(to, out var t) || f == 0) return false;
        rate = t / f;
        return true;
    }
}
