using System.Runtime.ExceptionServices;
using xRate.Core.Settings;

namespace xRate.Presentation.Preferences;

/// <summary>
/// Only write point of preferences.json on the app side. Changes are queued then
/// written together after <see cref="SaveDelay"/> (batched save): when writing, the
/// preferences are reread (<see cref="IPreferencesService.ReadLatest"/>, which rechecks the file without delay and
/// accounts for a write by the extension), copied, mutated in call order, then saved at once.
/// External write while a batched write is pending: <b>merge</b>. Queued changes are
/// mutations (deltas), never a snapshot; replayed on the state reread when writing, they add to the
/// external change instead of overwriting it (e.g. favorite added by the extension + text typed in the app).
/// The reread -> mutations -> write cycle is held under the file's inter-process lock
/// (<see cref="IPreferencesService.AcquireEditLockAsync"/>), shared with the extension's targeted editors.
/// Thread-safe.
/// </summary>
public sealed class PreferencesUpdater : IAsyncDisposable
{
    /// <summary>Default batching delay.</summary>
    public static readonly TimeSpan DefaultSaveDelay = TimeSpan.FromMilliseconds(500);

    private readonly IPreferencesService _preferences;
    private readonly TimeProvider _timeProvider;
    private readonly object _gate = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    private List<Action<AppPreferences>> _pending = [];
    private Task? _scheduled;
    private CancellationTokenSource? _delayCts;
    private bool _disposed;

    /// <param name="preferences">Preferences service.</param>
    /// <param name="timeProvider">Clock of the batching delay.</param>
    /// <param name="saveDelay">Batching delay; null = <see cref="DefaultSaveDelay"/>, zero = write as soon as possible.</param>
    public PreferencesUpdater(IPreferencesService preferences, TimeProvider timeProvider, TimeSpan? saveDelay = null)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(timeProvider);
        if (saveDelay is { } d && d < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(saveDelay));

        _preferences = preferences;
        _timeProvider = timeProvider;
        SaveDelay = saveDelay ?? DefaultSaveDelay;
    }

    /// <summary>Write batching delay.</summary>
    public TimeSpan SaveDelay { get; }

    /// <summary>True while changes are waiting to be written.</summary>
    public bool HasPendingChanges
    {
        get { lock (_gate) return _pending.Count > 0; }
    }

    /// <summary>
    /// Queues <paramref name="mutate"/>. The task completes when the write that includes it is done.
    /// <paramref name="ct"/> only cancels the wait: the change stays queued.
    /// An exception thrown by <paramref name="mutate"/> does not prevent the other changes from being written;
    /// it is rethrown by the task.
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

    /// <summary>Writes the pending changes immediately and waits for any write in progress to finish.</summary>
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
                // Already reported to the caller of UpdateAsync; the flush must not fail because of it.
                System.Diagnostics.Debug.WriteLine($"PreferencesUpdater: update failed: {ex.Message}");
            }
        }

        await _writeLock.WaitAsync().ConfigureAwait(false);
        _writeLock.Release();
    }

    /// <summary>Writes the pending changes then refuses the following ones.</summary>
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
                // FlushAsync: immediate write.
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
            // Inter-process lock of preferences.json (shared with the extension) around the
            // reread, the mutations and the write. Not obtained in time (null): we write anyway.
            using IDisposable? crossProcess = await _preferences.AcquireEditLockAsync().ConfigureAwait(false);

            // ReadLatest and not Current: Current only rechecks the file once per second and could return
            // a state older than a write by the extension, which this save would overwrite.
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
