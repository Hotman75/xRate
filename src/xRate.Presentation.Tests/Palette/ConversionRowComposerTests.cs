using System.Globalization;
using xRate.Core.Parsing;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

public class ConversionRowComposerTests
{
    private const double UsdPerEur = 1.0968;

    private static IReadOnlyList<PaletteRow> Result(string query, CultureInfo? culture = null, PaletteFavoritesState? favorites = null)
    {
        PaletteContext context = Context(culture);
        PaletteIntent intent = PaletteInterpreter.Interpret(query, context);
        PaletteComputation computation = PaletteCalculator.Compute(intent, context, Rates);
        return ConversionRowComposer.Result(intent, computation, context, favorites ?? Favorites("USD", "GBP"));
    }

    // Home (N2).

    [Fact]
    public void Home_HintRateFavorites()
    {
        IReadOnlyList<PaletteRow> rows = ConversionRowComposer.Home(Context(), UsdPerEur);
        Assert.Equal([PaletteRowKind.Hint, PaletteRowKind.Rate, PaletteRowKind.Info], rows.Select(r => r.Kind));

        PaletteRow hint = rows[0];
        Assert.Equal("Enter Amount...", hint.Title);
        Assert.Equal(string.Empty, hint.Subtitle);
        Assert.Equal(PaletteActionKind.None, hint.Primary.Kind);
        Assert.Equal(V1Menu(withRefresh: false), Names(hint.More));

        PaletteRow rate = rows[1];
        Assert.Equal("1 EUR = 1.0968 USD", rate.Title);
        Assert.Equal("1 USD = 0.9117 EUR", rate.Subtitle);
        Assert.Equal(Eur, rate.Icon);
        Assert.Equal("Copy Rate", rate.Primary.Name);
        Assert.Equal("1.0968", rate.Primary.Text);
        Assert.True(rate.WithSyncInfo);

        PaletteRow favorites = rows[2];
        Assert.Equal("Favorites", favorites.Title);
        Assert.Equal(PaletteActionKind.OpenFavorites, favorites.Primary.Kind);
    }

    [Fact]
    public void Home_RateMenu_V1MenuFirstThenNewActions()
    {
        PaletteRow rate = ConversionRowComposer.Home(Context(), UsdPerEur)[1];
        Assert.Equal([.. V1Menu(withRefresh: true), "Copy raw value", "Open in xRate", "Favorites"], Names(rate.More));
        Assert.Equal(PaletteActionKind.OpenCatalog, rate.More[0].Kind); // Ctrl+Enter (v1)
        Assert.Equal(PaletteActionKind.RefreshRates, rate.More[3].Kind);
        Assert.Equal("1.0968", rate.More[4].Text);
        Assert.Equal(PaletteActionKind.OpenPair, rate.More[5].Kind);
        Assert.Equal(Eur, rate.More[5].Base);
        Assert.Equal(Usd, rate.More[5].Quote);
    }

    [Fact]
    public void Home_FrenchCulture_NumbersInTheCulture()
    {
        PaletteRow rate = ConversionRowComposer.Home(Context(Fr), UsdPerEur)[1];
        Assert.Equal("1 EUR = 1,0968 USD", rate.Title);
        Assert.Equal("1 USD = 0,9117 EUR", rate.Subtitle);
        Assert.Equal("1,0968", rate.Primary.Text);
        Assert.Equal("1.0968", rate.More[4].Text); // Copy raw value = v1 copy
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(double.NaN)]
    public void Home_RateUnknown_V1Placeholder(double? rate)
    {
        PaletteRow row = ConversionRowComposer.Home(Context(), rate)[1];
        Assert.Equal("1 EUR = ... USD", row.Title);
        Assert.Equal(PaletteActionKind.None, row.Primary.Kind);
        Assert.False(row.WithSyncInfo);
        Assert.Equal(V1Menu(withRefresh: true), Names(row.More));
    }

    // Pending (N4).

