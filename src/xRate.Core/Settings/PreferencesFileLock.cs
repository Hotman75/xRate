using xRate.Core.Alerts;

namespace xRate.Core.Settings;

/// <summary>
/// Cross-process lock of preferences.json (phase 11 review): wraps each read-modify-write cycle of the file, in the app
/// (<see cref="PreferencesService.AcquireEditLockAsync"/>, used by the app's preferences updater) and in the Command
/// Palette extension (<see cref="SharedFavoritesEditor"/>, <see cref="SharedFeeEditor"/>), so that one process never
/// overwrites an edit the other made between its read and its write.
/// <list type="bullet">
/// <item>Named mutex <see cref="DefaultLockName"/> (<see cref="NamedMutexLock"/>), same mechanism as the history cache
/// (<c>Local\xRate.History</c>): the app and the extension are two full-trust MSIX packages of the same session, so they
/// share the <c>Local\</c> namespace (not an AppContainer). To be checked on a real deployment, as for the history lock.</item>
/// <item>Non-blocking fallback, as in the history store: when the mutex cannot be acquired in time (holder hung, mutex
/// error), the cycle proceeds anyway; writes stay atomic (<c>AtomicFile</c>), at worst the read-to-write window of a
/// few milliseconds is no longer covered, as before this lock.</item>
/// <item>Not reentrant: never acquire it twice in one flow.</item>
/// </list>
/// </summary>
internal static class PreferencesFileLock
{
    /// <summary>Cross-process lock shared by the app and the extension.</summary>
    public const string DefaultLockName = @"Local\xRate.Preferences";

    /// <summary>Maximum wait for the lock (held a few milliseconds by a cycle) before proceeding without it.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Acquires <paramref name="name"/>; null when it cannot be acquired within <paramref name="timeout"/> or the mutex
    /// fails (the caller proceeds without it). Throws only <see cref="OperationCanceledException"/> when
    /// <paramref name="ct"/> is canceled. Dispose the result to release the lock.
    /// </summary>
    public static async Task<IDisposable?> TryAcquireAsync(string name, TimeSpan timeout, CancellationToken ct = default)
    {
        try
        {
            return await NamedMutexLock.AcquireAsync(name, timeout, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"PreferencesFileLock: cross-process lock unavailable: {ex.Message}");
            return null;
        }
    }
}
