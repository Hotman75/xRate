namespace xRate.Core.Alerts;

/// <summary>
/// One alert check (background task or app): loads the active alerts, fetches the needed rates, evaluates
/// them with <see cref="AlertEvaluator"/>, saves the changes and returns the triggered alerts (to notify).
/// <para>
/// Rates are fetched OUTSIDE the lock (network call); the file is then reloaded, evaluated and saved under
/// <see cref="IAlertStore.WithLockAsync{T}"/>, so an edit made meanwhile by the other process is kept.
/// </para>
/// Never throws: any failure (I/O, lock timeout, provider error, cancellation) gives an empty list.
/// </summary>
public sealed class AlertChecker : IAlertChecker
{
    private readonly IAlertStore _store;
    private readonly Func<string, IReadOnlyCollection<string>, CancellationToken, Task<IReadOnlyDictionary<string, double>?>> _fetchRates;
    private readonly TimeProvider _timeProvider;

    /// <param name="store">Alerts store.</param>
    /// <param name="fetchRates">
    /// Rates of 1 <c>base</c> in each of the <c>quotes</c> (keys = quote codes); null when unavailable.
    /// Missing quotes are skipped. Exceptions are tolerated (the base is skipped).
    /// </param>
    /// <param name="timeProvider">Clock (tests); <see cref="TimeProvider.System"/> by default.</param>
    public AlertChecker(
        IAlertStore store,
        Func<string, IReadOnlyCollection<string>, CancellationToken, Task<IReadOnlyDictionary<string, double>?>> fetchRates,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(fetchRates);

        _store = store;
        _fetchRates = fetchRates;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Runs one check. Returns the triggered alerts, in their updated (saved) state.</summary>
    public async Task<IReadOnlyList<RateAlert>> CheckAsync(CancellationToken ct)
    {
        var hits = await CheckWithRatesAsync(ct).ConfigureAwait(false);
        return hits.Count == 0 ? [] : hits.Select(h => h.Alert).ToList();
    }

    /// <summary>Runs one check. Returns the triggered alerts (updated, saved state) with the rate that triggered each.</summary>
    public async Task<IReadOnlyList<AlertHit>> CheckWithRatesAsync(CancellationToken ct)
    {
        try
        {
            var snapshot = await _store.LoadAsync(ct).ConfigureAwait(false);
            var active = snapshot.Where(a => a.IsEnabled).ToList();
            if (active.Count == 0) return [];

            var rates = await FetchRatesAsync(active, ct).ConfigureAwait(false);
            if (rates.Count == 0) return [];

            return await _store.WithLockAsync(c => EvaluateAndSaveAsync(rates, c), ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AlertChecker: check failed: {ex.Message}");
            return [];
        }
    }

    /// <summary>One provider call per base currency; rates indexed by "BASE/QUOTE".</summary>
    private async Task<Dictionary<string, double>> FetchRatesAsync(List<RateAlert> active, CancellationToken ct)
    {
        var rates = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in active.GroupBy(a => a.Base, StringComparer.OrdinalIgnoreCase))
        {
            ct.ThrowIfCancellationRequested();

            string[] quotes = group.Select(a => a.Quote).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            IReadOnlyDictionary<string, double>? fetched;
            try
            {
                fetched = await _fetchRates(group.Key, quotes, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                System.Diagnostics.Debug.WriteLine($"AlertChecker: rates of {group.Key} unavailable: {ex.Message}");
                continue;
            }
            if (fetched is null) continue;

            foreach (var (quote, rate) in fetched)
            {
                if (quote is not null && AlertEvaluator.IsValidRate(rate))
                    rates[Key(group.Key, quote)] = rate;
            }
        }
        return rates;
    }

    private async Task<IReadOnlyList<AlertHit>> EvaluateAndSaveAsync(Dictionary<string, double> rates, CancellationToken ct)
    {
        var alerts = await _store.LoadAsync(ct).ConfigureAwait(false);
        DateTime nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

        var updated = new List<RateAlert>(alerts.Count);
        var triggered = new List<AlertHit>();
        bool changed = false;

        foreach (var alert in alerts)
        {
            if (!rates.TryGetValue(Key(alert.Base, alert.Quote), out double rate))
            {
                updated.Add(alert);
                continue;
            }

            var evaluation = AlertEvaluator.Evaluate(alert, rate, nowUtc);
            updated.Add(evaluation.Alert);
            changed |= !ReferenceEquals(evaluation.Alert, alert);
            if (evaluation.Triggered) triggered.Add(new AlertHit(evaluation.Alert, rate));
        }

        if (changed) await _store.SaveAsync(updated, ct).ConfigureAwait(false);
        return triggered;
    }

    private static string Key(string @base, string quote) => $"{@base}/{quote}";
}
