using System.Diagnostics;
using System.Text.Json;
using xRate.Core.Helpers;
using xRate.Core.Services;

namespace xRate.Core.Settings;

/// <summary>
/// Read-only access to the v1 settings.json for creating the v2 preferences (first launch).
/// Unlike <see cref="SettingsService.GetSettings"/> (EUR → USD as soon as the file is unreadable), it distinguishes
/// "readable file" from "unreadable file": empty, truncated, <c>null</c> or mistyped content often comes
/// from a non-atomic write in progress by the old extension (1.0.2, <c>FileMode.Create</c>). The read is
/// briefly retried, then the file is treated as missing (null): the migration then takes the regional
/// defaults instead of presenting EUR → USD as the user's choice.
/// Never modifies the file; <see cref="SettingsService"/> is unchanged for its other callers.
/// </summary>
internal static class LegacySettingsReader
{
    /// <summary>Number of reads before giving up (file being written).</summary>
    internal const int DefaultMaxAttempts = 5;

    /// <summary>Base wait between two reads (multiplied by the attempt number: 50, 100, 150, 200 ms).</summary>
    internal static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromMilliseconds(50);

    /// <summary>Maximum total duration of the re-reads (waits included), measured from the first read.</summary>
    internal static readonly TimeSpan DefaultRetryBudget = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// v1 settings validated like <see cref="SettingsService"/> (unknown codes → EUR / USD), or null if the file
    /// is missing, cannot be read (I/O: <see cref="AtomicFile.TryReadAllText"/> already retried), or remains
    /// undeserializable after <see cref="DefaultMaxAttempts"/> reads or <see cref="DefaultRetryBudget"/>.
    /// </summary>
    public static UserSettings? TryRead(string path) => TryRead(path, DefaultMaxAttempts, DefaultRetryDelay);

    /// <summary><see cref="TryRead(string)"/> with explicit attempts and wait (unit tests).</summary>
    internal static UserSettings? TryRead(string path, int maxAttempts, TimeSpan retryDelay) =>
        TryRead(path, maxAttempts, retryDelay, DefaultRetryBudget, Thread.Sleep);

    /// <summary>
    /// <see cref="TryRead(string)"/> with explicit attempts, wait, budget and wait function: tests pass
    /// a <paramref name="wait"/> that counts the attempts or finishes a write in progress, without sleeping.
    /// </summary>
    /// <param name="wait">Wait between two reads (<see cref="Thread.Sleep(TimeSpan)"/> in production), capped at the remaining budget.</param>
    /// <param name="clock">Budget measurement; null = <see cref="TimeProvider.System"/> (<see cref="Stopwatch"/> timestamps).</param>
    internal static UserSettings? TryRead(
        string path, int maxAttempts, TimeSpan retryDelay, TimeSpan retryBudget, Action<TimeSpan> wait, TimeProvider? clock = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(wait);

        clock ??= TimeProvider.System;
        long start = clock.GetTimestamp();
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            if (!File.Exists(path)) return null;

            // I/O failure (persistent lock, access denied, file deleted): AtomicFile already retried, no point waiting.
            if (!AtomicFile.TryReadAllText(path, out var json)) return null;

            if (TryParse(json, out var settings)) return settings;

            // Undeserializable content (non-atomic write in progress): re-read, within the budget.
            if (attempt == maxAttempts) break;
            var remaining = retryBudget - clock.GetElapsedTime(start);
            if (remaining <= TimeSpan.Zero) break;
            var delay = retryDelay * attempt;
            wait(delay < remaining ? delay : remaining);
        }

        Debug.WriteLine($"LegacySettingsReader: '{path}' unreadable, treated as missing.");
        return null;
    }

    /// <summary>
    /// True if <paramref name="json"/> is a deserializable (non-null) v1 settings object; the codes are then
    /// validated by <see cref="SettingsService.Validate"/>. False for empty, truncated, <c>null</c> or mistyped content.
    /// </summary>
    internal static bool TryParse(string json, out UserSettings settings)
    {
        settings = new UserSettings();
        UserSettings? loaded;
        try
        {
            loaded = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.UserSettings);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return false;
        }

        if (loaded is null) return false;
        settings = SettingsService.Validate(loaded);
        return true;
    }
}
