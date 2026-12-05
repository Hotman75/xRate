namespace xRate.Core.Settings;

/// <summary>Outcome of an <see cref="ISharedCopyFormatEditor"/> edit of preferences.json.</summary>
public enum SharedCopyFormatEditResult
{
    /// <summary>The separator was written.</summary>
    Saved,

    /// <summary>The file already held this separator (file untouched).</summary>
    Unchanged,

    /// <summary>Unknown separator value (file untouched).</summary>
    Invalid,

    /// <summary>
    /// preferences.json missing (and not creatable), unreadable, or written by a newer schema (&gt; 2): not modified.
    /// </summary>
    Unavailable
}
