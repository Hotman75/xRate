using System.Globalization;
using xRate.Core.Settings;
using xRate.Presentation.Formatting;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

/// <summary>
/// Palette copies with a forced decimal separator (<see cref="PaletteContext.CopyCulture"/>): "Copy result", "Copy with
/// code" and "Copy rate" follow it; titles, subtitles and raw copies keep the display culture.
/// </summary>
public class PaletteCopyCultureTests
{
    private const double UsdPerEur = 1.0968;

    private static PaletteContext Context(CultureInfo culture, CopyDecimalSeparator separator) =>
        PaletteFixtures.Context(culture) with { CopyCulture = CopyCulture.Resolve(culture, separator) };

    [Fact]
    public void Default_CopyCultureIsTheDisplayCulture()
    {
        Assert.Same(Fr, PaletteFixtures.Context(Fr).CopyCulture);
    }

    [Fact]
    public void Home_Comma_RateCopy_DisplayUnchanged()
    {
        PaletteRow rate = ConversionRowComposer.Home(Context(En, CopyDecimalSeparator.Comma), UsdPerEur)[1];

        Assert.Equal("1 EUR = 1.0968 USD", rate.Title);
        Assert.Equal("1,0968", rate.Primary.Text);
        Assert.Equal("1.0968", rate.More.Single(a => a.Name == "Copy raw value").Text);
    }

    [Fact]
    public void Result_Period_InFrench_CopiesWithPeriod_DisplayInFrench()
    {
        PaletteContext context = Context(Fr, CopyDecimalSeparator.Period);
        PaletteIntent intent = PaletteInterpreter.Interpret("100 usd jpy", context);
        PaletteComputation computation = PaletteCalculator.Compute(intent, context, Rates);
        IReadOnlyList<PaletteRow> rows = ConversionRowComposer.Result(intent, computation, context, Favorites("USD"));
        double value = 100 * 165.20 / UsdPerEur;

        PaletteRow result = rows[0];
        Assert.Equal(PaletteFormat.Money(value, Jpy, Fr), result.Title);
        Assert.Equal(value.ToString("F2", CultureInfo.InvariantCulture), result.Primary.Text);
        Assert.Equal($"{value.ToString("F2", CultureInfo.InvariantCulture)} JPY", result.More.Single(a => a.Name == "Copy with code").Text);
        Assert.Contains(",", result.Subtitle, StringComparison.Ordinal);
        Assert.DoesNotContain(",", result.More.Single(a => a.Name == "Copy Rate").Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Favorites_Comma_ResultCopies()
    {
        PaletteContext context = Context(En, CopyDecimalSeparator.Comma);
        IReadOnlyList<PaletteRow> rows = FavoritesRowComposer.Build(
            PaletteInterpreter.Interpret("250", context), Favorites("USD"), context, Rates);

        Assert.Equal("250,00", rows[0].Primary.Text);
        Assert.Equal("250.00 EUR", rows[0].Title);
        Assert.Equal((250 * UsdPerEur).ToString("F2", Fr), rows[1].Primary.Text);
        Assert.Equal("1 EUR = 1.0968 USD", rows[1].Subtitle.Split(" · ")[1]);
    }
}
