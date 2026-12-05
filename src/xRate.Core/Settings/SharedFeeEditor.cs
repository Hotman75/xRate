using System.Text.Json.Nodes;
using xRate.Core.Helpers;
using xRate.Core.Rates.Adjustments;

namespace xRate.Core.Settings;

/// <summary>
/// Targeted edit of the fees of preferences.json (Command Palette extension).
/// <list type="bullet">
/// <item>Re-reads the file on each edit (<see cref="SharedPreferencesDocument"/>); missing, unreadable, rejected by the
/// app's deserializer or <c>SchemaVersion</c> too recent: <see cref="SharedFeeEditResult.Unavailable"/>, file
/// untouched. <b>Never creates preferences.json</b>, unless built with initial preferences (standalone extension): a
/// <i>missing</i> file is then created by the first save that changes the fee, from those initial preferences plus the
/// fee; a file created meanwhile by the app is never replaced, the fee is written to it instead.</item>
/// <item>Only the <c>Fees</c> node is rewritten, and within it only <c>Enabled</c>, <c>Percent</c> and
/// <c>Preset</c> (unknown sub-fields kept); the other fields of the document stay as they are.</item>
/// <item>Same values as the app's fees panel: <c>Percent</c> = effective percentage, <c>Preset</c>,
/// <c>Enabled = Percent != 0</c>.</item>
/// </list>
/// Lock shared with <see cref="SharedFavoritesEditor"/>; across processes, named mutex of preferences.json
/// (<see cref="PreferencesFileLock"/>, non-blocking fallback). No reflection (AOT).
/// </summary>
internal sealed class SharedFeeEditor : ISharedFeeEditor
{
    private const string FeesNode = nameof(AppPreferences.Fees);
    private const string EnabledNode = nameof(FeePreferences.Enabled);
    private const string PercentNode = nameof(FeePreferences.Percent);
    private const string PresetNode = nameof(FeePreferences.Preset);

    private readonly string _preferencesPath;
    private readonly string _lockName;
    private readonly TimeSpan _lockTimeout;
    private readonly Func<AppPreferences>? _initialPreferences;

    public SharedFeeEditor(string preferencesPath)
        : this(preferencesPath, PreferencesFileLock.DefaultLockName, PreferencesFileLock.DefaultTimeout)
    {
    }

    /// <param name="preferencesPath">preferences.json.</param>
    /// <param name="initialPreferences">
    /// Initial preferences of a missing file (the ones the app would create); null: a missing file is never created.
    /// </param>
    public SharedFeeEditor(string preferencesPath, Func<AppPreferences>? initialPreferences)
        : this(preferencesPath, PreferencesFileLock.DefaultLockName, PreferencesFileLock.DefaultTimeout, initialPreferences)
    {
    }

    /// <summary>Explicit cross-process lock name and timeout (unit tests).</summary>
    internal SharedFeeEditor(string preferencesPath, string lockName, TimeSpan lockTimeout,
        Func<AppPreferences>? initialPreferences = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(preferencesPath);
        ArgumentException.ThrowIfNullOrEmpty(lockName);
        _preferencesPath = preferencesPath;
        _lockName = lockName;
        _lockTimeout = lockTimeout;
        _initialPreferences = initialPreferences;
    }

    public async Task<SharedFeeEditResult> SetAsync(FeePreset preset, double customPercent, CancellationToken ct = default)
    {
        if (PercentOf(preset, customPercent) is not { } percent) return SharedFeeEditResult.InvalidPercent;

        ct.ThrowIfCancellationRequested();
        await SharedPreferencesDocument.EditLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // The app's writes and this edit never interleave between read and write (null: proceed).
            using IDisposable? crossProcess = await SharedPreferencesDocument.AcquireCrossProcessLockAsync(_lockName, _lockTimeout, ct).ConfigureAwait(false);

            // Second pass only when a missing file was created by the other process meanwhile: the fee then goes to it.
            return await SetOnceAsync(preset, percent, allowSeed: true, ct).ConfigureAwait(false)
                ?? await SetOnceAsync(preset, percent, allowSeed: false, ct).ConfigureAwait(false)
                ?? SharedFeeEditResult.Unavailable;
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
    private async Task<SharedFeeEditResult?> SetOnceAsync(FeePreset preset, double percent, bool allowSeed, CancellationToken ct)
    {
        if (!SharedPreferencesDocument.TryReadOrSeed(_preferencesPath, nameof(SharedFeeEditor),
                allowSeed ? _initialPreferences : null, out var root, out var typed, out bool seeded))
            return SharedFeeEditResult.Unavailable;

        bool enabled = percent != 0;
        FeePreferences current = typed.Fees ?? new FeePreferences();
        // Unchanged: nothing written, and a missing file is not created for nothing.
        if (current.Enabled == enabled && current.Percent == percent && current.Preset == preset) return SharedFeeEditResult.Unchanged;

        ct.ThrowIfCancellationRequested();

        // Unknown sub-fields of the node kept; node missing, null or of another type: replaced by an object.
        if (root[FeesNode] is not JsonObject fees)
        {
            fees = new JsonObject();
            root[FeesNode] = fees;
        }
        fees[EnabledNode] = JsonValue.Create(enabled);
        fees[PercentNode] = JsonValue.Create(percent);
        fees[PresetNode] = JsonValue.Create(preset.ToString());

        if (seeded)
        {
            return await SharedPreferencesDocument.TryCreateAsync(_preferencesPath, root, nameof(SharedFeeEditor)).ConfigureAwait(false) switch
            {
                AtomicCreateOutcome.Created => SharedFeeEditResult.Saved,
                AtomicCreateOutcome.AlreadyExists => null,
                _ => SharedFeeEditResult.Unavailable,
            };
        }

        return await SharedPreferencesDocument.TryWriteAsync(_preferencesPath, root, nameof(SharedFeeEditor)).ConfigureAwait(false)
            ? SharedFeeEditResult.Saved
            : SharedFeeEditResult.Unavailable;
    }

    /// <summary>Percentage written for <paramref name="preset"/>; null when the custom value or the preset is invalid.</summary>
    internal static double? PercentOf(FeePreset preset, double customPercent)
    {
        if (!Enum.IsDefined(preset)) return null;
        if (preset == FeePreset.None) return 0;
        if (FeePresets.PercentOf(preset) is { } fixedPercent) return fixedPercent;

        // Custom.
        if (!double.IsFinite(customPercent) || customPercent < FeePreferences.MinPercent || customPercent > FeePreferences.MaxPercent)
            return null;
        return customPercent;
    }
}
