namespace xRate.Core.Alerts;

/// <summary>
/// Cross-process lock on a named <see cref="Mutex"/>, usable around async code.
/// A mutex is owned by a thread and must be released by that thread, which an <c>await</c> cannot guarantee:
/// the mutex is therefore acquired and released by a dedicated background thread that stays parked while
/// the lock is held. An abandoned mutex (holder process killed) is taken over normally.
/// Not reentrant: acquiring the same name twice from one flow waits for the timeout.
/// </summary>
internal static class NamedMutexLock
{
    /// <summary>
    /// Acquires the mutex <paramref name="name"/> (alerts, history, preferences...). Throws <see cref="TimeoutException"/>
    /// (its message names the lock) after
    /// <paramref name="timeout"/>, <see cref="OperationCanceledException"/> if <paramref name="ct"/> is canceled.
    /// Dispose the result to release the lock.
    /// </summary>
    public static Task<IDisposable> AcquireAsync(string name, TimeSpan timeout, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (ct.IsCancellationRequested) return Task.FromCanceled<IDisposable>(ct);

        var acquired = new TaskCompletionSource<IDisposable>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() => HoldMutex(name, timeout, ct, acquired))
        {
            IsBackground = true,
            Name = $"Mutex {name}"
        };
        thread.Start();
        return acquired.Task;
    }

    private static void HoldMutex(string name, TimeSpan timeout, CancellationToken ct,
        TaskCompletionSource<IDisposable> acquired)
    {
        Mutex mutex;
        try
        {
            mutex = new Mutex(initiallyOwned: false, name);
        }
        catch (Exception ex)
        {
            acquired.TrySetException(ex);
            return;
        }

        using (mutex)
        {
            if (!TryWait(mutex, name, timeout, ct, acquired)) return;

            var releaser = new Releaser();
            if (!acquired.TrySetResult(releaser))
            {
                mutex.ReleaseMutex();
                return;
            }

            releaser.WaitForRelease();
            mutex.ReleaseMutex();
            releaser.SignalReleased();
        }
    }

    private static bool TryWait(Mutex mutex, string name, TimeSpan timeout, CancellationToken ct,
        TaskCompletionSource<IDisposable> acquired)
    {
        try
        {
            int index = WaitHandle.WaitAny([mutex, ct.WaitHandle], timeout);
            if (index == 0) return true;

            if (index == WaitHandle.WaitTimeout)
                acquired.TrySetException(new TimeoutException($"Timed out waiting for the lock '{name}'."));
            else
                acquired.TrySetCanceled(ct);
            return false;
        }
        catch (AbandonedMutexException ex) when (ex.MutexIndex == 0)
        {
            // Previous holder died while holding the lock: ownership is ours.
            return true;
        }
        catch (Exception ex)
        {
            acquired.TrySetException(ex);
            return false;
        }
    }

    /// <summary>Handle given to the caller; Dispose returns once the mutex is actually released.</summary>
    private sealed class Releaser : IDisposable
    {
        private static readonly TimeSpan ReleaseWait = TimeSpan.FromSeconds(5);

        private readonly ManualResetEventSlim _releaseRequested = new();
        private readonly ManualResetEventSlim _released = new();
        private int _disposed;

        public void WaitForRelease() => _releaseRequested.Wait();

        public void SignalReleased() => _released.Set();

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            _releaseRequested.Set();
            _released.Wait(ReleaseWait);
        }
    }
}
