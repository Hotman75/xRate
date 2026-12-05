using xRate.Core.Widgets;

namespace xRate.Core.Tests.Widgets;

/// <summary>"Swap" / "Next" applied to the current state of a widget, not to the state frozen in a button.</summary>
public class WidgetStateTrackerTests
{
    private const string Id = "widget-1";

    [Fact]
    public void FirstAction_StartsFromTheHostState()
    {
        var tracker = new WidgetStateTracker();

        var state = tracker.Apply(Id, WidgetActionKind.Next, () => new WidgetViewState(2, true));

        Assert.Equal(new WidgetViewState(3, true), state);
        Assert.Equal(state, tracker.Latest(Id));
    }

    [Fact]
    public void TwoQuickNextTaps_MoveTwoFavorites()
    {
        var tracker = new WidgetStateTracker();
        // Both taps come from the same (stale) card: the host state is still the old one.
        Func<WidgetViewState> host = () => WidgetViewState.Default;

        tracker.Apply(Id, WidgetActionKind.Next, host);
        var second = tracker.Apply(Id, WidgetActionKind.Next, host);

        Assert.Equal(new WidgetViewState(2, false), second);
    }

    [Fact]
    public void TwoQuickSwapTaps_ComeBack()
    {
        var tracker = new WidgetStateTracker();
        Func<WidgetViewState> host = () => WidgetViewState.Default;

        Assert.True(tracker.Apply(Id, WidgetActionKind.Swap, host).Inverted);
        Assert.Equal(WidgetViewState.Default, tracker.Apply(Id, WidgetActionKind.Swap, host));
    }

    [Fact]
    public void HostState_ReadOnlyOnce()
    {
        var tracker = new WidgetStateTracker();
        int reads = 0;

        tracker.Apply(Id, WidgetActionKind.Swap, () => { reads++; return WidgetViewState.Default; });
        tracker.Apply(Id, WidgetActionKind.Next, () => { reads++; return WidgetViewState.Default; });

        Assert.Equal(1, reads);
    }

    [Fact]
    public void Widgets_AreIndependent_AndForgotten()
    {
        var tracker = new WidgetStateTracker();
        tracker.Apply(Id, WidgetActionKind.Swap, () => WidgetViewState.Default);

        Assert.Null(tracker.Latest("widget-2"));

        tracker.Forget(Id);

        Assert.Null(tracker.Latest(Id));
        Assert.Equal(new WidgetViewState(1, false), tracker.Apply(Id, WidgetActionKind.Next, () => WidgetViewState.Default));
    }

    [Fact]
    public void ParallelTaps_NoneLost()
    {
        var tracker = new WidgetStateTracker();

        Parallel.For(0, 50, _ => tracker.Apply(Id, WidgetActionKind.Next, () => WidgetViewState.Default));

        Assert.Equal(50, tracker.Latest(Id)!.Value.PairIndex);
    }
}
