using System.Text.Json.Nodes;
using xRate.Core.Rates.Adjustments;

namespace xRate.Core.Settings;

/// <summary>
/// Targeted edit of the fees of preferences.json (Command Palette extension).
/// <list type="bullet">
/// <item>Re-reads the file on each edit (<see cref="SharedPreferencesDocument"/>); missing, unreadable, rejected by the
/// app's deserializer or <c>SchemaVersion</c> too recent: <see cref="SharedFeeEditResult.Unavailable"/>, file
/// untouched. <b>Never creates preferences.json.</b></item>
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

    public SharedFeeEditor(string preferencesPath)
        : this(preferencesPath, PreferencesFileLock.DefaultLockName, PreferencesFileLock.DefaultTimeout)
    {
    }

    /// <summary>Explicit cross-process lock name and timeout (unit tests).</summary>
    internal SharedFeeEditor(string preferencesPath, string lockName, TimeSpan lockTimeout)
    {
        ArgumentException.ThrowIfNullOrEmpty(preferencesPath);
        ArgumentException.ThrowIfNullOrEmpty(lockName);
        _preferencesPath = preferencesPath;
        _lockName = lockName;
        _lockTimeout = lockTimeout;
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

            if (!SharedPreferencesDocument.TryRead(_preferencesPath, nameof(SharedFeeEditor), out var root, out var typed))
                return SharedFeeEditResult.Unavailable;

            bool enabled = percent != 0;
            FeePreferences current = typed.Fees ?? new FeePreferences();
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

            return await SharedPreferencesDocument.TryWriteAsync(_preferencesPath, root, nameof(SharedFeeEditor)).ConfigureAwait(false)
                ? SharedFeeEditResult.Saved
                : SharedFeeEditResult.Unavailable;
        }
        finally
        {
            SharedPreferencesDocument.EditLock.Release();
        }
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
