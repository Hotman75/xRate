namespace xRate.Core.Settings;

/// <summary>
/// Shared favorites editor of the demo mode: never reads nor writes a file, every edit returns
/// <see cref="SharedFavoriteEditResult.Unavailable"/> (the demo preferences live in memory only).
/// </summary>
internal sealed class UnavailableSharedFavoritesEditor : ISharedFavoritesEditor
{
    public static UnavailableSharedFavoritesEditor Instance { get; } = new();

    private UnavailableSharedFavoritesEditor()
    {
    }

    public Task<SharedFavoriteEditResult> AddAsync(string? code, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(SharedFavoriteEditResult.Unavailable);
    }

    public Task<SharedFavoriteEditResult> RemoveAsync(string? code, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(SharedFavoriteEditResult.Unavailable);
    }

    public Task<SharedFavoriteEditResult> MoveAsync(string? code, int offset, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(SharedFavoriteEditResult.Unavailable);
    }

    public Task<SharedFavoriteEditResult> RestoreAsync(string? code, IReadOnlyList<string> before, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(SharedFavoriteEditResult.Unavailable);
    }

    public Task<SharedFavoriteEditResult> SetDefaultPairAsync(string? source, string? target, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(SharedFavoriteEditResult.Unavailable);
    }
}
