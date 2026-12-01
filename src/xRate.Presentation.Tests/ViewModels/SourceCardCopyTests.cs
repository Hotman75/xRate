using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>
/// "…" menu of the source card: Copy converted and Copy rate of the target favorite (selected, otherwise the first;
/// same rule as the chart and the default pair), in the culture's format.
/// </summary>
public class SourceCardCopyTests
{
    private static MainViewModelFixture French(string? selected) => new(
        Default(selected) with
        {
            Quotes = [Quote("USD", 1371.13, 1.0969), Quote("IRR", 2142851.37, 42851.0274), Quote("JPY", null, null)],
        },
        "fr-FR");

    [Fact]
    public void Selection_ExposesQuoteAndLabel()
    {
        using var f = French("USD");
        var source = f.Vm.Source;

        Assert.True(source.HasSelectedQuote);
        Assert.Equal(Code("USD"), source.SelectedCode);
        Assert.Equal(1371.13, source.ConvertedAmount);
        Assert.Equal(1.0969, source.SelectedRate);
        Assert.Equal("Copy amount in USD", source.CopyConvertedText);
        Assert.True(source.CopyConvertedCommand.CanExecute(null));
        Assert.True(source.CopyRateCommand.CanExecute(null));
    }

    [Fact]
    public void CopyConverted_CopiesSelectedAmount_ShowsCopied()
    {
        using var f = French("USD");

        f.Vm.Source.CopyConvertedCommand.Execute(null);

        Assert.Equal("1371,13", f.Clipboard.LastText);
        Assert.True(f.Vm.CopyFeedback.IsVisible);
        Assert.Equal(["Copied"], f.Announcer.Messages);
    }

    [Fact]
    public void CopyRate_CopiesSelectedRate()
    {
        using var f = French("IRR");

        f.Vm.Source.CopyRateCommand.Execute(null);

        Assert.Equal("42851,0274", f.Clipboard.LastText);
    }

    [Fact]
    public void SelectionChange_FollowsNewSelectedFavorite()
    {
        using var f = French("USD");

        f.Board.Publish(f.Board.State with { Selected = Code("IRR") });
        f.Vm.Source.CopyConvertedCommand.Execute(null);

        Assert.Equal("2142851,37", f.Clipboard.LastText);
        Assert.Equal("Copy amount in IRR", f.Vm.Source.CopyConvertedText);
    }

    [Fact]
    public void NoSelection_FollowsFirstFavorite_LikeDefaultPair()
    {
        using var f = French(selected: null);
        var source = f.Vm.Source;

        source.CopyConvertedCommand.Execute(null);

        Assert.True(source.HasSelectedQuote);
        Assert.Equal(Code("USD"), source.SelectedCode);
        Assert.Equal("Copy amount in USD", source.CopyConvertedText);
        Assert.Equal("1371,13", f.Clipboard.LastText);
        Assert.Equal(DefaultPairViewModel.PairOf(f.Board.State)?.To, source.SelectedCode);
    }

    [Fact]
    public void NoFavorite_ItemsHidden_CommandsDisabled()
    {
        using var f = new MainViewModelFixture(Default() with { Quotes = [] }, "fr-FR");
        var source = f.Vm.Source;

        Assert.False(source.HasSelectedQuote);
        Assert.Equal(string.Empty, source.CopyConvertedText);
        Assert.False(source.CopyConvertedCommand.CanExecute(null));
        Assert.False(source.CopyRateCommand.CanExecute(null));
    }

    [Fact]
    public void TargetIsSource_NoTarget()
    {
        using var f = new MainViewModelFixture(Default("EUR") with { Quotes = [Quote("EUR", 100, 1)] }, "fr-FR");

        Assert.False(f.Vm.Source.HasSelectedQuote);
        Assert.False(f.Vm.Source.CopyRateCommand.CanExecute(null));
    }

    [Fact]
    public void QuoteBecomesKnown_CommandsEnabled_RaisesCanExecuteChanged()
    {
        using var f = French("JPY");
        int raised = 0;
        f.Vm.Source.CopyRateCommand.CanExecuteChanged += (_, _) => raised++;

        f.Board.Publish(f.Board.State with { Quotes = [Quote("JPY", 23000, 160.5)] });

        Assert.True(raised > 0);
        Assert.True(f.Vm.Source.CopyRateCommand.CanExecute(null));
        Assert.True(f.Vm.Source.CopyConvertedCommand.CanExecute(null));
    }

    [Fact]
    public void UnknownQuote_CommandsDisabled_NothingCopied()
    {
        using var f = French("JPY");

        Assert.False(f.Vm.Source.CopyConvertedCommand.CanExecute(null));
        Assert.False(f.Vm.Source.CopyRateCommand.CanExecute(null));

        f.Vm.Source.CopyConvertedCommand.Execute(null);
        f.Vm.Source.CopyRateCommand.Execute(null);

        Assert.True(f.Vm.Source.HasSelectedQuote);
        Assert.Empty(f.Clipboard.Texts);
        Assert.False(f.Vm.CopyFeedback.IsVisible);
    }
}
