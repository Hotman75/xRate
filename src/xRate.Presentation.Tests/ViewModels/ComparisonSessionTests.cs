using xRate.Core.Settings;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Phase 11 : choix Compare optimistes (génération par champ, choix non enregistré abandonné au changement suivant).</summary>
public sealed class ComparisonSessionTests
{
    private static readonly string[] Favorites = ["USD", "GBP", "JPY", "CHF"];

    private readonly StubPreferences _preferences = new();
    private readonly Queue<(Action<AppPreferences> Mutate, TaskCompletionSource Done)> _writes = new();

    public ComparisonSessionTests()
    {
        _preferences.Current.ComparedFavorites = ["GBP"];
    }

    /// <summary>Point d'écriture retenu : chaque écriture attend <see cref="CompleteNext"/>.</summary>
    private Task HeldUpdate(Action<AppPreferences> mutate)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _writes.Enqueue((mutate, done));
        return done.Task;
    }

    private void CompleteNext()
    {
        var (mutate, done) = _writes.Dequeue();
        _preferences.ChangeExternally(mutate);
        done.SetResult();
    }

    [Fact]
    public async Task CompareWritten_DoesNotDropAPendingComparedChoice()
    {
        var session = new ComparisonSession(_preferences, HeldUpdate);

        var toggle = session.ToggleAsync(Favorites, "USD", "JPY");
        var compare = session.SetCompareAsync(true, Favorites, "USD");
        Assert.Equal(2, _writes.Count);

        // L'écriture de « compared » (première) reste en attente ; seule celle du mode Compare aboutit.
        var first = _writes.Dequeue();
        CompleteNext();
        Assert.True(await compare);

        Assert.True(session.IsCompareRequested);
        Assert.Equal(["GBP", "JPY"], session.Compared);
        Assert.Equal(["GBP"], _preferences.Current.ComparedFavorites);

        _preferences.ChangeExternally(first.Mutate);
        first.Done.SetResult();
        Assert.True(await toggle);
        Assert.Equal(["GBP", "JPY"], session.Compared);
    }

    [Fact]
    public async Task FailedWrite_KeepsTheChoiceUntilTheNextStoredChange()
    {
        _preferences.UpdateFailure = new IOException("disk full");
        var session = new ComparisonSession(_preferences, _preferences.UpdateAsync);

        Assert.True(await session.ToggleAsync(Favorites, "USD", "JPY"));
        Assert.Equal(["GBP", "JPY"], session.Compared);

        int changed = 0;
        session.Changed += (_, _) => changed++;
        _preferences.ChangeExternally(p => p.ComparedFavorites = ["CHF"]);

        Assert.Equal(["CHF"], session.Compared);
        Assert.Equal(1, changed);

        // Plus d'abonnement : un nouveau changement ne relève pas Changed.
        _preferences.ChangeExternally(p => p.ComparedFavorites = ["GBP"]);
        Assert.Equal(1, changed);
    }

    [Fact]
    public async Task FailedWrite_StoredChangeOffTheUiThread_DroppedOnTheUiThread()
    {
        _preferences.UpdateFailure = new IOException("locked");
        var dispatcher = new QueuedDispatcher { HasThreadAccess = false };
        var session = new ComparisonSession(_preferences, _preferences.UpdateAsync, dispatcher);

        Assert.True(await session.SetCompareAsync(true, Favorites, "USD"));
        Assert.True(session.IsCompareRequested);

        _preferences.ChangeExternally(_ => { });
        Assert.True(session.IsCompareRequested);
        Assert.Equal(1, dispatcher.Pending);

        dispatcher.RunAll();
        Assert.False(session.IsCompareRequested);
    }

    [Fact]
    public async Task FailedWrite_ThenSuccessfulChoice_NoLongerDropped()
    {
        var session = new ComparisonSession(_preferences, _preferences.UpdateAsync);
        _preferences.UpdateFailure = new IOException("locked");
        Assert.True(await session.ToggleAsync(Favorites, "USD", "JPY"));

        _preferences.UpdateFailure = null;
        Assert.True(await session.ToggleAsync(Favorites, "USD", "CHF"));

        Assert.Equal(["GBP", "JPY", "CHF"], session.Compared);
        Assert.Equal(["GBP", "JPY", "CHF"], _preferences.Current.ComparedFavorites);
    }
}
