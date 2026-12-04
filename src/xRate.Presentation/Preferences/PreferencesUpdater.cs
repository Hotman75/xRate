using System.Runtime.ExceptionServices;
using xRate.Core.Settings;

namespace xRate.Presentation.Preferences;

/// <summary>
/// Seul point d'écriture de preferences.json côté app. Les modifications sont mises en file puis
/// écrites ensemble après <see cref="SaveDelay"/> (sauvegarde regroupée) : au moment d'écrire, les
/// préférences sont relues (<see cref="IPreferencesService.ReadLatest"/>, qui revérifie le fichier sans délai et
/// tient compte d'une écriture par l'extension), copiées, mutées dans l'ordre d'appel, puis sauvegardées en une fois.
/// Écriture externe pendant une écriture regroupée en attente : <b>fusion</b>. Les modifications en file sont des
/// mutations (deltas), jamais un instantané ; rejouées sur l'état relu au moment d'écrire, elles s'ajoutent à la
/// modification externe au lieu de l'écraser (ex. favorite ajoutée par l'extension + texte saisi dans l'app).
/// Revue phase 11 : le cycle relecture → mutations → écriture est tenu sous le verrou inter-process du fichier
/// (<see cref="IPreferencesService.AcquireEditLockAsync"/>), partagé avec les éditeurs ciblés de l'extension.
/// Thread-safe.
/// </summary>
public sealed class PreferencesUpdater : IAsyncDisposable
{
    /// <summary>Délai de regroupement par défaut.</summary>
    public static readonly TimeSpan DefaultSaveDelay = TimeSpan.FromMilliseconds(500);

    private readonly IPreferencesService _preferences;
    private readonly TimeProvider _timeProvider;
    private readonly object _gate = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    private List<Action<AppPreferences>> _pending = [];
    private Task? _scheduled;
    private CancellationTokenSource? _delayCts;
    private bool _disposed;

    /// <param name="preferences">Service de préférences.</param>
    /// <param name="timeProvider">Horloge du délai de regroupement.</param>
    /// <param name="saveDelay">Délai de regroupement ; null = <see cref="DefaultSaveDelay"/>, zéro = écriture dès que possible.</param>
    public PreferencesUpdater(IPreferencesService preferences, TimeProvider timeProvider, TimeSpan? saveDelay = null)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(timeProvider);
        if (saveDelay is { } d && d < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(saveDelay));

        _preferences = preferences;
        _timeProvider = timeProvider;
        SaveDelay = saveDelay ?? DefaultSaveDelay;
    }

    /// <summary>Délai de regroupement des écritures.</summary>
    public TimeSpan SaveDelay { get; }

    /// <summary>True tant que des modifications attendent d'être écrites.</summary>
    public bool HasPendingChanges
    {
        get { lock (_gate) return _pending.Count > 0; }
    }

    /// <summary>
    /// Met <paramref name="mutate"/> en file. La tâche se termine quand l'écriture qui l'inclut est faite.
    /// <paramref name="ct"/> n'annule que l'attente : la modification reste en file.
    /// Une exception levée par <paramref name="mutate"/> n'empêche pas les autres modifications d'être écrites ;
    /// elle est relancée par la tâche.
    /// </summary>
    public Task UpdateAsync(Action<AppPreferences> mutate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(mutate);

        Task scheduled;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _pending.Add(mutate);
            if (_scheduled is null)
            {
                _delayCts = new CancellationTokenSource();
                var token = _delayCts.Token;
                _scheduled = Task.Run(() => RunAsync(token), CancellationToken.None);
            }
            scheduled = _scheduled;
        }

        return ct.CanBeCanceled ? scheduled.WaitAsync(ct) : scheduled;
    }

    /// <summary>Écrit immédiatement les modifications en attente et attend la fin de toute écriture en cours.</summary>
    public async Task FlushAsync()
    {
        Task? scheduled;
        lock (_gate)
        {
            scheduled = _scheduled;
            _delayCts?.Cancel();
        }

        if (scheduled is not null)
        {
            try
            {
                await scheduled.ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // Déjà remontée à l'appelant d'UpdateAsync ; le flush ne doit pas échouer pour autant.
                System.Diagnostics.Debug.WriteLine($"PreferencesUpdater: update failed: {ex.Message}");
            }
        }

        await _writeLock.WaitAsync().ConfigureAwait(false);
        _writeLock.Release();
    }

    /// <summary>Écrit les modifications en attente puis refuse les suivantes.</summary>
    public async ValueTask DisposeAsync()
    {
        await FlushAsync().ConfigureAwait(false);
        lock (_gate) _disposed = true;
    }

    private async Task RunAsync(CancellationToken delayToken)
    {
        if (SaveDelay > TimeSpan.Zero)
        {
            try
            {
                await Task.Delay(SaveDelay, _timeProvider, delayToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // FlushAsync : écriture immédiate.
            }
        }

        List<Action<AppPreferences>> batch;
        lock (_gate)
        {
            batch = _pending;
            _pending = [];
            _scheduled = null;
            _delayCts?.Dispose();
            _delayCts = null;
        }

        await WriteAsync(batch).ConfigureAwait(false);
    }

    private async Task WriteAsync(List<Action<AppPreferences>> batch)
    {
        if (batch.Count == 0) return;

        Exception? firstError = null;
        await _writeLock.WaitAsync().ConfigureAwait(false);
        try
        {
            // Revue phase 11 : verrou inter-process de preferences.json (partagé avec l'extension) autour de la
            // relecture, des mutations et de l'écriture. Non obtenu à temps (null) : on écrit quand même.
            using IDisposable? crossProcess = await _preferences.AcquireEditLockAsync().ConfigureAwait(false);

            // ReadLatest et non Current : Current ne revérifie le fichier qu'une fois par seconde et pourrait rendre
            // un état antérieur à une écriture de l'extension, que cette sauvegarde écraserait.
            var fresh = PreferencesCopier.Copy(_preferences.ReadLatest());
            foreach (var mutate in batch)
            {
                try
                {
                    mutate(fresh);
                }
                catch (Exception ex)
                {
                    firstError ??= ex;
                }
            }

            await _preferences.SaveAsync(fresh).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }

        if (firstError is not null) ExceptionDispatchInfo.Throw(firstError);
    }
}
