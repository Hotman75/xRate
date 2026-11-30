namespace xRate.Core.Settings;

/// <summary>Outcome of <see cref="FavoritesManager.Add"/>.</summary>
public enum AddFavoriteResult
{
    Added,
    InvalidCode,
    AlreadyPresent,
    IsSource,
    LimitReached
}
