namespace xRate.Core.History;

/// <summary>
/// Deduplicates concurrent identical operations: callers asking for the same key while an operation is
/// running share its task. The key is released as soon as the operation completes. The operation is started
/// on the thread pool, so its synchronous part never runs on the calling thread.
/// </summary>
internal sealed class InFlightRequests<T>
{
    private readonly Dictionary<string, Task<T>> _running = new(StringComparer.Ordinal);

    /// <summary>Number of operations currently running (tests).</summary>
    public int Count
    {
        get { lock (_running) return _running.Count; }
    }

    public Task<T> GetOrStart(string key, Func<Task<T>> operation)
    {
        TaskCompletionSource<T> tcs;
        lock (_running)
        {
            if (_running.TryGetValue(key, out var existing)) return existing;
            tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            _running[key] = tcs.Task;
        }

        _ = RunAsync(key, operation, tcs);
        return tcs.Task;
    }

    private async Task RunAsync(string key, Func<Task<T>> operation, TaskCompletionSource<T> tcs)
    {
        T result = default!;
        Exception? error = null;
        try
        {
            // Thread pool: nothing of the operation (file reads, purge…) runs on the caller (UI) thread.
            result = await Task.Run(operation).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            error = ex;
        }

        lock (_running) _running.Remove(key);

        if (error is null) tcs.TrySetResult(result);
        else tcs.TrySetException(error);
    }
}
