namespace xRate.Presentation.Palette.Search;

/// <summary>
/// Search state of a palette page (v1 N4): current generation, 400 ms debounce, cancellation of the previous
/// search. Thread-safe: searches, network continuations and sync events may come from any thread.
/// </summary>
/// <remarks>
/// A computation only publishes its items through <see cref="TryPublish"/>, which runs the publish action under the
/// session lock and only if its generation is still the current one, so a late result never overwrites the result
/// of a newer search.
/// </remarks>
public sealed class PaletteSearchSession : IDisposable
{
    /// <summary>v1 debounce before a network call (400 ms).</summary>
    public static readonly TimeSpan DefaultDebounce = TimeSpan.FromMilliseconds(400);

    private readonly object _gate = new();
    private readonly TimeSpan _debounce;
    private readonly TimeProvider _time;
    // The replaced sources are cancelled, never disposed, on purpose: their tokens may still be observed by in-flight
    // fetches (Register, ThrowIfCancellationRequested) and disposing would race with them. They own no timer
    // (no CancelAfter) nor wait handle until one is requested, so the GC reclaims them; same for Dispose below.
    private CancellationTokenSource _pending = new();
    private int _generation;
    private string _text = string.Empty;
    private bool _disposed;

    /// <param name="debounce">Delay of <see cref="DebounceAsync"/>; null = <see cref="DefaultDebounce"/>.</param>
    /// <param name="time">Clock of the debounce (tests); null = system clock.</param>
    public PaletteSearchSession(TimeSpan? debounce = null, TimeProvider? time = null)
    {
        _debounce = debounce ?? DefaultDebounce;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Generation of the latest search (0 before the first one).</summary>
    public int CurrentGeneration
    {
        get
        {
            lock (_gate) return _generation;
        }
    }

    /// <summary>Text of the latest search (empty before the first one).</summary>
    public string CurrentText
    {
        get
        {
            lock (_gate) return _text;
        }
    }

    /// <summary>Starts a new search: next generation, the previous search is cancelled.</summary>
    public PaletteSearchTicket Begin(string? text)
    {
        CancellationTokenSource previous;
        PaletteSearchTicket ticket;
        lock (_gate)
        {
            previous = _pending;
            _pending = new CancellationTokenSource();
            if (_disposed) _pending.Cancel();
            _generation++;
            _text = text ?? string.Empty;
            ticket = new PaletteSearchTicket(_generation, _pending.Token);
        }

        // Outside the lock: cancellation callbacks may run synchronously.
        previous.Cancel();
        return ticket;
    }

    /// <summary>Ticket of the current search (redraws reuse it without starting a new generation).</summary>
    public PaletteSearchTicket Current()
    {
        lock (_gate) return new PaletteSearchTicket(_generation, _pending.Token);
    }

    /// <summary>True when <paramref name="generation"/> is still the current one.</summary>
    public bool IsCurrent(int generation)
    {
        lock (_gate) return generation == _generation;
    }

    /// <summary>
    /// Waits the debounce delay; false when the search was cancelled or superseded meanwhile (never throws for that).
    /// </summary>
    public async Task<bool> DebounceAsync(PaletteSearchTicket ticket)
    {
        try
        {
            await Task.Delay(_debounce, _time, ticket.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return false;
        }

        return !ticket.Token.IsCancellationRequested && IsCurrent(ticket.Generation);
    }

    /// <summary>
    /// Runs <paramref name="publish"/> under the session lock when <paramref name="generation"/> is current;
    /// returns false (nothing run) otherwise. Raise change notifications after it returns, not inside.
    /// </summary>
    public bool TryPublish(int generation, Action publish)
    {
        ArgumentNullException.ThrowIfNull(publish);
        lock (_gate)
        {
            if (generation != _generation) return false;
            publish();
            return true;
        }
    }

    /// <summary>Cancels the pending search; later searches start already cancelled.</summary>
    public void Dispose()
    {
        CancellationTokenSource pending;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            pending = _pending;
        }
        pending.Cancel(); // not disposed: see _pending
    }
}
