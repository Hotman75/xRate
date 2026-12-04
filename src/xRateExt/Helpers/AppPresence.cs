using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Windows.System;

namespace xRateExt.Helpers;

/// <summary>
/// Whether the desktop app handles <c>xrate://</c>, known in advance so a command can answer at once (phase 11, V7:
/// no blocking query on the COM thread). The answer is cached and refreshed in the background when older than
/// <see cref="MaxAge"/>. Thread-safe, never throws.
/// </summary>
internal static class AppPresence
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(30);
    private static readonly Uri ProbeUri = new("xrate://");
    private static readonly object Gate = new();

    private static bool? _known;
    private static long _checkedAt; // Stopwatch timestamp of the last answer (0: never)
    private static Task<bool>? _pending;

    /// <summary>Last known answer (null: not known yet). Prefer <see cref="Prime"/> early so it is known on invoke.</summary>
    public static bool? Known
    {
        get
        {
            lock (Gate) return _known;
        }
    }

    /// <summary>Starts a background check when the answer is unknown or older than <see cref="MaxAge"/>.</summary>
    public static void Prime()
    {
        lock (Gate)
        {
            if (_known is not null && Stopwatch.GetElapsedTime(_checkedAt) < MaxAge) return;
        }
        _ = CheckAsync();
    }

    /// <summary>Forgets the answer (the app may have been installed or removed), then checks again in the background.</summary>
    public static void Invalidate()
    {
        lock (Gate) _known = null;
        _ = CheckAsync();
    }

    /// <summary>Asks Windows now (one query at a time); false when the query fails.</summary>
    public static Task<bool> CheckAsync()
    {
        lock (Gate)
        {
            if (_pending is { IsCompleted: false } running) return running;
            _pending = QueryAsync();
            return _pending;
        }
    }

    private static async Task<bool> QueryAsync()
    {
        bool available;
        try
        {
            var status = await Launcher.QueryUriSupportAsync(ProbeUri, LaunchQuerySupportType.Uri).AsTask().ConfigureAwait(false);
            available = status == LaunchQuerySupportStatus.Available;
        }
#pragma warning disable CA1031 // Query failed: treated as absent (the Store page is offered).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"xrate:// query failed: {ex.Message}");
            available = false;
        }

        lock (Gate)
        {
            _known = available;
            _checkedAt = Stopwatch.GetTimestamp();
        }
        return available;
    }
}
