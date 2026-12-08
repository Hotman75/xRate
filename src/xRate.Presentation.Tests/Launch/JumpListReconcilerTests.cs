using xRate.Presentation.Launch;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Launch;

/// <summary>Jump List compared by arguments: labels follow the language, removed tasks never come back.</summary>
public class JumpListReconcilerTests
{
    private static readonly IReadOnlyList<JumpListEntry> Entries = JumpListEntries.Build(EnglishAppTexts.Instance);

    private static JumpListItemSnapshot Item(string arguments, string label, bool removed = false) => new(arguments, label, removed);

    private static List<JumpListItemSnapshot> Current() =>
        [.. Entries.Select(e => Item(e.Arguments, e.Label))];

    [Fact]
    public void SameTasks_NothingToDo()
    {
        Assert.True(JumpListReconciler.Plan(Current(), Entries).IsEmpty);
    }

    [Fact]
    public void EmptyList_AddsEveryTask()
    {
        var changes = JumpListReconciler.Plan([], Entries);

        Assert.Equal(Entries, changes.Add);
        Assert.Empty(changes.Remove);
        Assert.Empty(changes.Relabel);
    }

    [Fact]
    public void OtherLanguage_RelabeledInPlace_NothingAddedOrRemoved()
    {
        List<JumpListItemSnapshot> french =
        [
            Item("xrate://compact", "Fenêtre compacte"),
            Item("xrate://quick", "Conversion rapide"),
            Item("xrate://clipboard", "Convertir le presse-papiers"),
        ];

        var changes = JumpListReconciler.Plan(french, Entries);

        Assert.Equal([(0, "Compact window"), (1, "Quick convert"), (2, "Convert clipboard")], changes.Relabel);
        Assert.Empty(changes.Add);
        Assert.Empty(changes.Remove);
    }

    [Fact]
    public void TaskRemovedByUser_NeverAddedBack_EvenAfterALanguageChange()
    {
        List<JumpListItemSnapshot> items =
        [
            Item("xrate://compact", "Fenêtre compacte"),
            Item("xrate://quick", "Conversion rapide", removed: true),
            Item("xrate://clipboard", "Convertir le presse-papiers"),
        ];

        var changes = JumpListReconciler.Plan(items, Entries);

        Assert.Empty(changes.Add);
        Assert.Empty(changes.Remove);
        Assert.DoesNotContain(changes.Relabel, r => r.Index == 1);
        Assert.Equal(2, changes.Relabel.Count);
    }

    [Fact]
    public void TaskRemovedByUser_SameLanguage_NothingToDo()
    {
        var items = Current();
        items[2] = items[2] with { RemovedByUser = true };

        Assert.True(JumpListReconciler.Plan(items, Entries).IsEmpty);
    }

    [Fact]
    public void UnknownItemAndDuplicate_Removed_MissingTaskAdded()
    {
        List<JumpListItemSnapshot> items =
        [
            Item("xrate://compact", "Compact window"),
            Item("xrate://old", "Old task"),
            new JumpListItemSnapshot(null, string.Empty, false),
            Item("xrate://compact", "Compact window"),
            Item("xrate://quick", "Quick convert"),
        ];

        var changes = JumpListReconciler.Plan(items, Entries);

        Assert.Equal([1, 2, 3], changes.Remove);
        Assert.Equal([Entries[2]], changes.Add);
        Assert.Empty(changes.Relabel);
    }

    [Fact]
    public void OtherOrder_NotRewritten()
    {
        var items = Current();
        items.Reverse();

        Assert.True(JumpListReconciler.Plan(items, Entries).IsEmpty);
    }
}
