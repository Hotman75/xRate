using System.Text.Json.Nodes;
using xRate.Core.Helpers;

namespace xRate.Core.Settings;

/// <summary>
/// Targeted edit of the copy format of preferences.json (Command Palette extension).
/// <list type="bullet">
/// <item>Re-reads the file on each edit (<see cref="SharedPreferencesDocument"/>); missing, unreadable, rejected by the
/// app's deserializer or <c>SchemaVersion</c> too recent: <see cref="SharedCopyFormatEditResult.Unavailable"/>, file
/// untouched. <b>Never creates preferences.json</b>, unless built with initial preferences (standalone extension): a
/// <i>missing</i> file is then created by the first save that changes the separator; a file created meanwhile by the
/// app is never replaced, the separator is written to it instead.</item>
/// <item>Only the <c>CopyDecimalSeparator</c> field is rewritten (by name, as the app writes it); the other fields of
/// the document stay as they are.</item>
/// </list>
/// Lock shared with <see cref="SharedFavoritesEditor"/> and <see cref="SharedFeeEditor"/>; across processes, named mutex
/// of preferences.json (<see cref="PreferencesFileLock"/>, non-blocking fallback). No reflection (AOT).
/// </summary>
internal sealed class SharedCopyFormatEditor : ISharedCopyFormatEditor
{
    private const string SeparatorNode = nameof(AppPreferences.CopyDecimalSeparator);

    private readonly string _preferencesPath;
    private readonly string _lockName;
    private readonly TimeSpan _lockTimeout;
    private readonly Func<AppPreferences>? _initialPreferences;

    /// <param name="preferencesPath">preferences.json.</param>
    /// <param name="initialPreferences">
    /// Initial preferences of a missing file (the ones the app would create); null: a missing file is never created.
    /// </param>
    public SharedCopyFormatEditor(string preferencesPath, Func<AppPreferences>? initialPreferences = null)
        : this(preferencesPath, PreferencesFileLock.DefaultLockName, PreferencesFileLock.DefaultTimeout, initialPreferences)
    {
    }

    /// <summary>Explicit cross-process lock name and timeout (unit tests).</summary>
    internal SharedCopyFormatEditor(string preferencesPath, string lockName, TimeSpan lockTimeout,
        Func<AppPreferences>? initialPreferences = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(preferencesPath);
        ArgumentException.ThrowIfNullOrEmpty(lockName);
        _preferencesPath = preferencesPath;
        _lockName = lockName;
        _lockTimeout = lockTimeout;
        _initialPreferences = initialPreferences;
    }

    public async Task<SharedCopyFormatEditResult> SetDecimalSeparatorAsync(CopyDecimalSeparator separator, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(separator)) return SharedCopyFormatEditResult.Invalid;

        ct.ThrowIfCancellationRequested();
        await SharedPreferencesDocument.EditLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // The app's writes and this edit never interleave between read and write (null: proceed).
            using IDisposable? crossProcess = await SharedPreferencesDocument.AcquireCrossProcessLockAsync(_lockName, _lockTimeout, ct).ConfigureAwait(false);

            // Second pass only when a missing file was created by the other process meanwhile: the value then goes to it.
            return await SetOnceAsync(separator, allowSeed: true, ct).ConfigureAwait(false)
                ?? await SetOnceAsync(separator, allowSeed: false, ct).ConfigureAwait(false)
                ?? SharedCopyFormatEditResult.Unavailable;
        }
        finally
        {
            SharedPreferencesDocument.EditLock.Release();
        }
    }

    /// <summary>
    /// One read → edit → write cycle (locks held by the caller). Null when the file was missing, then created by another
    /// process before this one could create it (nothing written: run the cycle again on that file).
    /// </summary>
    private async Task<SharedCopyFormatEditResult?> SetOnceAsync(CopyDecimalSeparator separator, bool allowSeed, CancellationToken ct)
    {
        if (!SharedPreferencesDocument.TryReadOrSeed(_preferencesPath, nameof(SharedCopyFormatEditor),
                allowSeed ? _initialPreferences : null, out var root, out var typed, out bool seeded))
            return SharedCopyFormatEditResult.Unavailable;

        // Unchanged: nothing written, and a missing file is not created for nothing.
        if (typed.CopyDecimalSeparator == separator) return SharedCopyFormatEditResult.Unchanged;

        ct.ThrowIfCancellationRequested();
        root[SeparatorNode] = JsonValue.Create(separator.ToString());

        if (seeded)
        {
            return await SharedPreferencesDocument.TryCreateAsync(_preferencesPath, root, nameof(SharedCopyFormatEditor)).ConfigureAwait(false) switch
            {
                AtomicCreateOutcome.Created => SharedCopyFormatEditResult.Saved,
                AtomicCreateOutcome.AlreadyExists => null,
                _ => SharedCopyFormatEditResult.Unavailable,
            };
        }

        return await SharedPreferencesDocument.TryWriteAsync(_preferencesPath, root, nameof(SharedCopyFormatEditor)).ConfigureAwait(false)
            ? SharedCopyFormatEditResult.Saved
            : SharedCopyFormatEditResult.Unavailable;
    }
}
