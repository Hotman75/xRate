using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Parsing;

namespace xRate.Core.Rates;

/// <summary>
/// Frozen, realistic rates and series for the demo mode (reproducible Store screenshots), consistent with
/// the mockups (docs/maquettes): 29/11/2026, 1 EUR = 1.0969 USD / 0.8350 GBP / 164.2496 JPY / 0.9300 CHF,
/// 7-day changes +0.4 % / -0.2 % / +0.6 % / -0.1 %, gold +1.8 %. Never touches the network.
/// Series are deterministic: the same request always returns the same points, daily (3M, 1Y…) or monthly back to
/// <c>QueryDateParser.MinDate</c> (Max). No grouped request (<see cref="IMultiSeriesProvider"/>): the demo exercises the
/// one-request-per-pair fallback of <see cref="HistoryService"/>.
/// A <c>CurrencyService</c> built on it keeps its rates in memory only and never writes the cache file,
/// so the demo cannot overwrite the shared rates_all.json with frozen rates.
/// </summary>
public sealed class DemoRateProvider : IRateProvider
{
    /// <summary>Date of the frozen rates (Sunday 29 November 2026, as in the mockups).</summary>
    public static readonly DateOnly RatesDate = new(2026, 11, 29);

    /// <summary>Fixed "now" of the demo: 14:32 in Paris (footer "synced 2 min ago").</summary>
    public static readonly DateTime NowUtc = new(2026, 11, 29, 13, 32, 0, DateTimeKind.Utc);

    /// <summary>When the frozen rates were "fetched": 14:30 in Paris.</summary>
    public static readonly DateTime FetchedAtUtc = new(2026, 11, 29, 13, 30, 0, DateTimeKind.Utc);

    /// <summary>Clock frozen at <see cref="NowUtc"/>, to pass to the services in demo mode.</summary>
    public static TimeProvider Clock { get; } = new FixedTimeProvider(new DateTimeOffset(NowUtc));

    /// <summary>
    /// Days back after which the generated trend and drift stop (5 years and a margin): the 3M, 1Y and 5Y series are
    /// unchanged, the monthly series back to 1999 (Max) stay plausible.
    /// </summary>
    internal const int LongHorizonDays = 5 * 366 + 7;

    // 1 EUR = Rate × code; Change7d in percent over the 7 days ending on RatesDate.
    private static readonly DemoCurrency[] Table =
    [
        new("EUR", "Euro", CurrencyKind.Fiat, "€", 1.0, 0.0),
        new("USD", "US dollar", CurrencyKind.Fiat, "$", 1.0969, 0.4),
        new("GBP", "British pound", CurrencyKind.Fiat, "£", 0.8350, -0.2),
        new("JPY", "Japanese yen", CurrencyKind.Fiat, "¥", 164.2496, 0.6),
        new("CHF", "Swiss franc", CurrencyKind.Fiat, "CHF", 0.9300, -0.1),
        new("CAD", "Canadian dollar", CurrencyKind.Fiat, "$", 1.5112, 0.3),
        new("AUD", "Australian dollar", CurrencyKind.Fiat, "$", 1.6650, -0.4),
        new("NZD", "New Zealand dollar", CurrencyKind.Fiat, "$", 1.8320, -0.3),
        new("CNY", "Chinese yuan", CurrencyKind.Fiat, "¥", 7.8810, 0.2),
        new("HKD", "Hong Kong dollar", CurrencyKind.Fiat, "$", 8.5420, 0.4),
        new("SGD", "Singapore dollar", CurrencyKind.Fiat, "$", 1.4560, 0.1),
        new("KRW", "South Korean won", CurrencyKind.Fiat, "₩", 1525.0, 0.5),
        new("INR", "Indian rupee", CurrencyKind.Fiat, "₹", 92.40, 0.3),
        new("BRL", "Brazilian real", CurrencyKind.Fiat, "R$", 6.1450, -0.7),
        new("MXN", "Mexican peso", CurrencyKind.Fiat, "$", 20.85, -0.5),
        new("ZAR", "South African rand", CurrencyKind.Fiat, "R", 19.95, 0.6),
        new("SEK", "Swedish krona", CurrencyKind.Fiat, "kr", 11.42, -0.2),
        new("NOK", "Norwegian krone", CurrencyKind.Fiat, "kr", 11.68, 0.1),
        new("DKK", "Danish krone", CurrencyKind.Fiat, "kr", 7.4595, 0.0),
        new("PLN", "Polish zloty", CurrencyKind.Fiat, "zł", 4.2650, -0.1),
        new("CZK", "Czech koruna", CurrencyKind.Fiat, "Kč", 25.12, 0.2),
        new("HUF", "Hungarian forint", CurrencyKind.Fiat, "Ft", 402.5, 0.4),
        new("TRY", "Turkish lira", CurrencyKind.Fiat, "₺", 37.85, 0.9),
        new("MAD", "Moroccan dirham", CurrencyKind.Fiat, null, 10.85, 0.1),
        new("XAU", "Gold", CurrencyKind.Metal, null, 0.00038568, 1.8),
        new("XAG", "Silver", CurrencyKind.Metal, null, 0.03280, 2.4),
        new("BTC", "Bitcoin", CurrencyKind.Crypto, "₿", 0.00001124, -3.1),
        new("ETH", "Ethereum", CurrencyKind.Crypto, null, 0.0003120, -2.2),
    ];

