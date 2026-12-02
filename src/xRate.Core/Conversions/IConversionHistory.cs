namespace xRate.Core.Conversions;

/// <summary>
/// Conversion history (phase 7b §2.5): newest first, at most <see cref="MaxItems"/>, a consecutive duplicate is ignored.
/// Thread-safe; <see cref="Changed"/> may be raised on any thread.
/// </summary>
public interface IConversionHistory
{
    /// <summary>Maximum number of entries kept.</summary>
    const int MaxItems = 200;

    /// <summary>Entries, newest first (snapshot).</summary>
    IReadOnlyList<ConversionRecord> Items { get; }

    /// <summary>Raised after <see cref="Items"/> changed.</summary>
    event EventHandler? Changed;

    /// <summary>Adds <paramref name="record"/> on top; false when ignored (same conversion as the newest entry).</summary>
    Task<bool> AddAsync(ConversionRecord record, CancellationToken ct = default);

    /// <summary>Removes <paramref name="record"/>; false when absent.</summary>
    Task<bool> RemoveAsync(ConversionRecord record, CancellationToken ct = default);

    /// <summary>Removes every entry.</summary>
    Task ClearAsync(CancellationToken ct = default);
}
