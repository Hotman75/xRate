using xRate.Core.Text;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Text;

public class EnglishAppTextsTests
{
    private readonly EnglishAppTexts _texts = EnglishAppTexts.Instance;

    [Fact]
    public void Texts_MatchSpecification()
    {
        Assert.Equal("Copied", _texts.Copied);
        Assert.Equal("Amount in USD", _texts.AmountIn("USD"));
        Assert.Equal("100 USD equals 91.17 EUR", _texts.AmountEquals("100", "USD", "91.17", "EUR"));
        Assert.Equal("Edit amount", _texts.EditAmount);
        Assert.Equal("Copy amount", _texts.CopyAmount);
        Assert.Equal("Copy amount and code", _texts.CopyAmountWithCode);
        Assert.Equal("Copy rate", _texts.CopyRate);
        Assert.Equal("Invalid amount", _texts.InvalidAmount);
    }

    [Fact]
    public void Sync_IsCoreEnglishTexts() => Assert.Same(EnglishSyncTexts.Instance, _texts.Sync);
}
