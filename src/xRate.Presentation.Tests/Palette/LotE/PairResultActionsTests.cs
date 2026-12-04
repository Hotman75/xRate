using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>Lot E (E2, E4) : Historique et Inverser la paire sur un résultat à une paire.</summary>
public class PairResultActionsTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static (IReadOnlyList<PaletteRow> Before, IReadOnlyList<PaletteRow> After) Build(string query)
    {
        PaletteContext context = Context();
        PaletteIntent intent = PaletteInterpreter.Interpret(query, context, Today);
        PaletteComputation computation = PaletteCalculator.Compute(intent, context, Rates);
        IReadOnlyList<PaletteRow> rows = ConversionRowComposer.Result(intent, computation, context, Favorites("USD"));
        return (rows, PairResultActions.Apply(rows, intent, computation, context));
    }

    [Fact]
    public void Apply_SinglePair_AppendsHistoryAndSwap()
    {
        var (before, after) = Build("100 usd to eur");
        PaletteRow result = after[0];

        Assert.Equal(before[0].More, result.More.Take(before[0].More.Count));
        PaletteAction swap = result.More[^1];
        Assert.Equal(PaletteActionKind.ReplaceQuery, swap.Kind);
        Assert.Equal("Swap currencies", swap.Name);
        Assert.Equal("100 EUR to USD", swap.Text);
        PaletteAction history = result.More[^2];
        Assert.Equal(PaletteActionKind.OpenHistory, history.Kind);
        Assert.Equal((Usd, Eur), (history.Base!.Value, history.Quote!.Value));
    }

    [Fact]
    public void Apply_MultiTerm_Unchanged()
    {
        var (before, after) = Build("100 usd + 50 gbp to eur");
        Assert.Same(before, after);
    }

    [Theory]
    [InlineData(100.5, null, "100.5 EUR to USD")]
    [InlineData(1234567.25, null, "1234567.25 EUR to USD")]
    [InlineData(250, "2024-03-01", "250 EUR to USD on 2024-03-01")]
    public void SwappedQuery_Format(double amount, string? asOf, string expected)
    {
        DateOnly? date = asOf is null ? null : DateOnly.Parse(asOf, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expected, PairResultActions.SwappedQuery(amount, Usd, Eur, date));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    [InlineData("de-DE")]
    public void SwappedQuery_ReadBackByInterpreter(string culture)
    {
        PaletteContext context = Context(System.Globalization.CultureInfo.GetCultureInfo(culture));
        string text = PairResultActions.SwappedQuery(1234.5, Usd, Eur, new DateOnly(2024, 3, 1));
        PaletteIntent intent = PaletteInterpreter.Interpret(text, context, Today);

        Assert.Equal(PaletteIntentKind.Convert, intent.Kind);
        Assert.Equal(Usd, intent.Query?.Target);
        Assert.Equal(new DateOnly(2024, 3, 1), intent.Query?.AsOf);
        Assert.Equal(Eur, Assert.Single(intent.Query!.Terms).Currency);
        Assert.Equal(1234.5, intent.Query.Terms[0].Amount);
    }
}
