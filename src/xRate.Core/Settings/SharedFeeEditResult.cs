namespace xRate.Core.Settings;

/// <summary>Outcome of an <see cref="ISharedFeeEditor"/> edit of preferences.json (Lot E, E9).</summary>
public enum SharedFeeEditResult
{
    /// <summary>The fee was written.</summary>
    Saved,

    /// <summary>The file already held this fee (file untouched).</summary>
    Unchanged,

    /// <summary>Custom percentage not finite or outside [-25, 25], or unknown preset (file untouched).</summary>
    InvalidPercent,

    /// <summary>preferences.json missing, unreadable, or written by a newer schema (&gt; 2): never created nor modified.</summary>
    Unavailable
}
