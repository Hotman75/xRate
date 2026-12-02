using System.Globalization;
using xRate.Core.Alerts;
using xRate.Core.Conversions;
using xRate.Core.Currencies;
using xRate.Core.Rates;

namespace xRate.Core.Hosting;

/// <summary>
/// Phase 9 (<c>--samples</c>, PHASE9.md §12.1): sample rate alerts and conversion history of the demo, deterministic,
/// built from the final <see cref="DemoProfile"/> (source and favorites) and the frozen rates of
/// <see cref="DemoRateProvider"/>. Kept in memory only (<see cref="DemoAlertStore"/>, in-memory conversion history):
/// no alerts.json, no conversions.json, no background task, no notification.
/// </summary>
public static class DemoSampleData
{
    /// <summary>Gap between the fixed "now" of the demo and the sample entries.</summary>
    private static readonly DateTimeOffset Now = new(DemoRateProvider.NowUtc);

    /// <summary>
    /// Up to 4 alerts on 1 source in the first favorites: an enabled "above" alert (rearmed), an enabled one-shot
    /// "below" alert, an alert triggered two days ago and a paused one. Thresholds near the frozen rates
    /// (4 significant digits), fixed ids.
    /// </summary>
    public static IReadOnlyList<RateAlert> CreateAlerts(DemoProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        string source = profile.SourceCurrency;
        var favorites = profile.Favorites;
        var alerts = new List<RateAlert>(4);

        if (favorites.Count > 0)
        {
            string quote = favorites[0];
            alerts.Add(new RateAlert(AlertId(1), source, quote, AlertDirection.Above,
                Round(DemoQuotes.Rate(source, quote) * 1.02), IsEnabled: true, Rearm: true,
                LastTriggeredUtc: null, LastSide: AlertDirection.Below));
        }
        if (favorites.Count > 1)
        {
            string quote = favorites[1];
            alerts.Add(new RateAlert(AlertId(2), source, quote, AlertDirection.Below,
                Round(DemoQuotes.Rate(source, quote) * 0.97), IsEnabled: true, Rearm: false,
                LastTriggeredUtc: null, LastSide: AlertDirection.Above));
        }
        if (favorites.Count > 2)
        {
            string quote = favorites[2];
            alerts.Add(new RateAlert(AlertId(3), source, quote, AlertDirection.Above,
                Round(DemoQuotes.Rate(source, quote) * 0.99), IsEnabled: true, Rearm: true,
                LastTriggeredUtc: DemoRateProvider.NowUtc.AddDays(-2).AddHours(-5), LastSide: AlertDirection.Above));
        }
        if (favorites.Count > 3)
        {
            string quote = favorites[3];
            alerts.Add(new RateAlert(AlertId(4), source, quote, AlertDirection.Below,
                Round(DemoQuotes.Rate(source, quote) * 0.95), IsEnabled: false, Rearm: true,
                LastTriggeredUtc: null, LastSide: AlertDirection.Above));
        }
        return alerts;
    }

    /// <summary>
    /// Six conversions of the last week, newest first, all priced by the demo provider: the board amount into the
    /// selected favorite, a Quick convert, a clipboard conversion back into the source, a conversion with a 2 % fee,
    /// a conversion at a past date (frozen series of the demo provider) and an older Quick convert.
    /// </summary>
    public static IReadOnlyList<ConversionRecord> CreateConversions(DemoProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        string source = profile.SourceCurrency;
        var favorites = profile.Favorites;
        string first = favorites[0];
        string second = favorites.Count > 1 ? favorites[1] : first;
        string last = favorites[^1];
        double amount = profile.Amount;

        var list = new List<ConversionRecord>(6)
        {
            Convert(Now.AddMinutes(-25), profile.AmountText, source, profile.SelectedFavorite, amount,
                ConversionOrigin.Board),
            Convert(Now.AddHours(-3), Nice(amount * 0.2, amount), source, second, ConversionOrigin.QuickConvert),
            Convert(Now.AddDays(-1).AddHours(-2), Nice(amount * DemoQuotes.Rate(source, first) * 0.4, amount),
                first, source, ConversionOrigin.Clipboard),
        };

        double feeAmount = Nice(amount * 2, amount);
        double feeRate = DemoQuotes.Rate(source, first) * (1 - SampleFeePercent / 100);
        list.Add(new ConversionRecord(Now.AddDays(-2).AddHours(-1), FormatAmount(feeAmount), source, first,
            feeAmount, feeAmount * feeRate, feeRate, null, SampleFeePercent, ConversionOrigin.Board));

        DateOnly asOf = DemoRateProvider.RatesDate.AddMonths(-6);
        double datedAmount = Nice(amount * 0.8, amount);
        double datedRate = RateOn(source, second, asOf);
        list.Add(new ConversionRecord(Now.AddDays(-4).AddHours(-6), FormatAmount(datedAmount), source, second,
            datedAmount, datedAmount * datedRate, datedRate, asOf, null, ConversionOrigin.Board));

        list.Add(Convert(Now.AddDays(-6).AddHours(-3), Nice(amount * 0.5, amount), source, last, ConversionOrigin.QuickConvert));
        return list;
    }

