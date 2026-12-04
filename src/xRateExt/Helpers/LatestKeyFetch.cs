using System;
using System.Threading;
using System.Threading.Tasks;

namespace xRateExt.Helpers;

/// <summary>
/// Background fetch of the value of the latest key only (Lot E: dated rates of the favorites page, 7-day series of the
/// favorites, dated prefetch of the fallback). A key is fetched once: its result, even a failure (default value), is
/// kept until another key is asked, so a redraw after the fetch never starts it again (no loop when offline).
/// A new key cancels the pending fetch of the previous one. Phase 11 review: <see cref="Invalidate"/> (after a successful
/// "Refresh rates") lets the current key be fetched once more. Thread-safe; never throws.
/// </summary>
internal sealed class LatestKeyFetch<T>
    where T : class
{
    private readonly object _gate = new();
    private string? _key;
    private T? _value;
    private bool _done;
    private bool _stale; // the current key's result is kept but fetched again on the next Get (Invalidate)
    private CancellationTokenSource? _cts;

    /// <summary>
    /// Value of <paramref name="key"/> when its fetch is done (null if it failed or gave nothing), otherwise starts it
    /// (once) and returns null with <paramref name="done"/> false; <paramref name="loaded"/> runs once the fetch ends.
    /// After <see cref="Invalidate"/>, the same key is fetched again while its previous result is still returned.
    /// </summary>
    public T? Get(string key, Func<CancellationToken, Task<T?>> fetch, Action loaded, out bool done)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(fetch);
        ArgumentNullException.ThrowIfNull(loaded);

        CancellationToken token;
        T? current;
        bool refetch;
        lock (_gate)
        {
            refetch = string.Equals(_key, key, StringComparison.Ordinal);
            if (refetch && !_stale)
            {
                done = _done;
                return _value;
            }

            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            token = _cts.Token;
            _stale = false;
            if (!refetch)
            {
                _key = key;
                _value = null;
                _done = false;
            }

            // Refetch: the previous result stays served (done) until the new one arrives, no "Loading" flicker.
            current = _value;
            done = _done;
        }

        _ = Task.Run(() => RunAsync(key, fetch, loaded, refetch, token));
        return current;
    }

    /// <summary>
    /// Marks the result of the current key as stale: the next <see cref="Get"/> of that key fetches it again (failure,
    /// offline or partial result retried), still returning the previous result meanwhile. A fetch still running is
    /// left alone.
    /// </summary>
    public void Invalidate()
    {
        lock (_gate)
        {
            if (_key is not null && _done) _stale = true;
        }
    }

    private async Task RunAsync(
        string key, Func<CancellationToken, Task<T?>> fetch, Action loaded, bool keepOnFailure, CancellationToken token)
    {
        T? value = null;
        try
        {
            value = await fetch(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
#pragma warning disable CA1031 // Background task: a failed fetch is kept as "no value".
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Background fetch failed: {ex.Message}");
        }

        lock (_gate)
        {
            if (token.IsCancellationRequested || !string.Equals(_key, key, StringComparison.Ordinal)) return;
            // A refetch that gives nothing keeps the previous result (never worse than before the refresh).
            if (value is not null || !keepOnFailure) _value = value;
            _done = true;
        }

        try
        {
            loaded();
        }
#pragma warning disable CA1031 // Callback of a background task.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Background fetch callback failed: {ex.Message}");
        }
    }
}
