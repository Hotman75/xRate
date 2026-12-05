using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Palette.Favorites;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.FavoriteUndo;

/// <summary>Optimistic "Remove from favorites": when the "Undo" toast may be shown at once, when a correction follows.</summary>
public class OptimisticFavoriteRemovalTests
{
    [Fact]
    public void CanPredict_FavoriteOfAnEditableList_True() =>
        Assert.True(OptimisticFavoriteRemoval.CanPredict(Favorites("USD", "GBP"), Usd));

    [Fact]
    public void CanPredict_NotAFavorite_False() =>
        Assert.False(OptimisticFavoriteRemoval.CanPredict(Favorites("GBP"), Usd));

    [Fact]
    public void CanPredict_NotEditable_False() =>
        Assert.False(OptimisticFavoriteRemoval.CanPredict(Unavailable("USD"), Usd));

    [Fact]
    public void CanPredict_EmptyCode_False() =>
        Assert.False(OptimisticFavoriteRemoval.CanPredict(Favorites("USD"), default(CurrencyCode)));

    [Fact]
    public void CanPredict_NoState_False() =>
        Assert.False(OptimisticFavoriteRemoval.CanPredict(null, Usd));

    [Theory]
    [InlineData(SharedFavoriteEditResult.Removed, false)]
    [InlineData(SharedFavoriteEditResult.NotPresent, false)]
    [InlineData(SharedFavoriteEditResult.Unavailable, true)]
    [InlineData(SharedFavoriteEditResult.InvalidCode, true)]
    public void NeedsCorrection_OnlyWhenTheToastWasWrong(SharedFavoriteEditResult outcome, bool expected) =>
        Assert.Equal(expected, OptimisticFavoriteRemoval.NeedsCorrection(outcome));
}
