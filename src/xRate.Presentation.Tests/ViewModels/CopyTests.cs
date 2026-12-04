using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Copies (bouton, menu de ligne, Ctrl+C) au format de la langue, avec « Copied ».</summary>
public class CopyTests
{
    private static MainViewModelFixture French() => new(
        Default(selected: "USD") with
        {
            Quotes = [Quote("USD", 1371.13, 1.0969), Quote("IRR", 2142851.37, 42851.0274), Quote("JPY", null, null)],
        },
        "fr-FR");

    [Fact]
    public void RowCopyAmount_CultureFormat_ShowsAndAnnouncesCopied()
    {
        using var f = French();

        f.Row("USD").CopyAmountCommand.Execute(null);

        Assert.Equal("1371,13", f.Clipboard.LastText);
        Assert.True(f.Vm.CopyFeedback.IsVisible);
        Assert.Equal("Copied", f.Vm.CopyFeedback.Message);
        Assert.Equal(["Copied"], f.Announcer.Messages);
    }

    [Fact]
    public void RowCopyAmountWithCode_NoUselessDecimals()
    {
        using var f = French();

        f.Row("IRR").CopyAmountWithCodeCommand.Execute(null);

        Assert.Equal("2142851,37 IRR", f.Clipboard.LastText);
    }

    [Fact]
    public void RowCopyRate_FourDecimals()
    {
        using var f = French();

        f.Row("IRR").CopyRateCommand.Execute(null);

        Assert.Equal("42851,0274", f.Clipboard.LastText);
    }

    [Fact]
    public void RowCopy_UnknownAmount_NothingCopied()
    {
        using var f = French();

        f.Row("JPY").CopyAmountCommand.Execute(null);

        Assert.Empty(f.Clipboard.Texts);
        Assert.False(f.Vm.CopyFeedback.IsVisible);
        Assert.Empty(f.Announcer.Messages);
    }

    [Fact]
    public void CopiedConfirmation_HidesAfterDelay_RestartedByNewCopy()
    {
        using var f = French();
        var usd = f.Row("USD");
        string? raised = null;
        f.Vm.CopyFeedback.Copied += (_, text) => raised = text;

        usd.CopyAmountCommand.Execute(null);
        f.Clock.Advance(TimeSpan.FromSeconds(1.5));
        usd.CopyRateCommand.Execute(null);
        f.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(f.Vm.CopyFeedback.IsVisible);

        f.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.False(f.Vm.CopyFeedback.IsVisible);
        Assert.Equal("1,0969", raised);
    }

    [Fact]
    public void CopyShortcut_NotEditing_CopiesSelectedRowAmount()
    {
        using var f = French();

        Assert.True(f.Vm.CopyShortcut());

        Assert.Equal("1371,13", f.Clipboard.LastText);
        Assert.True(f.Vm.CopyFeedback.IsVisible);
    }

    [Fact]
    public void CopyShortcut_NoSelection_NothingCopied()
    {
        using var f = new MainViewModelFixture();

        Assert.False(f.Vm.CopyShortcut());
        Assert.Empty(f.Clipboard.Texts);
    }

    [Fact]
    public void CopyShortcut_Editing_CopiesFieldSelection()
    {
        using var f = French();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("12+30");

        Assert.True(f.Vm.CopyShortcut("30"));

        Assert.Equal("30", f.Clipboard.LastText);
        Assert.Equal(["Copied"], f.Announcer.Messages);
        Assert.True(usd.IsEditing);
    }

    [Fact]
    public void CopyShortcut_EditingWithoutSelection_CopiesWholeText()
    {
        using var f = French();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("12+30");

        f.Vm.CopyShortcut(null);

        Assert.Equal("12+30", f.Clipboard.LastText);
    }

    [Fact]
    public void RowCopyButton_Editing_CopiesCurrentValueNotText()
    {
        using var f = French();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("12+30");

        usd.CopyAmountCommand.Execute(null);

        Assert.Equal("1371,13", f.Clipboard.LastText);
        Assert.True(usd.IsEditing);
    }

    [Fact]
    public void SourceCopy_CopiesSourceAmount()
    {
        using var f = French();

        f.Vm.Source.CopyAmountCommand.Execute(null);
        Assert.Equal("100,00", f.Clipboard.LastText);

        f.Vm.Source.CopyAmountWithCodeCommand.Execute(null);
        Assert.Equal("100,00 EUR", f.Clipboard.LastText);
    }
}
