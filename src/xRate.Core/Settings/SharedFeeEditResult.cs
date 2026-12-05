namespace xRate.Core.Settings;

/// <summary>Outcome of an <see cref="ISharedFeeEditor"/> edit of preferences.json.</summary>
public enum SharedFeeEditResult
{
    /// <summary>The fee was written.</summary>
    Saved,

    /// <summary>The file already held this fee (file untouched).</summary>
    Unchanged,

    /// <summary>Custom percentage not finite or outside [-25, 25], or unknown preset (file untouched).</summary>
    InvalidPercent,

    /// <summary>
    /// preferences.json missing (and not creatable), unreadable, or written by a newer schema (&gt; 2): not modified.
    /// </summary>
    Unavailable
}