    [Fact]
    public void Pending_V1Title()
    {
        PaletteContext context = Context();
        PaletteRow row = Assert.Single(ConversionRowComposer.Pending(PaletteInterpreter.Interpret("100 usd eur", context), context));
        Assert.Equal("100 USD to EUR", row.Title);
        Assert.Equal(Eur, row.Icon);
        Assert.Equal(PaletteActionKind.None, row.Primary.Kind);
        Assert.Equal(V1Menu(withRefresh: false), Names(row.More));
    }

    [Theory]
    [InlineData("en-US", "10+5%", "10.5 EUR to USD")]
    [InlineData("fr-FR", "10+5%", "10,5 EUR to USD")]
    [InlineData("en-US", "1000000000000 usd eur", "1000000000000 USD to EUR")]
    [InlineData("en-US", "100 usd + 50 eur in gbp", "100 USD + 50 EUR to GBP")]
    [InlineData("en-US", "100 usd - 50 eur in gbp", "100 USD - 50 EUR to GBP")]
    public void Pending_Titles(string culture, string query, string expected)
    {
        PaletteContext context = Context(CultureInfo.GetCultureInfo(culture));
        Assert.Equal(expected, ConversionRowComposer.Pending(PaletteInterpreter.Interpret(query, context), context)[0].Title);
    }

    [Fact]
    public void Pending_ErrorIntent_ErrorRow()
    {
        PaletteContext context = Context();
        PaletteRow row = Assert.Single(ConversionRowComposer.Pending(PaletteInterpreter.Interpret("10/0", context), context));
        Assert.Equal(PaletteRowKind.Error, row.Kind);
    }

    // Result (N3, N5, N8).

    [Fact]
    public void Result_SinglePair_ResultThenRate()
    {
        IReadOnlyList<PaletteRow> rows = Result("100 usd eur");
        Assert.Equal([PaletteRowKind.Result, PaletteRowKind.Rate], rows.Select(r => r.Kind));

        PaletteRow result = rows[0];
        Assert.Equal("91.17 EUR", result.Title);
        Assert.Equal("100.00 USD = 91.17 EUR", result.Subtitle);
        Assert.Equal(Eur, result.Icon);
        Assert.Equal("Copy Result", result.Primary.Name);
        Assert.Equal("91.17", result.Primary.Text);
        Assert.False(result.WithSyncInfo);

        PaletteRow rate = rows[1];
        Assert.Equal("1 USD = 0.9117 EUR", rate.Title);
        Assert.Equal("1 EUR = 1.0968 USD", rate.Subtitle);
        Assert.Equal(Usd, rate.Icon);
        Assert.Equal("Copy Rate", rate.Primary.Name);
        Assert.Equal("0.9117", rate.Primary.Text);
        Assert.True(rate.WithSyncInfo);
    }

    [Fact]
    public void Result_French_Section2Example()
    {
        IReadOnlyList<PaletteRow> rows = Result("100 usd eur", Fr);
        Assert.Equal("91,17 EUR", rows[0].Title);
        Assert.Equal("100,00 USD = 91,17 EUR", rows[0].Subtitle);
        Assert.Equal("91,17", rows[0].Primary.Text);
        Assert.Equal("1 USD = 0,9117 EUR", rows[1].Title);
    }

    [Fact]
    public void Result_LargeAmount_GroupedForDisplay_NotForCopy()
    {
        PaletteRow result = Result("1000000000000 usd eur")[0];
        Assert.Equal("911,743,253,099.93 EUR", result.Title);
        Assert.Equal("911743253099.93", result.Primary.Text);
    }

