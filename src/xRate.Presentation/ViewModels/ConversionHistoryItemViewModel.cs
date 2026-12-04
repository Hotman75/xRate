using System.Globalization;
using xRate.Core.Conversions;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Conversions;
using xRate.Presentation.Formatting;
using xRate.Presentation.Palette;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// One entry of the « History » flyout (phase 7b §2.5): « 100 USD → 92.41 EUR » and
/// « Dec 1, 14:32 · rate 0.9241 · incl. 2.5% fee » (dated conversion: « · rate of Mar 1, 2024 »). Immutable.
/// </summary>
public sealed class ConversionHistoryItemViewModel
{
    /// <summary>Arrow between the amounts.</summary>
    public const string Arrow = " → ";

    /// <param name="record">Entry of the history.</param>
    /// <param name="texts">App texts (mentions).</param>
    /// <param name="culture">Culture of the numbers and dates.</param>
    /// <param name="zone">Time zone of the time shown (local).</param>
    public ConversionHistoryItemViewModel(ConversionRecord record, IAppTexts texts, CultureInfo culture, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(zone);
        Record = record;
        Title = TitleOf(record, culture);
        Details = DetailsOf(record, texts, culture, zone);
        ResultText = AmountFormatter.Format(record.Result, culture);
    }

    /// <summary>Entry shown.</summary>
    public ConversionRecord Record { get; }

    /// <summary>« 100 USD → 92.41 EUR »; mixed currencies: « 100 usd + 50 gbp → 150.00 EUR ».</summary>
    public string Title { get; }

    /// <summary>« Dec 1, 14:32 · rate 0.9241 · incl. 2.5% fee ».</summary>
    public string Details { get; }

    /// <summary>Result copied by « Copy result » (« 92.41 »).</summary>
    public string ResultText { get; }

    /// <summary>Mixed currencies ("100 usd + 50 gbp"): only the total in the target is known (From = To, rate 1).</summary>
    public static bool IsMixed(ConversionRecord record) =>
        string.Equals(record.From, record.To, StringComparison.OrdinalIgnoreCase);

    private static string TitleOf(ConversionRecord r, CultureInfo culture)
    {
        string left = IsMixed(r) ? r.Expression : $"{AmountFormatter.Format(r.Amount, culture)} {r.From}";
        return $"{left}{Arrow}{AmountFormatter.Format(r.Result, culture)} {r.To}";
    }

    private static string DetailsOf(ConversionRecord r, IAppTexts texts, CultureInfo culture, TimeZoneInfo zone)
    {
        DateTime local = TimeZoneInfo.ConvertTime(r.AtUtc, zone).DateTime;
        string when = $"{ConversionDateFormatter.ShortDate(DateOnly.FromDateTime(local), culture)}, {local.ToString(culture.DateTimeFormat.ShortTimePattern, culture)}";
        var parts = new List<string>(4) { when };
        if (!IsMixed(r)) parts.Add(texts.HistoryRate(AmountFormatter.FormatRate(r.Rate, culture)));
        if (r.FeePercent is { } fee && fee != 0) parts.Add(texts.IncludingFee(PaletteAdjustments.FormatPercent(fee, culture)));
        if (r.AsOf is { } asOf) parts.Add(texts.RateOf(ConversionDateFormatter.LongDate(asOf, culture)));
        return string.Join(ConversionTexts.Separator, parts);
    }
}
