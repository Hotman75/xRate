using xRate.Core.Currencies;
using xRate.Presentation.Palette.Favorites;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.FavoriteUndo;

/// <summary>Undo of a removed favorite: added back at the end, then moved to its former place.</summary>
public class FavoriteUndoPlannerTests
{
    private static FavoriteUndoPlan Plan(CurrencyCode[] before, CurrencyCode code, CurrencyCode[] current) =>
        FavoriteUndoPlanner.Plan(before, code, current);

    /// <summary>The list once the plan is applied as the editor does it (append, then move by the offset).</summary>
    private static CurrencyCode[] Apply(CurrencyCode[] current, CurrencyCode code, FavoriteUndoPlan plan)
    {
        var list = current.ToList();
        if (!plan.Add) return [.. list];
        list.Add(code);
        int from = list.Count - 1;
        list.RemoveAt(from);
        list.Insert(from + plan.MoveOffset, code);
        return [.. list];
    }

    [Fact]
    public void Head_BackFirst()
    {
        FavoriteUndoPlan plan = Plan([Usd, Gbp, Jpy], Usd, [Gbp, Jpy]);
        Assert.Equal(new FavoriteUndoPlan(true, -2, 0), plan);
        Assert.Equal([Usd, Gbp, Jpy], Apply([Gbp, Jpy], Usd, plan));
    }

    [Fact]
    public void Middle_BackAfterItsPredecessor()
    {
        FavoriteUndoPlan plan = Plan([Usd, Gbp, Jpy], Gbp, [Usd, Jpy]);
        Assert.Equal(new FavoriteUndoPlan(true, -1, 1), plan);
        Assert.Equal([Usd, Gbp, Jpy], Apply([Usd, Jpy], Gbp, plan));
    }

    [Fact]
    public void End_StaysLast_NoMove()
    {
        FavoriteUndoPlan plan = Plan([Usd, Gbp, Jpy], Jpy, [Usd, Gbp]);
        Assert.Equal(new FavoriteUndoPlan(true, 0, 2), plan);
    }

    [Fact]
    public void OnlyFavorite_BackAlone()
    {
        Assert.Equal(new FavoriteUndoPlan(true, 0, 0), Plan([Usd], Usd, []));
    }

    [Fact]
    public void Concurrent_PredecessorMoved_FollowsIt()
    {
        // GBP moved to the top meanwhile: JPY goes back right after it.
        FavoriteUndoPlan plan = Plan([Usd, Gbp, Jpy, Chf], Jpy, [Gbp, Usd, Chf]);
        Assert.Equal([Gbp, Jpy, Usd, Chf], Apply([Gbp, Usd, Chf], Jpy, plan));
    }

    [Fact]
    public void Concurrent_PredecessorRemoved_BeforeItsSuccessor()
    {
        // GBP removed and BTC added meanwhile: JPY goes back before CHF.
        FavoriteUndoPlan plan = Plan([Usd, Gbp, Jpy, Chf], Jpy, [Usd, Chf, Btc]);
        Assert.Equal([Usd, Jpy, Chf, Btc], Apply([Usd, Chf, Btc], Jpy, plan));
    }

    [Fact]
    public void Concurrent_BothNeighborsGone_FormerIndexClamped()
    {
        FavoriteUndoPlan plan = Plan([Usd, Gbp, Jpy, Chf], Jpy, [Usd]);
        Assert.Equal(new FavoriteUndoPlan(true, 0, 1), plan);

        FavoriteUndoPlan inside = Plan([Usd, Gbp, Jpy, Chf], Jpy, [Btc, Usd, Eur]);
        Assert.Equal(new FavoriteUndoPlan(true, -1, 2), inside);
    }

    [Fact]
    public void AlreadyBack_Nothing()
    {
        Assert.Equal(FavoriteUndoPlan.Nothing, Plan([Usd, Gbp], Gbp, [Usd, Gbp]));
        Assert.False(FavoriteUndoPlan.Nothing.Add);
    }

    [Fact]
    public void EmptyCode_Nothing()
    {
        Assert.Equal(FavoriteUndoPlan.Nothing, Plan([Usd], default, []));
    }

    [Fact]
    public void NotInTheFormerList_PlainAppend()
    {
        Assert.Equal(new FavoriteUndoPlan(true, 0, 1), Plan([Usd], Gbp, [Usd]));
    }
}
