using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>
/// <c>xrate://</c> links opened by the palette in the app, beyond the pair link of
/// <see cref="Launch.ActivationParser.ToProtocolUri"/>. Pure.
/// </summary>
public static class PaletteDeepLinks
{
    /// <summary>Target of the "Create alert" link.</summary>
    public const string AlertTarget = "alert";

    /// <summary>
    /// <c>xrate://alert?from=EUR&amp;to=USD&amp;rate=1.08</c>: the app opens its alert form on the pair, the threshold
    /// prefilled with <paramref name="rate"/> (invariant culture, 6 significant digits, never an exponent). Null when a
    /// code is empty, both are the same, or the rate is not a positive finite number. A rate too small to survive the
    /// rounding (rounded to 0) is left out: the app then prefills the current rate.
    /// </summary>
    public static Uri? Alert(CurrencyCode from, CurrencyCode to, double rate)
    {
        if (from.IsEmpty || to.IsEmpty || from == to || !double.IsFinite(rate) || rate <= 0) return null;
        string pair = $"xrate://{AlertTarget}?from={from.Value}&to={to.Value}";
        double rounded = Rounded(rate);
        return new Uri(rounded > 0 ? $"{pair}&rate={Format(rounded)}" : pair);
    }

    /// <summary>"1.08345", "161.234", "0.0000123457": 6 significant digits, plain decimal notation.</summary>
    internal static string Threshold(double rate) => Format(Rounded(rate));

    private static double Rounded(double rate)
    {
        int magnitude = (int)Math.Floor(Math.Log10(rate));
        int decimals = Math.Clamp(5 - magnitude, 0, 15);
        return Math.Round(rate, decimals, MidpointRounding.AwayFromZero);
    }

    private static string Format(double rounded) => rounded.ToString("0.###############", CultureInfo.InvariantCulture);
}
