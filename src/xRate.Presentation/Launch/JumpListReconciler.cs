namespace xRate.Presentation.Launch;

/// <summary>
/// Compares the loaded Jump List with the expected tasks by their launch arguments (never by label: the label follows
/// the language) and lists the edits to make (<see cref="JumpListChanges"/>). Pure, no I/O.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Task present, same label: kept as is. Other label (language changed): relabeled in place.</item>
/// <item>Task the user removed (<see cref="JumpListItemSnapshot.RemovedByUser"/>): left untouched, label included, so
/// that it is neither added back nor modified (the shell keeps it hidden as long as it stays in the list; touching it is
/// not documented as safe). It thus keeps its old label, never shown.</item>
/// <item>Task missing: added at the end. Item that is not one of the tasks (older version, other kind) or a second item
/// with the same arguments: removed.</item>
/// <item>Order is not compared: a list holding the right tasks in another order is not rewritten.</item>
/// </list>
/// </remarks>
public static class JumpListReconciler
{
    /// <summary>Edits that turn <paramref name="items"/> into <paramref name="entries"/>; <see cref="JumpListChanges.None"/> when up to date.</summary>
    public static JumpListChanges Plan(IReadOnlyList<JumpListItemSnapshot> items, IReadOnlyList<JumpListEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(entries);

        var expected = new Dictionary<string, JumpListEntry>(StringComparer.Ordinal);
        foreach (var entry in entries) expected.TryAdd(entry.Arguments, entry);

        var relabel = new List<(int Index, string Label)>();
        var remove = new List<int>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item.Arguments is not { } arguments || !expected.TryGetValue(arguments, out var entry) || !seen.Add(arguments))
            {
                remove.Add(i);
                continue;
            }
            if (!item.RemovedByUser && !string.Equals(item.Label, entry.Label, StringComparison.Ordinal))
                relabel.Add((i, entry.Label));
        }

        var add = new List<JumpListEntry>();
        foreach (var entry in entries)
        {
            if (seen.Add(entry.Arguments)) add.Add(entry);
        }

        return relabel.Count == 0 && remove.Count == 0 && add.Count == 0 ? JumpListChanges.None : new JumpListChanges(relabel, remove, add);
    }
}
