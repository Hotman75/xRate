using xRate.Core.Settings;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>
/// Choix Compare (docs/v2/RETOURS-TESTS.md §1.2) : écritures optimistes (génération par champ, choix non enregistré
/// abandonné au changement suivant), temporaires en mémoire seulement, réconciliation à chaque changement de liste.
/// </summary>
public sealed class ComparisonSessionTests
{
    private static readonly CompareCandidate[] Displayed =
        [new("USD", false), new("GBP", false), new("JPY", false), new("CHF", false)];

    private readonly StubPreferences _preferences = new();
    private readonly Queue<(Action<AppPreferences> Mutate, TaskCompletionSource Done)> _writes = new();

    public ComparisonSessionTests()
    {
        _preferences.Current.CompareSelection = ["USD", "GBP"];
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
    public async Task CompareWritten_DoesNotDropAPendingSelectionChoice()
    {
        var session = new ComparisonSession(_preferences, HeldUpdate);

        var toggle = session.ToggleAsync(Displayed, "JPY");
        var compare = session.SetCompareAsync(true);
        Assert.Equal(2, _writes.Count);

        // L'écriture de la sélection (première) reste en attente ; seule celle du mode Compare aboutit.
        var first = _writes.Dequeue();
        CompleteNext();
        Assert.True(await compare);

        Assert.True(session.IsCompareRequested);
        Assert.Equal(["USD", "GBP", "JPY"], session.Selection);
        Assert.Equal(["USD", "GBP"], _preferences.Current.CompareSelection);

        _preferences.ChangeExternally(first.Mutate);
        first.Done.SetResult();
        Assert.True(await toggle);
        Assert.Equal(["USD", "GBP", "JPY"], session.Selection);
    }

    [Fact]
    public async Task SetCompare_DoesNotPrefill()
    {
        _preferences.Current.CompareSelection = null;
        var session = new ComparisonSession(_preferences, _preferences.UpdateAsync);

        Assert.True(await session.SetCompareAsync(true));

        Assert.True(_preferences.Current.IsChartCompare);
        Assert.Null(_preferences.Current.CompareSelection);
        Assert.Equal(["USD", "GBP", "JPY", "CHF"], session.Resolve(Displayed));
        Assert.False(await session.SetCompareAsync(true)); // unchanged
    }

    [Fact]
    public async Task FailedWrite_KeepsTheChoiceUntilTheNextStoredChange()
    {
        _preferences.UpdateFailure = new IOException("disk full");
        var session = new ComparisonSession(_preferences, _preferences.UpdateAsync);

        Assert.True(await session.ToggleAsync(Displayed, "JPY"));
        Assert.Equal(["USD", "GBP", "JPY"], session.Selection);

        int changed = 0;
        session.Changed += (_, _) => changed++;
        _preferences.ChangeExternally(p => p.CompareSelection = ["CHF"]);

        Assert.Equal(["CHF"], session.Selection);
        Assert.Equal(1, changed);

        // Plus d'abonnement : un nouveau changement ne relève pas Changed.
        _preferences.ChangeExternally(p => p.CompareSelection = ["GBP"]);
        Assert.Equal(1, changed);
    }

    [Fact]
    public async Task FailedWrite_StoredChangeOffTheUiThread_DroppedOnTheUiThread()
    {
        _preferences.UpdateFailure = new IOException("locked");
        var dispatcher = new QueuedDispatcher { HasThreadAccess = false };
        var session = new ComparisonSession(_preferences, _preferences.UpdateAsync, dispatcher);

        Assert.True(await session.SetCompareAsync(true));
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
        Assert.True(await session.ToggleAsync(Displayed, "JPY"));

        _preferences.UpdateFailure = null;
        Assert.True(await session.ToggleAsync(Displayed, "CHF"));

        Assert.Equal(["USD", "GBP", "JPY", "CHF"], session.Selection);
        Assert.Equal(["USD", "GBP", "JPY", "CHF"], _preferences.Current.CompareSelection);
    }

    [Fact]
    public async Task Toggle_RefusedForTheLastCurveAndAFifthOne()
    {
        var session = new ComparisonSession(_preferences, _preferences.UpdateAsync);
        _preferences.Current.CompareSelection = ["USD"];

        Assert.False(await session.ToggleAsync(Displayed, "USD"));

        _preferences.Current.CompareSelection = null;
        CompareCandidate[] five = [.. Displayed, new("CAD", false)];
        Assert.False(await session.ToggleAsync(five, "CAD"));
        Assert.Null(_preferences.Current.CompareSelection);
    }

    [Fact]
    public async Task ReadOnly_NoChoice()
    {
        var session = new ComparisonSession(_preferences, null);

        Assert.False(session.CanWrite);
        Assert.False(await session.SetCompareAsync(true));
        Assert.False(await session.ToggleAsync(Displayed, "JPY"));
    }

    [Fact]
    public async Task ToggleTemporary_StaysInMemory_NoWrite()
    {
        _preferences.Current.CompareSelection = null;
        int writes = 0;
        var session = new ComparisonSession(_preferences, mutate =>
        {
            writes++;
            return _preferences.UpdateAsync(mutate);
        });
        CompareCandidate[] displayed = [new("BRL", true), .. Displayed];
        int changed = 0;
        session.Changed += (_, _) => changed++;

        Assert.True(await session.ToggleAsync(displayed, "BRL"));

        Assert.Equal(0, writes);
        Assert.Equal(1, changed);
        Assert.Contains("BRL", session.TemporariesOff);
        Assert.Null(_preferences.Current.CompareSelection);
        Assert.Equal(["USD", "GBP", "JPY", "CHF"], session.Resolve(displayed));
    }

    [Fact]
    public async Task Reconcile_ActiveTemporaryBecomesFavorite_JoinsTheSelection()
    {
        var session = new ComparisonSession(_preferences, _preferences.UpdateAsync);
        CompareCandidate[] before = [new("BRL", true), new("USD", false), new("GBP", false)];
        CompareCandidate[] after = [new("USD", false), new("GBP", false), new("BRL", false)];
        session.Reconcile(before);
        Assert.Equal(["BRL", "USD", "GBP"], session.Resolve(before));

        session.Reconcile(after);
        await Task.Yield();

        Assert.Equal(["USD", "GBP", "BRL"], session.Selection);
        Assert.Equal(["USD", "GBP", "BRL"], _preferences.Current.CompareSelection);
        Assert.Equal(["USD", "GBP", "BRL"], session.Resolve(after));
    }

    [Fact]
    public async Task Reconcile_ClosedTemporary_LeavesTheTemporariesOff()
    {
        var session = new ComparisonSession(_preferences, _preferences.UpdateAsync);
        CompareCandidate[] before = [new("BRL", true), .. Displayed];
        session.Reconcile(before);
        Assert.True(await session.ToggleAsync(before, "BRL"));
        Assert.Contains("BRL", session.TemporariesOff);

        session.Reconcile(Displayed);

        Assert.Empty(session.TemporariesOff);
        Assert.Equal(["USD", "GBP"], _preferences.Current.CompareSelection);
    }

    [Fact]
    public void Reconcile_SwapWithChosenFavorite_OldSourceTakesItsPlace_WithoutWriting()
    {
        // EUR source; USD becomes the source and EUR takes its place in the favorites (FavoritesManager.SetSource).
        var session = new ComparisonSession(_preferences, _preferences.UpdateAsync);
        CompareCandidate[] after = [new("EUR", false), new("GBP", false), new("JPY", false), new("CHF", false)];
        session.Reconcile(Displayed);
        int changed = 0;
        session.Changed += (_, _) => changed++;

        session.Reconcile(after);

        // At once, before the stored values follow: the curve of EUR stays on.
        Assert.Equal(["EUR", "GBP"], session.Selection);
        Assert.Equal(["EUR", "GBP"], session.Resolve(after));
        Assert.Equal(1, changed);
        // Already written by the swap: not written again.
        Assert.Equal(0, _preferences.UpdateCount);
        Assert.Equal(["USD", "GBP"], _preferences.Current.CompareSelection);

        // The swap lands in the file: the stored value takes over.
        _preferences.ChangeExternally(p => p.CompareSelection = ["EUR", "GBP"]);
        Assert.Equal(["EUR", "GBP"], session.Selection);
        _preferences.ChangeExternally(p => p.CompareSelection = ["GBP"]);
        Assert.Equal(["GBP"], session.Selection);
    }

    [Fact]
    public void Reconcile_FavoriteRemoved_NotMistakenForASwap()
    {
        var session = new ComparisonSession(_preferences, _preferences.UpdateAsync);
        CompareCandidate[] after = [new("GBP", false), new("JPY", false), new("CHF", false)];
        session.Reconcile(Displayed);

        session.Reconcile(after);

        Assert.Equal(["USD", "GBP"], session.Selection);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public async Task Reconcile_UnexpectedWriteFailure_NoUnobservedTaskException()
    {
        const string message = "Reconcile write failure (unobserved test)";
        var unobserved = new List<Exception>();
        EventHandler<UnobservedTaskExceptionEventArgs> handler = (_, e) =>
        {
            if (e.Exception.InnerExceptions.Any(x => x.Message == message)) unobserved.Add(e.Exception);
        };
        TaskScheduler.UnobservedTaskException += handler;
        try
        {
            ReconcileWithFailingWrite(new InvalidOperationException(message));
            await Task.Yield();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.Empty(unobserved);
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= handler;
        }
    }

    /// <summary>Promotion reconciled with a write point that fails (separate method: nothing keeps the write task alive).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void ReconcileWithFailingWrite(Exception failure)
    {
        _preferences.UpdateFailure = failure;
        var session = new ComparisonSession(_preferences, _preferences.UpdateAsync);
        CompareCandidate[] before = [new("BRL", true), new("USD", false), new("GBP", false)];
        CompareCandidate[] after = [new("USD", false), new("GBP", false), new("BRL", false)];
        session.Reconcile(before);

        session.Reconcile(after);

        Assert.Equal(1, _preferences.UpdateCount);
        Assert.Equal(["USD", "GBP", "BRL"], session.Selection);
    }
}
