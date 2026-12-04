using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Presentation.Board;

/// <summary>
/// Rates of a past date for the board (session mode, never persisted).
/// <list type="bullet">
/// <item>One entry per pair (source, currency): loading, or loaded (dated rate, or null = not found).</item>
/// <item>The <see cref="IHistoricalRates.TryGetCached"/> cache is read first; at most <see cref="MaxParallelLoads"/>
/// simultaneous loads per date.</item>
/// <item><see cref="Lookup"/> only returns dated rates: <b>never</b> today's rate (a pair that is loading or
/// not found has no rate).</item>
/// <item>Changing the date forgets the entries; a load of an old date is ignored when it returns.</item>
/// </list>
/// UI thread: all methods. Asynchronous load completions are brought back to the UI thread by
/// <c>post</c>, then signaled by <c>loaded</c>; a load that completes immediately is stored without a signal
/// (the caller is computing the state).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "SemaphoreSlim sans AvailableWaitHandle : aucune ressource à libérer, chargements en vol encore en attente dessus.")]
internal sealed class DatedRatesSession
{
    /// <summary>At most this many simultaneous loads (12 favorites in dated mode).</summary>
    public const int MaxParallelLoads = 4;

    private readonly IHistoricalRates? _source;
    private readonly Action<Action> _post;
    private readonly Action _loaded;
    private readonly CancellationToken _lifetime;
    private SemaphoreSlim _gate = new(MaxParallelLoads, MaxParallelLoads);
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private int _version;

    /// <param name="source">Dated rates; null = no dated rate (every pair not found).</param>
    /// <param name="post">Runs an action on the UI thread.</param>
    /// <param name="loaded">Called on the UI thread when an asynchronous load of the current date completes.</param>
    /// <param name="lifetime">Cancels the loads (controller closing).</param>
    public DatedRatesSession(IHistoricalRates? source, Action<Action> post, Action loaded, CancellationToken lifetime)
    {
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(loaded);
        _source = source;
        _post = post;
        _loaded = loaded;
        _lifetime = lifetime;
    }

    /// <summary>Requested date; null = current rates (session inactive).</summary>
    public DateOnly? Date { get; private set; }

    /// <summary>Changes the date; false if unchanged.</summary>
    public bool SetDate(DateOnly? date)
    {
        if (Date == date) return false;
        Date = date;
        _version++;
        _entries.Clear();
        // Loads of the old date keep their own limit: they do not delay those of the new one.
        _gate = new SemaphoreSlim(MaxParallelLoads, MaxParallelLoads);
        return true;
    }

    /// <summary>Starts loading the missing pairs (source, currency). No effect without a date.</summary>
    public void Ensure(CurrencyCode source, IEnumerable<CurrencyCode> quotes)
    {
        if (Date is not { } date) return;
        foreach (var quote in quotes)
        {
            if (quote == source) continue;
            string key = Key(source, quote);
            if (_entries.ContainsKey(key)) continue;
            Start(key, source, quote, date);
        }
    }

    /// <summary>State of the pair: null if absent or loading.</summary>
    public DatedEntryState StateOf(CurrencyCode source, CurrencyCode quote) =>
        _entries.TryGetValue(Key(source, quote), out var entry)
            ? entry.IsLoaded ? entry.Rate is null ? DatedEntryState.Missing : DatedEntryState.Loaded : DatedEntryState.Loading
            : DatedEntryState.Loading;

    /// <summary>Loaded dated rate of the pair; null otherwise.</summary>
    public HistoricalRate? RateOf(CurrencyCode source, CurrencyCode quote) =>
        _entries.TryGetValue(Key(source, quote), out var entry) && entry.IsLoaded ? entry.Rate : null;

    /// <summary>
    /// Board rate lookup in dated mode: (source, currency) -> loaded dated rate; null for any other pair,
    /// a pair that is loading or not found. Never a fallback on current rates.
    /// </summary>
    public Func<string, string, double?> Lookup(CurrencyCode source)
    {
        string sourceCode = source.Value;
        return (from, to) =>
        {
            if (!string.Equals(from, sourceCode, StringComparison.OrdinalIgnoreCase) || !CurrencyCode.TryParse(to, out var quote)) return null;
            return RateOf(source, quote)?.Rate;
        };
    }

    private void Start(string key, CurrencyCode source, CurrencyCode quote, DateOnly date)
    {
        if (_source is null)
        {
            _entries[key] = Entry.Done(null);
            return;
        }

        HistoricalRate? cached = SafeTryGetCached(source, quote, date);
        if (cached is not null)
        {
            _entries[key] = Entry.Done(cached);
            return;
        }

        var task = LoadAsync(_gate, source, quote, date);
        if (task.IsCompleted)
        {
            _entries[key] = Entry.Done(task.IsCompletedSuccessfully ? task.Result : null);
            return;
        }

        _entries[key] = Entry.Loading;
        int version = _version;
        task.ContinueWith(
            t => _post(() => Complete(version, key, t.IsCompletedSuccessfully ? t.Result : null, t.IsCanceled)),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private void Complete(int version, string key, HistoricalRate? rate, bool canceled)
    {
        if (version != _version || canceled || _lifetime.IsCancellationRequested) return;
        _entries[key] = Entry.Done(rate);
        _loaded();
    }

    private async Task<HistoricalRate?> LoadAsync(SemaphoreSlim gate, CurrencyCode source, CurrencyCode quote, DateOnly date)
    {
        await gate.WaitAsync(_lifetime).ConfigureAwait(false);
        try
        {
            return await _source!.GetRateAsync(source, quote, date, _lifetime).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Service expected never to throw: the pair is simply not found.
            System.Diagnostics.Debug.WriteLine($"DatedRatesSession: dated rate unavailable: {ex.Message}");
            return null;
        }
        finally
        {
            gate.Release();
        }
    }

    private HistoricalRate? SafeTryGetCached(CurrencyCode source, CurrencyCode quote, DateOnly date)
    {
        try
        {
            return _source!.TryGetCached(source, quote, date);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"DatedRatesSession: dated cache unavailable: {ex.Message}");
            return null;
        }
    }

    private static string Key(CurrencyCode source, CurrencyCode quote) => string.Concat(source.Value, "|", quote.Value);

    private sealed record Entry(bool IsLoaded, HistoricalRate? Rate)
    {
        public static Entry Loading { get; } = new(false, null);

        public static Entry Done(HistoricalRate? rate) => new(true, rate);
    }
}
