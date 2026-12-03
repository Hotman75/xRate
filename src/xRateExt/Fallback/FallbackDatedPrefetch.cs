using System;
using System.Threading;
using System.Threading.Tasks;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;

namespace xRateExt.Fallback;

/// <summary>
/// Lot E (E5): dated rates of a past-date root search ("100 usd to eur on 2024-03-01") fetched in the background, so
/// that the fallback item can show it (it never shows today's rate for a dated query). One fetch per query, started
/// once typing pauses (<see cref="Debounce"/>), the previous one cancelled by a new query; <c>loaded</c> runs after a
/// fetch so that the item re-reads the memory cache. Never throws.
/// </summary>
internal sealed class FallbackDatedPrefetch
{
    /// <summary>Pause of the typing before any request (a root search changes at each keystroke).</summary>
    public static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(600);

    private readonly PaletteRateAcquirer _acquirer;
    private readonly Action<string> _loaded;
    private readonly object _gate = new();
    private string? _query;
    private CancellationTokenSource? _cts;

    /// <param name="acquirer">Rates acquisition (dated rates, network allowed).</param>
    /// <param name="loaded">Called with the query whose dated rates were fetched.</param>
    public FallbackDatedPrefetch(PaletteRateAcquirer acquirer, Action<string> loaded)
    {
        _acquirer = acquirer;
        _loaded = loaded;
    }

    /// <summary>Schedules the fetch of the dated rates of <paramref name="intent"/>; nothing if this query was already scheduled.</summary>
    public void Schedule(string query, PaletteIntent intent, PaletteContext context)
    {
        CancellationToken token;
        lock (_gate)
        {
            if (string.Equals(_query, query, StringComparison.Ordinal)) return;
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            token = _cts.Token;
            _query = query;
        }

        _ = Task.Run(() => FetchAsync(query, intent, context, token));
    }

    /// <summary>Cancels the pending fetch (the root search is no longer a dated conversion).</summary>
    public void Cancel()
    {
        lock (_gate)
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
            _query = null;
        }
    }

    private async Task FetchAsync(string query, PaletteIntent intent, PaletteContext context, CancellationToken token)
    {
        try
        {
            await Task.Delay(Debounce, token).ConfigureAwait(false);
            PaletteRateSet rates = await _acquirer.AcquireAsync(intent, context, token).ConfigureAwait(false);
            if (token.IsCancellationRequested || !rates.IsComplete) return;
            _loaded(query);
        }
        catch (OperationCanceledException)
        {
        }
#pragma warning disable CA1031 // Background task: the item stays hidden.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Fallback dated prefetch failed: {ex.Message}");
        }
    }
}
