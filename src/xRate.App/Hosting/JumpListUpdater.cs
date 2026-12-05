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
/// Idempotent: tasks are compared by their arguments (<see cref="JumpListReconciler"/>); nothing is saved when the list is
/// up to date. Otherwise the list is edited in place: labels follow the language, missing tasks are added, a task the user
/// removed is never added back nor touched (it keeps its old label, hidden);
/// only xRate's items are edited (the system group is left as Windows set it). Never throws, never blocks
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
            var items = new List<JumpListItem>(list.Items);
            var changes = JumpListReconciler.Plan(items.ConvertAll(SnapshotOf), entries);
            if (changes.IsEmpty) return;

            // In place, so that a task the user removed stays in the list (and hidden): never Clear() and re-add.
            foreach (var (index, label) in changes.Relabel) items[index].DisplayName = label;
            foreach (int index in changes.Remove) list.Items.Remove(items[index]);
            foreach (var entry in changes.Add)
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

    /// <summary>What the reconciler compares: arguments (tasks only), label, removed by the user.</summary>
    private static JumpListItemSnapshot SnapshotOf(JumpListItem item) => new(
        item.Kind == JumpListItemKind.Arguments ? item.Arguments : null,
        item.DisplayName ?? string.Empty,
        item.RemovedByUser);
}
