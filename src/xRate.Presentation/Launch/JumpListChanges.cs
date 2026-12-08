namespace xRate.Presentation.Launch;

/// <summary>
/// Edits that bring the loaded Jump List in line with <see cref="JumpListEntries"/> (<see cref="JumpListReconciler"/>).
/// Indices refer to the items as loaded; apply the labels first, then the removals, then the additions (at the end).
/// </summary>
/// <param name="Relabel">Items whose label changes (language changed): index and new label.</param>
/// <param name="Remove">Items to remove (not a task of this version, or a duplicate), in ascending order.</param>
/// <param name="Add">Tasks missing from the list, in display order.</param>
public sealed record JumpListChanges(
    IReadOnlyList<(int Index, string Label)> Relabel,
    IReadOnlyList<int> Remove,
    IReadOnlyList<JumpListEntry> Add)
{
    /// <summary>No change: nothing to save.</summary>
    public static JumpListChanges None { get; } = new([], [], []);

    /// <summary>True when the list is already up to date.</summary>
    public bool IsEmpty => Relabel.Count == 0 && Remove.Count == 0 && Add.Count == 0;
}
