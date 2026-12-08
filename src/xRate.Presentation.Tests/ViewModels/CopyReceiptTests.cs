using System.Globalization;
using xRate.Presentation.Formatting;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>"Copy receipt" of a favorite row (row menu), in the language's format, with "Copied".</summary>
public class CopyReceiptTests
{
    private static readonly CultureInfo FrenchCulture = CultureInfo.GetCultureInfo("fr-FR");

    private static MainViewModelFixture French() => new(
        Default(selected: "USD") with
        {
            Quotes = [Quote("USD", 1371.13, 1.0969), Quote("JPY", null, null)],
        },
        "fr-FR");

    [Fact]
    public void RowCopyReceipt_CopiesTheEquationAndTheRate()
    {
        using var f = French();

        f.Row("USD").CopyReceiptCommand.Execute(null);

        string text = Assert.IsType<string>(f.Clipboard.LastText);
        Assert.Contains($"{AmountFormatter.Format(100, FrenchCulture)} EUR = {AmountFormatter.Format(1371.13, FrenchCulture)} USD", text);
        Assert.Contains("1 EUR = 1,0969 USD", text);
        Assert.True(f.Vm.CopyFeedback.IsVisible);
        Assert.Equal("Copied", f.Vm.CopyFeedback.Message);
    }

    [Fact]
    public void RowCopyReceipt_UnknownAmount_NothingCopied()
    {
        using var f = French();

        f.Row("JPY").CopyReceiptCommand.Execute(null);

        Assert.Empty(f.Clipboard.Texts);
        Assert.False(f.Vm.CopyFeedback.IsVisible);
    }
}
