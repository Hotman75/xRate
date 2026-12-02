using System.Globalization;
using xRate.Presentation.Text.Resources;

namespace xRate.Presentation.Tests.Text.Resources;

public class ResourceTextFormatterTests
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    private static ResourceTextFormatter Formatter(string tag, params (string Key, string Value)[] entries) =>
        new(new ReswStringSource(entries.ToDictionary(e => e.Key, e => e.Value), tag), () => Fr);

    [Fact]
    public void Get_MissingOrEmptyKey_GivesEnglish()
    {
        var f = Formatter("fr-FR", ("Empty", ""), ("Copied", "Copié"));

        Assert.Equal("Copied", f.Get("Missing", "Copied"));
        Assert.Equal("English", f.Get("Empty", "English"));
        Assert.Equal("Copié", f.Get("Copied", "Copied"));
    }

    [Fact]
    public void Format_FillsTemplateInOrder()
    {
        var f = Formatter("fr-FR", ("Pair", "{1} après {0}"));

        Assert.Equal("USD après EUR", f.Format("Pair", () => "English", "EUR", "USD"));
    }

    [Theory]
    [InlineData("Montant en {0")]
    [InlineData("Montant en {1}")]
    [InlineData("{x}")]
    public void Format_BrokenTemplate_GivesEnglish(string template)
    {
        var f = Formatter("fr-FR", ("AmountIn", template));

        Assert.Equal("Amount in USD", f.Format("AmountIn", () => "Amount in USD", "USD"));
    }

    [Fact]
    public void Format_MissingKey_CallsEnglishOnce()
    {
        int calls = 0;
        var f = Formatter("fr-FR");

        Assert.Equal("E", f.Format("Missing", () => { calls++; return "E"; }, "x"));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void Plural_FrenchZero_UsesOne()
    {
        var f = Formatter("fr-FR", ("N_One", "{0} favori"), ("N_Other", "{0} favoris"));

        Assert.Equal("0 favori", f.Plural("N", 0, () => "E"));
        Assert.Equal("1 favori", f.Plural("N", 1, () => "E"));
        Assert.Equal("2 favoris", f.Plural("N", 2, () => "E"));
    }

    [Fact]
    public void Plural_MissingVariant_GivesEnglish()
    {
        var f = Formatter("de-DE", ("N_One", "{0} Favorit"));

        Assert.Equal("5 favorites", f.Plural("N", 5, () => "5 favorites"));
    }

    [Fact]
    public void Count_UsesCulture()
    {
        var f = Formatter("fr-FR");

        Assert.Equal(12345.ToString(Fr), f.Count(12345));
        Assert.Same(Fr, f.Culture);
        Assert.Equal("fr-FR", f.LanguageTag);
    }

    [Fact]
    public void ThrowingSource_GivesEnglish()
    {
        var f = new ResourceTextFormatter(new ThrowingSource(), () => Fr);

        Assert.Equal("E", f.Get("Any", "E"));
        Assert.Equal("E", f.Format("Any", () => "E", "x"));
        Assert.Equal("E", f.Plural("Any", 2, () => "E"));
    }

    [Fact]
    public void NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new ResourceTextFormatter(null!, () => Fr));
        Assert.Throws<ArgumentNullException>(() => new ResourceTextFormatter(new ThrowingSource(), null!));
    }

    private sealed class ThrowingSource : IStringSource
    {
        public string LanguageTag => "fr-FR";

        public string? Find(string key) => throw new InvalidOperationException("resource map unavailable");
    }
}
