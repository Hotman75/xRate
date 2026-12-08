using System.Globalization;
using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Palette.Dock;

/// <summary>One pair of the Dock band: stable id, "EUR/USD", "1.0834 ▲0.42 %" and the direction of the day change.</summary>
public sealed record DockTickerEntry(string Id, CurrencyCode From, CurrencyCode To, string Title, string Value, TrendDirection? Direction)
{
    /// <summary>Unit rate shown in <see cref="Value"/> (copies of the right-click menu); null when unknown.</summary>
    public double? Rate { get; init; }
}

/// <summary>
/// Texts of the Dock band (PowerToys 0.97+): one entry per favorite pair (source of the favorites / favorite), unit rate
/// and day change, no amount. Numbers are separated by figure spaces (U+2007, the width of a digit) so the ticker does
/// not jump when a value changes. Pure, no I/O.
/// </summary>
public static class DockTicker
{
    /// <summary>Figure space: same width as a digit in tabular fonts.</summary>
    public const char FigureSpace = ' ';

    /// <summary>At most this many favorites in the band (the Dock is narrow).</summary>
    public const int MaxEntries = 5;

    /// <summary>"EUR/USD".</summary>
    public static string Title(CurrencyCode from, CurrencyCode to) => $"{from.Value}/{to.Value}";

    /// <summary>
    /// "1.0834 ▲0.42 %" (Up), "1.0834 ▼0.42 %" (Down), "1.0834 0.00 %" (flat), "1.0834" without change,
    /// "—" without rate. Culture decimal separator, figure spaces between the parts.
    /// </summary>
    public static string Value(double? rate, Trend? change, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        string text = AmountFormatter.FormatRate(rate, culture);
        if (rate is null || change is not { } trend || !double.IsFinite(trend.ChangePercent)) return text;

        double percent = Math.Abs(Math.Round(trend.ChangePercent, 2, MidpointRounding.AwayFromZero));
        string arrow = percent == 0 ? string.Empty : trend.Direction switch
        {
            TrendDirection.Up => "▲",
            TrendDirection.Down => "▼",
            _ => string.Empty,
        };
        return $"{text}{FigureSpace}{arrow}{percent.ToString("0.00", culture)}{FigureSpace}%";
    }

    /// <summary>Day change of a series (last point against the point of the day before); null with fewer than 2 points.</summary>
    public static Trend? DayChange(RateSeries? series) =>
        series?.Points is { } points ? TrendCalculator.ComputeOverDays(points, 1) : null;

    /// <summary>Entry of the pair <paramref name="from"/>/<paramref name="to"/> (pinned pair or favorite).</summary>
    /// <param name="rate">Unit rate from the cache; null when unknown.</param>
    /// <param name="series">Recent series of the pair (day change); null when not loaded.</param>
    public static DockTickerEntry Entry(CurrencyCode from, CurrencyCode to, double? rate, RateSeries? series, CultureInfo culture)
    {
        Trend? change = DayChange(series);
        return new DockTickerEntry(
            DockPairIds.Of(from, to), from, to, Title(from, to), Value(rate, change, culture), rate is null ? null : change?.Direction)
        {
            Rate = rate,
        };
    }

    /// <summary>
    /// Entries of the favorites (source → favorite, at most <see cref="MaxEntries"/>, favorites order, the source itself
    /// skipped); empty when the favorites are unavailable.
    /// </summary>
    /// <param name="rate">Cached unit rate of a pair (codes); null when unknown.</param>
    /// <param name="series">Recent series per quote code (uppercase), from the source; null when not loaded.</param>
    public static IReadOnlyList<DockTickerEntry> Entries(
        PaletteFavoritesState favorites,
        PaletteRateLookup rate,
        IReadOnlyDictionary<string, RateSeries>? series,
        CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(favorites);
        ArgumentNullException.ThrowIfNull(rate);
        ArgumentNullException.ThrowIfNull(culture);
        if (!favorites.Available || favorites.Source.IsEmpty) return [];

        CurrencyCode source = favorites.Source;
        var entries = new List<DockTickerEntry>(MaxEntries);
        foreach (CurrencyCode quote in Quotes(favorites))
        {
            RateSeries? quoteSeries = series is not null && series.TryGetValue(quote.Value, out RateSeries? s) ? s : null;
            entries.Add(Entry(source, quote, rate(source.Value, quote.Value), quoteSeries, culture));
        }
        return entries;
    }

    /// <summary>Favorite codes shown in the band (distinct, not the source, at most <see cref="MaxEntries"/>).</summary>
    public static IReadOnlyList<CurrencyCode> Quotes(PaletteFavoritesState favorites)
    {
        ArgumentNullException.ThrowIfNull(favorites);
        return [.. favorites.Favorites.Where(c => !c.IsEmpty && c != favorites.Source).Distinct().Take(MaxEntries)];
    }
}
