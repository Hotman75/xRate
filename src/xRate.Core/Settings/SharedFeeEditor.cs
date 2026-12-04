using System.Text.Json.Nodes;
using xRate.Core.Rates.Adjustments;

namespace xRate.Core.Settings;

/// <summary>
/// Édition ciblée des frais de preferences.json (extension Command Palette, Lot E, E9).
/// <list type="bullet">
/// <item>Relit le fichier à chaque édition (<see cref="SharedPreferencesDocument"/>) ; absent, illisible, refusé par le
/// désérialiseur de l'app ou <c>SchemaVersion</c> trop récent : <see cref="SharedFeeEditResult.Unavailable"/>, fichier
/// intact. <b>Ne crée jamais preferences.json.</b></item>
/// <item>Seul le nœud <c>Fees</c> est réécrit, et dans ce nœud seulement <c>Enabled</c>, <c>Percent</c> et
/// <c>Preset</c> (sous-champs inconnus conservés) ; les autres champs du document restent tels quels.</item>
/// <item>Mêmes valeurs que le panneau des frais de l'app : <c>Percent</c> = pourcentage effectif, <c>Preset</c>,
/// <c>Enabled = Percent != 0</c>.</item>
/// </list>
/// Verrou partagé avec <see cref="SharedFavoritesEditor"/> ; entre process, mutex nommé de preferences.json
/// (<see cref="PreferencesFileLock"/>, revue phase 11, repli non bloquant). Aucune réflexion (AOT).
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
            // Phase 11 review: the app's writes and this edit never interleave between read and write (null: proceed).
            using IDisposable? crossProcess = await SharedPreferencesDocument.AcquireCrossProcessLockAsync(_lockName, _lockTimeout, ct).ConfigureAwait(false);

            if (!SharedPreferencesDocument.TryRead(_preferencesPath, nameof(SharedFeeEditor), out var root, out var typed))
                return SharedFeeEditResult.Unavailable;

            bool enabled = percent != 0;
            FeePreferences current = typed.Fees ?? new FeePreferences();
            if (current.Enabled == enabled && current.Percent == percent && current.Preset == preset) return SharedFeeEditResult.Unchanged;

            ct.ThrowIfCancellationRequested();

            // Sous-champs inconnus du nœud conservés ; nœud absent, nul ou d'un autre type : remplacé par un objet.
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