    private static readonly Dictionary<string, DemoCurrency> ByCode =
        Table.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);

    /// <param name="name">Source name shown in the footer (the real source by default, for realistic screenshots).</param>
    public DemoRateProvider(string name = RateSourceNames.Frankfurter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    public string Name { get; }

    public Task<RateSnapshot?> GetLatestAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode>? quotes, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!ByCode.TryGetValue(@base.Value, out var b)) return Task.FromResult<RateSnapshot?>(null);

        IEnumerable<string> codes = quotes is null ? Table.Select(c => c.Code) : quotes.Select(q => q.Value);
        var rates = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in codes)
        {
            if (string.Equals(code, b.Code, StringComparison.OrdinalIgnoreCase)) continue;
            if (ByCode.TryGetValue(code, out var q)) rates[q.Code] = q.Rate / b.Rate;
        }

        return Task.FromResult<RateSnapshot?>(new RateSnapshot(b.CurrencyCode, rates, RatesDate, FetchedAtUtc, Name));
    }

    public Task<RateSeries?> GetSeriesAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!ByCode.TryGetValue(@base.Value, out var b) || !ByCode.TryGetValue(quote.Value, out var q) || b == q)
            return Task.FromResult<RateSeries?>(null);

        if (to > RatesDate) to = RatesDate;
        if (from < QueryDateParser.MinDate) from = QueryDateParser.MinDate; // first rates of the sources (Max range)
        if (from > to) return Task.FromResult<RateSeries?>(null);

        var points = new List<RatePoint>();
        foreach (var date in Dates(from, to, grouping))
            points.Add(new RatePoint(date, q.EurRateOn(date) / b.EurRateOn(date)));

        return Task.FromResult<RateSeries?>(new RateSeries(b.CurrencyCode, q.CurrencyCode, points, IsStale: false));
    }

    public Task<IReadOnlyList<CurrencyInfo>?> GetCurrenciesAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<CurrencyInfo> list = [.. Table.Select(c => new CurrencyInfo(c.CurrencyCode, c.Name, c.Kind, c.Symbol))];
        return Task.FromResult<IReadOnlyList<CurrencyInfo>?>(list);
    }

    /// <summary>Bucket start dates, plus <paramref name="to"/> so the last point is the frozen rate.</summary>
    private static IEnumerable<DateOnly> Dates(DateOnly from, DateOnly to, SeriesGrouping grouping)
    {
        DateOnly date = from;
        while (date < to)
        {
            yield return date;
            date = grouping switch
            {
                SeriesGrouping.Week => date.AddDays(7),
                SeriesGrouping.Month => date.AddMonths(1),
                _ => date.AddDays(1)
            };
        }
        yield return to;
    }

    private sealed record DemoCurrency(string Code, string Name, CurrencyKind Kind, string? Symbol, double Rate, double Change7d)
    {
        public CurrencyCode CurrencyCode { get; } = CurrencyCode.Parse(Code);

        // Stable seed (string.GetHashCode is randomized per process).
        private int Seed => Code.Aggregate(17, (h, c) => unchecked(h * 31 + c));

        /// <summary>
        /// 1 EUR in this currency on <paramref name="date"/>. Exactly <see cref="Rate"/> on <see cref="RatesDate"/>
        /// and Rate / (1 + Change7d %) seven days before, so the 7-day change of EUR pairs matches the table.
        /// </summary>
        public double EurRateOn(DateOnly date)
        {
            if (Code == "EUR") return 1.0;

            int k = RatesDate.DayNumber - date.DayNumber; // days back
            double weekStart = Rate / (1 + Change7d / 100);
            double slope = (weekStart - Rate) / 7;        // per day back
            int seed = Seed;
            double s1 = (seed & 1) == 0 ? 1 : -1;
            double s2 = (seed & 2) == 0 ? 1 : -1;
            double vol = Kind == CurrencyKind.Crypto ? 0.012 : Kind == CurrencyKind.Metal ? 0.004 : 0.0012;

            // Linear over the week, then a damped continuation of the trend.
            // Beyond LongHorizonDays (Max range, phase 11) the trend and the drift stop: older dates keep the cycles
            // around the level reached, instead of drifting to the floor. Unchanged up to 5 years (screenshots).
            int kTrend = Math.Min(k, LongHorizonDays);
            double trend = k <= 7 ? Rate + slope * k : weekStart + slope * 0.2 * (kTrend - 7);

            // Wiggles that vanish at k = 0 and k = 7 (keep the 7-day change exact).
            double wiggle = Rate * vol * (0.55 * s1 * Math.Sin(Math.PI * k / 7) + 0.35 * s2 * Math.Sin(3 * Math.PI * k / 7));

            // Slow cycles and drift beyond the week (charts 1M / 1Y / 5Y).
            double far = 0;
            if (k > 7)
            {
                int d = k - 7;
                double phase = (seed & 0xFF) / 255.0 * 2 * Math.PI;
                far = Rate * vol * 4 * (Math.Sin(2 * Math.PI * d / 97 + phase) - Math.Sin(phase))
                    + Rate * vol * 10 * (Math.Sin(2 * Math.PI * d / 730 + phase) - Math.Sin(phase))
                    + Rate * (s1 * 0.02) * Math.Min(d, LongHorizonDays - 7) / 365;
            }

            return Math.Max(trend + wiggle + far, Rate * 0.05);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
