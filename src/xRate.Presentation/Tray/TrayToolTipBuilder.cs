using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Models;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Conversions;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Tray;

/// <summary>
/// Tooltip of the tray icon (phase 7b §2.8): "xRate", up to <see cref="MaxRateLines"/> lines "1 EUR = 1.0842 USD"
/// (rates of the board, fee included), then "Rates from Dec 1" / "Offline · rates from Nov 30" / "Rates of Mar 1, 2024".
/// At most <see cref="MaxLength"/> characters (Win32 limit): rate lines are dropped from the last one when longer. Pure.
/// </summary>
public static class TrayToolTipBuilder
{
    /// <summary>Longest tooltip (NOTIFYICONDATA.szTip, 128 with the terminating null).</summary>
    public const int MaxLength = 127;

    /// <summary>Rate lines at most.</summary>
    public const int MaxRateLines = 3;

    /// <summary>Line separator.</summary>
    public const string NewLine = "\n";

    /// <summary>
    /// Joins <paramref name="title"/>, the first <see cref="MaxRateLines"/> <paramref name="rateLines"/> and
    /// <paramref name="statusLine"/>; drops rate lines (last first), then the status line, then cuts the title
    /// until the text fits in <see cref="MaxLength"/>.
    /// </summary>
    public static string Build(string title, IReadOnlyList<string> rateLines, string? statusLine)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(rateLines);

        var rates = rateLines.Where(l => !string.IsNullOrEmpty(l)).Take(MaxRateLines).ToList();
        string? status = string.IsNullOrEmpty(statusLine) ? null : statusLine;
        while (true)
        {
            string text = Join(title, rates, status);
            if (text.Length <= MaxLength) return text;
            if (rates.Count > 0) rates.RemoveAt(rates.Count - 1);
            else if (status is not null) status = null;
            else return title[..MaxLength];
        }
    }

    /// <summary>Tooltip of the board <paramref name="state"/> and of the rates service sync state.</summary>
    public static string Build(BoardState state, SyncStatus status, DateOnly? ratesDate, IAppTexts texts, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(culture);

        var lines = new List<string>(MaxRateLines);
        foreach (var quote in state.Quotes)
        {
            if (lines.Count == MaxRateLines) break;
            if (quote.Rate is not { } rate || !double.IsFinite(rate) || quote.Currency.Code == state.Source) continue;
            lines.Add(RateLine(state.Source, rate, quote.Currency.Code, culture));
        }

        string? statusLine = state.Context.AsOf is { } asOf
            ? texts.RatesOf(ConversionDateFormatter.LongDate(asOf, culture))
            : StatusLine(status, ratesDate, texts, culture);
        return Build(texts.TrayToolTip, lines, statusLine);
    }

    /// <summary>"1 EUR = 1.0842 USD".</summary>
    public static string RateLine(CurrencyCode source, double rate, CurrencyCode quote, CultureInfo culture) =>
        $"1 {source.Value} = {AmountFormatter.FormatRate(rate, culture)} {quote.Value}";

    /// <summary>"Rates from Dec 1", "Offline · rates from Nov 30"; null without rates date.</summary>
    public static string? StatusLine(SyncStatus status, DateOnly? ratesDate, IAppTexts texts, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(texts);
        if (ratesDate is not { } date) return null;
        string dateText = ConversionDateFormatter.ShortDate(date, culture);
        return status == SyncStatus.Offline ? texts.TrayOfflineRatesFrom(dateText) : texts.Sync.RatesFrom(dateText);
    }

    private static string Join(string title, List<string> rates, string? status)
    {
        var parts = new List<string>(rates.Count + 2) { title };
        parts.AddRange(rates);
        if (status is not null) parts.Add(status);
        return string.Join(NewLine, parts);
    }
}
