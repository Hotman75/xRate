namespace xRate.Core.Settings;

/// <summary>
/// Shared copy format editor of the demo mode: never reads nor writes a file, every edit returns
/// <see cref="SharedCopyFormatEditResult.Unavailable"/> (the demo preferences live in memory only).
/// </summary>
internal sealed class UnavailableSharedCopyFormatEditor : ISharedCopyFormatEditor
{
    public static UnavailableSharedCopyFormatEditor Instance { get; } = new();

    private UnavailableSharedCopyFormatEditor()
    {
    }

    public Task<SharedCopyFormatEditResult> SetDecimalSeparatorAsync(CopyDecimalSeparator separator, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(SharedCopyFormatEditResult.Unavailable);
    }
}