    /// <summary>Fee of the sample conversion with fee, in percent.</summary>
    internal const double SampleFeePercent = 2;

    /// <summary>
    /// In-memory conversion history holding <see cref="CreateConversions"/> (newest first). Nothing is ever written.
    /// </summary>
    internal static IConversionHistory CreateConversionHistory(DemoProfile profile)
    {
        var history = new InMemoryConversionHistory();
        var records = CreateConversions(profile);
        // Added oldest first: AddAsync puts each entry on top. Synchronous (in-memory store).
        for (int i = records.Count - 1; i >= 0; i--) history.AddAsync(records[i]).GetAwaiter().GetResult();
        return history;
    }

    private static ConversionRecord Convert(DateTimeOffset at, double amount, string from, string to, ConversionOrigin origin) =>
        Convert(at, origin == ConversionOrigin.Board ? FormatAmount(amount) : $"{FormatAmount(amount)} {from}", from, to, amount, origin);

    private static ConversionRecord Convert(DateTimeOffset at, string expression, string from, string to, double amount, ConversionOrigin origin)
    {
        double rate = DemoQuotes.Rate(from, to);
        return new ConversionRecord(at, expression, from, to, amount, amount * rate, rate, null, null, origin);
    }

    /// <summary>Rate of the frozen demo series on <paramref name="date"/> (same value as the chart and dated conversions).</summary>
    private static double RateOn(string @base, string quote, DateOnly date)
    {
        var series = new DemoRateProvider()
            .GetSeriesAsync(CurrencyCode.Parse(@base), CurrencyCode.Parse(quote), date, date, SeriesGrouping.Day, CancellationToken.None)
            .GetAwaiter().GetResult();
        return series is { Points.Count: > 0 } ? series.Points[^1].Rate : DemoQuotes.Rate(@base, quote);
    }

    /// <summary>
    /// Round whole amount (2 significant digits, at least 1); the profile amount rounded to a whole number (at least 1)
    /// when below 1. Always an integer: the expressions of entries 2 to 6 never hold a decimal separator, so they read
    /// the same in every culture, like entry 1 (<see cref="DemoProfile.AmountText"/>, in the user's culture).
    /// </summary>
    private static double Nice(double value, double fallback)
    {
        if (!double.IsFinite(value) || value < 1) return Math.Max(1, Math.Round(fallback));
        double magnitude = Math.Max(1, Math.Pow(10, Math.Floor(Math.Log10(value)) - 1));
        return Math.Max(1, Math.Round(value / magnitude) * magnitude);
    }

    /// <summary>Threshold with 4 significant digits.</summary>
    private static double Round(double value)
    {
        int digits = 3 - (int)Math.Floor(Math.Log10(value));
        return digits >= 0 ? Math.Round(value, Math.Min(digits, 15)) : Math.Round(value / Math.Pow(10, -digits)) * Math.Pow(10, -digits);
    }

    /// <summary>Whole amount of <see cref="Nice"/>: digits only, no separator, identical in every culture.</summary>
    private static string FormatAmount(double value) => value.ToString("0", CultureInfo.InvariantCulture);

    private static Guid AlertId(int index) => new($"9e5a0000-0000-4000-8000-{index:D12}");
}
