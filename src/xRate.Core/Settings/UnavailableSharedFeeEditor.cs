namespace xRate.Core.Settings;

/// <summary>
/// Shared fee editor of the demo mode: never reads nor writes a file, every edit returns
/// <see cref="SharedFeeEditResult.Unavailable"/> (the demo preferences live in memory only).
/// </summary>
internal sealed class UnavailableSharedFeeEditor : ISharedFeeEditor
{
    public static UnavailableSharedFeeEditor Instance { get; } = new();

    private UnavailableSharedFeeEditor()
    {
    }

    public Task<SharedFeeEditResult> SetAsync(FeePreset preset, double customPercent, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(SharedFeeEditResult.Unavailable);
    }
}
