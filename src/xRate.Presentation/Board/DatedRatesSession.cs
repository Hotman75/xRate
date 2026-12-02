using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Presentation.Board;

/// <summary>
/// Taux d'une date passée pour le tableau (phase 7b §2.2, mode de session, jamais persisté).
/// <list type="bullet">
/// <item>Une entrée par paire (source, devise) : en chargement, ou chargée (taux daté, ou null = introuvable).</item>
/// <item>Le cache de <see cref="IHistoricalRates.TryGetCached"/> est lu d'abord ; au plus <see cref="MaxParallelLoads"/>
/// chargements simultanés par date.</item>
/// <item><see cref="Lookup"/> ne rend que des taux datés : <b>jamais</b> le taux du jour (une paire en chargement ou
/// introuvable n'a pas de taux).</item>
/// <item>Changer de date oublie les entrées ; un chargement d'une ancienne date est ignoré à son retour.</item>
/// </list>
/// Thread UI : toutes les méthodes. Les fins de chargement asynchrones sont ramenées sur le thread UI par
/// <c>post</c>, puis signalées par <c>loaded</c> ; un chargement terminé tout de suite est rangé sans signal
/// (l'appelant est en train de calculer l'état).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "SemaphoreSlim sans AvailableWaitHandle : aucune ressource à libérer, chargements en vol encore en attente dessus.")]
internal sealed class DatedRatesSession
{
    /// <summary>Chargements simultanés au plus (12 favorites en mode daté).</summary>
    public const int MaxParallelLoads = 4;

    private readonly IHistoricalRates? _source;
    private readonly Action<Action> _post;
    private readonly Action _loaded;
    private readonly CancellationToken _lifetime;
    private SemaphoreSlim _gate = new(MaxParallelLoads, MaxParallelLoads);
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private int _version;

    /// <param name="source">Taux datés ; null = aucun taux daté (toute paire introuvable).</param>
    /// <param name="post">Exécute une action sur le thread UI.</param>
    /// <param name="loaded">Appelé sur le thread UI quand un chargement asynchrone de la date courante se termine.</param>
    /// <param name="lifetime">Annule les chargements (fermeture du contrôleur).</param>
    public DatedRatesSession(IHistoricalRates? source, Action<Action> post, Action loaded, CancellationToken lifetime)
    {
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(loaded);
        _source = source;
        _post = post;
        _loaded = loaded;
        _lifetime = lifetime;
    }

    /// <summary>Date demandée ; null = taux courants (session inactive).</summary>
    public DateOnly? Date { get; private set; }

    /// <summary>Change la date ; false si elle est inchangée.</summary>
    public bool SetDate(DateOnly? date)
    {
        if (Date == date) return false;
        Date = date;
        _version++;
        _entries.Clear();
        // Les chargements de l'ancienne date gardent leur propre limite : ils ne retardent pas ceux de la nouvelle.
        _gate = new SemaphoreSlim(MaxParallelLoads, MaxParallelLoads);
        return true;
    }

    /// <summary>Lance le chargement des paires (source, devise) absentes. Sans effet sans date.</summary>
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

    /// <summary>État de la paire : null si absente ou en chargement.</summary>
    public DatedEntryState StateOf(CurrencyCode source, CurrencyCode quote) =>
        _entries.TryGetValue(Key(source, quote), out var entry)
            ? entry.IsLoaded ? entry.Rate is null ? DatedEntryState.Missing : DatedEntryState.Loaded : DatedEntryState.Loading
            : DatedEntryState.Loading;

    /// <summary>Taux daté chargé de la paire ; null sinon.</summary>
    public HistoricalRate? RateOf(CurrencyCode source, CurrencyCode quote) =>
        _entries.TryGetValue(Key(source, quote), out var entry) && entry.IsLoaded ? entry.Rate : null;

    /// <summary>
    /// Recherche de taux du tableau en mode daté : (source, devise) → taux daté chargé ; null pour toute autre paire,
    /// une paire en chargement ou introuvable. Jamais de repli sur les taux courants.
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
            // Service censé ne jamais lever : la paire est simplement introuvable.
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
