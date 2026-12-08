namespace xRate.Core.Settings;

/// <summary>Outcome of an <see cref="ISharedFavoritesEditor"/> edit of preferences.json.</summary>
public enum SharedFavoriteEditResult
{
    /// <summary>The code was added to the favorites.</summary>
    Added,

    /// <summary>The code was removed from the favorites.</summary>
    Removed,

    /// <summary>Add: the code is already a favorite (file untouched).</summary>
    AlreadyPresent,

    /// <summary>Remove: the code is not a favorite (file untouched).</summary>
    NotPresent,

    /// <summary>Add: the code is the source currency (file untouched).</summary>
    IsSource,

    /// <summary>Add: <see cref="AppPreferences.MaxFavorites"/> favorites already (file untouched).</summary>
    LimitReached,

    /// <summary>The code is not a valid, known currency code (file untouched).</summary>
    InvalidCode,

    /// <summary>
    /// preferences.json missing (and not creatable), unreadable, or written by a newer schema (&gt; 2): not modified.
    /// </summary>
    Unavailable,

    /// <summary>Move: the favorite was moved.</summary>
    Moved,

    /// <summary>Move: the favorite is already first (up) or last (down); file untouched.</summary>
    AtEdge,

    /// <summary>Default pair: the source and the first favorite are the requested pair (written, or already so).</summary>
    DefaultPairSet
}