    [Fact]
    public void Result_Menu_V1MenuFirstThenNewActions()
    {
        PaletteRow result = Result("100 usd jpy", Fr)[0];
        double value = 100 * 165.20 / UsdPerEur;
        Assert.Equal(
            [.. V1Menu(withRefresh: true), "Copy with code", "Copy raw value", "Open in xRate", "Add to favorites", "Favorites"],
            Names(result.More));
        Assert.Equal(PaletteActionKind.OpenCatalog, result.More[0].Kind); // Ctrl+Enter (v1)
        Assert.Equal($"{value.ToString("F2", Fr)} JPY", result.More[4].Text);
        Assert.Equal(value.ToString("F2", CultureInfo.InvariantCulture), result.More[5].Text);
        Assert.Equal((Usd, Jpy), (result.More[6].Base!.Value, result.More[6].Quote!.Value));
        Assert.Equal(PaletteActionKind.AddFavorite, result.More[7].Kind);
        Assert.Equal(Jpy, result.More[7].Base);
        Assert.Equal(PaletteActionKind.OpenFavorites, result.More[8].Kind);
        Assert.Equal(
            [PaletteActionKind.OpenCatalog, PaletteActionKind.OpenSettings, PaletteActionKind.LaunchApp, PaletteActionKind.RefreshRates],
            result.More.Take(4).Select(a => a.Kind));
    }

    [Fact]
    public void Result_TargetAlreadyFavorite_Remove()
    {
        PaletteRow result = Result("100 eur gbp")[0];
        PaletteAction toggle = result.More.Single(a => a.Kind is PaletteActionKind.AddFavorite or PaletteActionKind.RemoveFavorite);
        Assert.Equal(PaletteActionKind.RemoveFavorite, toggle.Kind);
        Assert.Equal("Remove from favorites", toggle.Name);
        Assert.Equal(Gbp, toggle.Base);
    }

    [Fact]
    public void Result_FavoritesUnavailable_NoToggle()
    {
        PaletteRow result = Result("100 usd eur", favorites: Unavailable())[0];
        Assert.DoesNotContain(result.More, a => a.Kind is PaletteActionKind.AddFavorite or PaletteActionKind.RemoveFavorite);
        Assert.Contains(result.More, a => a.Kind == PaletteActionKind.OpenFavorites);
    }

    [Fact]
    public void Result_TargetIsFavoritesSource_NoToggle()
    {
        PaletteRow result = Result("100 usd eur", favorites: Favorites())[0]; // source = EUR
        Assert.DoesNotContain(result.More, a => a.Kind is PaletteActionKind.AddFavorite or PaletteActionKind.RemoveFavorite);
    }

    [Fact]
    public void Result_SameCurrency_NoOpenNoSyncInfo()
    {
        IReadOnlyList<PaletteRow> rows = Result("100 usd");
        Assert.Equal("100.00 USD", rows[0].Title);
        Assert.Equal("100.00 USD = 100.00 USD", rows[0].Subtitle);
        Assert.Equal("1 USD = 1.0000 USD", rows[1].Title);
        Assert.Equal("1 USD = 1.0000 USD", rows[1].Subtitle);
        Assert.False(rows[1].WithSyncInfo);
        Assert.All(rows, r => Assert.DoesNotContain(r.More, a => a.Kind == PaletteActionKind.OpenPair));
    }

    [Fact]
    public void Result_SmallRate_SignificantDigits()
    {
        IReadOnlyList<PaletteRow> rows = Result("1 btc");
        Assert.Equal("60,151.37 USD", rows[0].Title);
        Assert.Equal("1 BTC = 60,151.3656 USD", rows[1].Title);
        Assert.Equal("1 USD = 0.00001662 BTC", rows[1].Subtitle);
        Assert.Equal("60151.3656", rows[1].Primary.Text);
    }

