using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Windows.UI.StartScreen;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Launch;

namespace xRate.App.Hosting;

/// <summary>
/// Tasks of the taskbar Jump List (<see cref="JumpListEntries"/>), written at startup in the language of the launch.
/// Idempotent: nothing is saved when the list already holds the same tasks (same arguments and labels, same order);
/// otherwise only xRate's items are replaced (the system group is left as Windows set it). Never throws, never blocks
/// the caller; not called in demo (the demo must not change the user's Jump List).
/// </summary>
internal static class JumpListUpdater
{
    private const string LogoUri = "ms-appx:///Assets/Square44x44Logo.png";

    /// <summary>Starts the update in the background; failures (unpackaged run, shell unavailable) are logged.</summary>
    public static void UpdateInBackground(IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        IReadOnlyList<JumpListEntry> entries;
        try
        {
            entries = JumpListEntries.Build(texts);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"JumpListUpdater: tasks not built: {ex.Message}");
            return;
        }
        _ = UpdateAsync(entries);
    }

    private static async Task UpdateAsync(IReadOnlyList<JumpListEntry> entries)
    {
        try
        {
            if (!JumpList.IsSupported()) return;
            var list = await JumpList.LoadCurrentAsync();
            if (Matches(list.Items, entries)) return;

            list.Items.Clear();
            foreach (var entry in entries)
            {
                var item = JumpListItem.CreateWithArguments(entry.Arguments, entry.Label);
                item.Logo = new Uri(LogoUri);
                list.Items.Add(item);
            }
            await list.SaveAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"JumpListUpdater: Jump List not updated: {ex.Message}");
        }
    }

    /// <summary>
    /// True when <paramref name="items"/> are exactly <paramref name="entries"/> (arguments and labels, in order). A task
    /// the user removed stays in the list (<see cref="JumpListItem.RemovedByUser"/>) and still matches: it is never forced back.
    /// </summary>
    private static bool Matches(IList<JumpListItem> items, IReadOnlyList<JumpListEntry> entries)
    {
        if (items.Count != entries.Count) return false;
        for (int i = 0; i < entries.Count; i++)
        {
            var item = items[i];
            if (item.Kind != JumpListItemKind.Arguments
                || !string.Equals(item.Arguments, entries[i].Arguments, StringComparison.Ordinal)
                || !string.Equals(item.DisplayName, entries[i].Label, StringComparison.Ordinal)) return false;
        }
        return true;
    }
}
