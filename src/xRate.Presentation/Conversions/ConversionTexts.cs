using System.Globalization;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Formatting;
using xRate.Presentation.Palette;

namespace xRate.Presentation.Conversions;

/// <summary>
/// Texts of a <see cref="ConversionOutcome"/> for the app (notification, quick convert, history): result
/// "92.41 EUR", equation "100 USD = 92.41 EUR", rate line "Rate 0.9241 · Dec 1", mentions (fee, custom rate, date),
/// error text. Pure.
/// </summary>
public static class ConversionTexts
{
    /// <summary>Separator of the mentions ("Rate 0.9241 · Dec 1 · incl. 2.5% fee").</summary>
    public const string Separator = " · ";

    /// <summary>"92.41 EUR"; empty without result.</summary>
    public static string Result(ConversionOutcome outcome, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        return outcome is { Total: { } total, Target: { } target } ? Money(total, target.Value, culture) : string.Empty;
    }

    /// <summary>"100 USD = 92.41 EUR", "100 USD + 50 GBP = 151.20 EUR"; empty without result.</summary>
    public static string Equation(ConversionOutcome outcome, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (!outcome.IsSuccess || outcome.Lines.Count == 0) return string.Empty;
        var terms = new System.Text.StringBuilder();
        for (int i = 0; i < outcome.Lines.Count; i++)
        {
            PaletteLine line = outcome.Lines[i];
            if (i > 0) terms.Append(line.Amount < 0 ? " - " : " + ");
            double shown = i > 0 ? Math.Abs(line.Amount) : line.Amount;
            terms.Append(Money(shown, line.Currency.Value, culture));
        }
        return $"{terms} = {Result(outcome, culture)}";
    }

    /// <summary>
    /// "Rate 0.9241 · Dec 1" (rate of the single source currency, date of the rates); without known date, the
    /// rate alone; empty for mixed currencies.
    /// </summary>
    public static string RateLine(ConversionOutcome outcome, IAppTexts texts, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(texts);
        if (outcome.Rate is not { } rate) return string.Empty;
        string rateText = AmountFormatter.FormatRate(rate, culture);
        if (outcome.DisplayDate is not { } date) return rateText;
        // A dated conversion shows the year ("Mar 1, 2024"); current rates the short date ("Dec 1").
        string dateText = outcome.AsOf is null ? ConversionDateFormatter.ShortDate(date, culture) : ConversionDateFormatter.LongDate(date, culture);
        return texts.RateOnDate(rateText, dateText);
    }

    /// <summary>Mentions of the outcome: "custom rate", "incl. 2.5% fee", "Rate of Mar 1, 2024" (dated).</summary>
    public static IReadOnlyList<string> Mentions(ConversionOutcome outcome, IAppTexts texts, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(texts);
        var mentions = new List<string>(3);
        if (outcome.UsesCustomRate) mentions.Add(texts.CustomRateTag);
        if (outcome.FeePercent is { } fee) mentions.Add(texts.IncludingFee(PaletteAdjustments.FormatPercent(fee, culture)));
        if (outcome.AsOf is { } asOf) mentions.Add(texts.RateOf(ConversionDateFormatter.LongDate(outcome.EffectiveDate ?? asOf, culture)));
        return mentions;
    }

    /// <summary>Rate line followed by the mentions, joined by <see cref="Separator"/>.</summary>
    public static string Details(ConversionOutcome outcome, IAppTexts texts, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        var parts = new List<string>(4);
        string rate = RateLine(outcome, texts, culture);
        if (rate.Length > 0) parts.Add(rate);
        IReadOnlyList<string> mentions = Mentions(outcome, texts, culture);
        // The rate line already carries the date of a dated conversion (last mention).
        int count = outcome.AsOf is not null && rate.Length > 0 ? mentions.Count - 1 : mentions.Count;
        for (int i = 0; i < count; i++) parts.Add(mentions[i]);
        return string.Join(Separator, parts);
    }

    /// <summary>Error text of a failed outcome (app texts); null on success or when empty.</summary>
    public static string? Error(ConversionOutcome outcome, IAppTexts texts, CultureInfo culture, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(texts);
        if (outcome.Error is not { } error) return null;
        string code = outcome.ErrorDetail ?? string.Empty;
        return error switch
        {
            PaletteErrorKind.AmountTooHigh => texts.AmountTooHigh,
            PaletteErrorKind.DivisionByZero => texts.DivisionByZero,
            PaletteErrorKind.InvalidDate => texts.InvalidDate,
            PaletteErrorKind.DateInFuture => texts.DateInFuture,
            PaletteErrorKind.DateTooOld => texts.NoRatesBefore,
            PaletteErrorKind.MissingDatedRate => texts.NoRateForOn(code, ConversionDateFormatter.LongDate(outcome.AsOf ?? today, culture)),
            // No dedicated app text for a missing current rate: "No rate for BTC on Dec 2, 2026".
            PaletteErrorKind.MissingRate => texts.NoRateForOn(code, ConversionDateFormatter.LongDate(today, culture)),
            _ => texts.InvalidExpression, // unreadable, unknown or ambiguous word, missing target
        };
    }

    private static string Money(double value, string code, CultureInfo culture) => $"{AmountFormatter.Format(value, culture)} {code}";
}