    [Fact]
    public void Result_Mixed_TotalThenTerms_NoRateRow()
    {
        IReadOnlyList<PaletteRow> rows = Result("100 usd + 50 eur in gbp");
        Assert.Equal([PaletteRowKind.Result, PaletteRowKind.Term, PaletteRowKind.Term], rows.Select(r => r.Kind));
        Assert.DoesNotContain(rows, r => r.Kind == PaletteRowKind.Rate);

        double usdPart = 100 * 0.8541 / UsdPerEur, eurPart = 50 * 0.8541;
        PaletteRow total = rows[0];
        Assert.Equal($"{(usdPart + eurPart).ToString("N2", En)} GBP", total.Title);
        Assert.Equal("Total", total.Subtitle);
        Assert.True(total.WithSyncInfo);
        Assert.DoesNotContain(total.More, a => a.Kind == PaletteActionKind.OpenPair);
        Assert.Contains(total.More, a => a.Kind == PaletteActionKind.RemoveFavorite && a.Base == Gbp);

        Assert.Equal($"100.00 USD = {usdPart.ToString("N2", En)} GBP", rows[1].Subtitle);
        Assert.Equal(Usd, rows[1].Icon);
        Assert.Equal($"50.00 EUR = {eurPart.ToString("N2", En)} GBP", rows[2].Subtitle);
        Assert.Contains(rows[1].More, a => a.Kind == PaletteActionKind.OpenPair && a.Base == Usd && a.Quote == Gbp);
        Assert.All(rows, r => Assert.Equal(V1Menu(withRefresh: true), Names(r.More).Take(4)));
    }

    [Fact]
    public void Result_MissingRate_ErrorRowWithRefresh()
    {
        PaletteContext context = Context();
        PaletteIntent intent = PaletteInterpreter.Interpret("100 usd eur", context);
        PaletteComputation computation = PaletteCalculator.Compute(intent, context, NoRates);
        PaletteRow row = Assert.Single(ConversionRowComposer.Result(intent, computation, context, Favorites()));
        Assert.Equal(PaletteRowKind.Error, row.Kind);
        Assert.Equal("No rate available for USD", row.Title);
        Assert.Equal(V1Menu(withRefresh: true), Names(row.More));
    }

    [Fact]
    public void Result_ErrorIntent_ErrorRow()
    {
        PaletteContext context = Context();
        PaletteIntent intent = PaletteInterpreter.Interpret("100 xyz", context);
        PaletteComputation computation = PaletteCalculator.Compute(intent, context, Rates);
        Assert.Equal("Unknown currency “xyz”", Assert.Single(ConversionRowComposer.Result(intent, computation, context, Favorites())).Title);
    }

    // Error (N6).

    [Theory]
    [InlineData(PaletteErrorKind.AmountTooHigh, null, "Amount too high")]
    [InlineData(PaletteErrorKind.AmountError, null, "Amount Error")]
    [InlineData(PaletteErrorKind.UnknownCurrency, "xyz", "Unknown currency “xyz”")]
    [InlineData(PaletteErrorKind.AmbiguousCurrency, "pesos", "“pesos” is ambiguous — use a currency code")]
    [InlineData(PaletteErrorKind.DivisionByZero, null, "Can't divide by zero")]
    [InlineData(PaletteErrorKind.MissingTarget, null, "Add a target currency (e.g. to eur)")]
    [InlineData(PaletteErrorKind.MissingRate, "BTC", "No rate available for BTC")]
    public void Error_TitlePerKind(PaletteErrorKind error, string? detail, string expected)
    {
        PaletteRow row = Assert.Single(ConversionRowComposer.Error(error, detail, Context()));
        Assert.Equal(PaletteRowKind.Error, row.Kind);
        Assert.Equal(expected, row.Title);
        Assert.Equal(PaletteActionKind.None, row.Primary.Kind);
    }

    [Fact]
    public void Error_V1Menu_WithoutRefresh() =>
        Assert.Equal(V1Menu(withRefresh: false), Names(ConversionRowComposer.Error(PaletteErrorKind.AmountTooHigh, null, Context())[0].More));

    [Fact]
    public void Result_StatusNotSuccess_MapsToError()
    {
        PaletteContext context = Context();
        PaletteIntent intent = PaletteInterpreter.Interpret("100", context);
        var computation = new PaletteComputation(QueryEvaluationStatus.NotFinite, null, Usd, [], null);
        Assert.Equal("Amount too high", ConversionRowComposer.Result(intent, computation, context, Favorites())[0].Title);
    }
}
