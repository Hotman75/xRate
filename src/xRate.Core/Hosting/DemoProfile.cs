using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Parsing;
using xRate.Core.Settings;

namespace xRate.Core.Hosting;

/// <summary>
/// Phase 9 (frozen contract, PHASE9.md §12.1): demo profile of the Store screenshots, given by the demo options
/// <c>--source</c>, <c>--amount</c>, <c>--favorites</c>, <c>--selected</c>, <c>--range</c>, <c>--samples</c> and (phase 11) <c>--compare</c>.
/// Only built by <see cref="Create"/> (or <see cref="Default"/>): every value is already validated and priced by
/// <see cref="Rates.DemoRateProvider"/>; an invalid or missing value falls back to the seed
/// (<see cref="DemoPreferencesSeed"/>) for that option only.
/// </summary>
public sealed record DemoProfile
{
    private DemoProfile(
        string sourceCurrency,
        double amount,
        string amountText,
        IReadOnlyList<string> favorites,
        string selectedFavorite,
        HistoryRange chartRange,
        bool includeSamples,
        IReadOnlyList<string> comparedFavorites)
    {
        SourceCurrency = sourceCurrency;
        Amount = amount;
        AmountText = amountText;
        Favorites = favorites;
        SelectedFavorite = selectedFavorite;
        ChartRange = chartRange;
        IncludeSamples = includeSamples;
        ComparedFavorites = comparedFavorites;
    }

    /// <summary>Profile without any option: exactly the seed (EUR 1250, USD/GBP/JPY/CHF/XAU, USD selected, Month).</summary>
    public static DemoProfile Default { get; } = Create();

    /// <summary>Source currency (upper case, priced by the demo provider).</summary>
    public string SourceCurrency { get; private init; }

    /// <summary>Smallest accepted <c>--amount</c> (a smaller value is ignored like an invalid one).</summary>
    public const double MinAmount = 0.01;

    /// <summary>Amount of the source card (at least <see cref="MinAmount"/>, at most <see cref="AmountLimits.MaxAbsoluteAmount"/>).</summary>
    public double Amount { get; private init; }

    /// <summary>
    /// Text of <see cref="Amount"/> for the source card: invariant digits, '.' as the decimal point, no grouping
    /// ("1250", "12.5"). The app may replace it by the same amount formatted in the user's culture
    /// (<see cref="WithAmountText"/>).
    /// </summary>
    public string AmountText { get; private init; }

    /// <summary>Favorites in display order: 1 to <see cref="AppPreferences.MaxFavorites"/> distinct codes, never the source.</summary>
    public IReadOnlyList<string> Favorites { get; private init; }

    /// <summary>Selected favorite (always one of <see cref="Favorites"/>).</summary>
    public string SelectedFavorite { get; private init; }

    /// <summary>Range of the history chart.</summary>
    public HistoryRange ChartRange { get; private init; }

    /// <summary><c>--samples</c>: sample rate alerts and conversion history, in memory (<see cref="DemoSampleData"/>).</summary>
    public bool IncludeSamples { get; private init; }

    /// <summary>
    /// Phase 11, <c>--compare</c>: favorites compared with the selected one (codes of <see cref="Favorites"/>, never the
    /// selected one, at most <see cref="ComparisonSelection.MaxSeries"/> - 1). Empty: the chart is not in Compare mode.
    /// The demo seed turns them into <see cref="AppPreferences.CompareSelection"/> = [selected, compared...]
    /// (<see cref="DemoPreferencesSeed"/>): the curves are those currencies, in list order.
    /// </summary>
    public IReadOnlyList<string> ComparedFavorites { get; private init; }

    /// <summary>Phase 11: the chart starts in Compare mode (<see cref="ComparedFavorites"/> not empty).</summary>
    public bool IsChartCompare => ComparedFavorites.Count > 0;

    /// <summary>
    /// Resolves a profile from optional values (null = option absent). Each value is checked again here; an invalid
    /// one falls back to the seed for that option only. Dependencies: the favorites lose the final source, the
    /// selected favorite must be one of the final favorites (else USD when present, else the first favorite).
    /// </summary>
    public static DemoProfile Create(
        string? source = null,
        double? amount = null,
        IReadOnlyList<string>? favorites = null,
        string? selected = null,
        HistoryRange? range = null,
        bool includeSamples = false,
        IReadOnlyList<string>? compare = null)
    {
        string finalSource = TryParseSource(source, out var s) ? s : DemoPreferencesSeed.SourceCurrency;

        bool customAmount = amount is { } a && IsValidAmount(a);
        double finalAmount = customAmount ? amount!.Value : double.Parse(DemoPreferencesSeed.AmountText, CultureInfo.InvariantCulture);
        string amountText = customAmount ? FormatAmount(finalAmount) : DemoPreferencesSeed.AmountText;

        IReadOnlyList<string> finalFavorites =
            TryResolveFavorites(favorites, finalSource, out var custom) ? custom : SeedFavoritesWithout(finalSource);

        string finalSelected =
            TryParseQuotedCode(selected, out var sel) && Contains(finalFavorites, sel) ? sel
            : Contains(finalFavorites, DemoPreferencesSeed.SelectedFavorite) ? DemoPreferencesSeed.SelectedFavorite
            : finalFavorites[0];

        HistoryRange finalRange = range is { } r && Enum.IsDefined(r) ? r : HistoryRange.Month;

        IReadOnlyList<string> finalCompared = ResolveCompared(compare, finalFavorites, finalSelected);

        return new DemoProfile(
            finalSource, finalAmount, amountText, finalFavorites, finalSelected, finalRange, includeSamples, finalCompared);
    }

    /// <summary>
    /// Same profile with <see cref="AmountText"/> replaced by <paramref name="amountText"/>, which must be
    /// <see cref="Amount"/> written in another culture (the app formats it for the user). Every other value stays
    /// validated: this is the only way to change a resolved profile.
    /// </summary>
    public DemoProfile WithAmountText(string amountText)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(amountText);
        return this with { AmountText = amountText };
    }

    // ---------- Syntax of the options (shared with LaunchOptionsParser) ----------

    /// <summary><c>--source=</c>: one code, any case (<c>jpy</c> → <c>JPY</c>), priced by the demo provider.</summary>
    public static bool TryParseSource(string? text, out string code) => TryParseQuotedCode(text, out code);

    /// <summary><c>--selected=</c>: one code priced by the demo provider (membership checked by <see cref="Create"/>).</summary>
    public static bool TryParseSelected(string? text, out string code) => TryParseQuotedCode(text, out code);

    /// <summary>
    /// <c>--amount=</c>: ASCII digits with an optional decimal point and digits on both sides, invariant culture
    /// (<c>1250</c>, <c>100000</c>, <c>12.5</c>); no grouping, sign or expression; at least <see cref="MinAmount"/> and at most
    /// <see cref="AmountLimits.MaxAbsoluteAmount"/>.
    /// </summary>
    public static bool TryParseAmount(string? text, out double amount)
    {
        amount = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        string t = text.Trim();

        int dot = t.IndexOf('.');
        if (dot == 0 || dot == t.Length - 1) return false;
        for (int i = 0; i < t.Length; i++)
        {
            if (i == dot) continue;
            if (!char.IsAsciiDigit(t[i])) return false;
        }

        if (!double.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double value)
            || !IsValidAmount(value)) return false;
        amount = value;
        return true;
    }

    /// <summary>
    /// <c>--favorites=</c>: codes separated by commas, spaces tolerated; each one valid and priced (a single invalid
    /// code rejects the whole list), duplicates removed (first kept). At least one code. The source and the count
    /// limit are applied by <see cref="Create"/> (they depend on the final source).
    /// </summary>
    public static bool TryParseFavorites(string? text, out IReadOnlyList<string> codes)
    {
        codes = [];
        if (string.IsNullOrWhiteSpace(text)) return false;

        var list = new List<string>();
        foreach (var part in text.Split(','))
        {
            if (!TryParseQuotedCode(part, out var code)) return false;
            if (!list.Contains(code, StringComparer.Ordinal)) list.Add(code);
        }
        if (list.Count == 0) return false;
        codes = list;
        return true;
    }

    /// <summary>
    /// <c>--range=</c>: <c>week</c>, <c>month</c>, <c>3m</c>, <c>year</c>, <c>5y</c> or <c>max</c>, any case; nothing else.
    /// </summary>
    public static bool TryParseRange(string? text, out HistoryRange range)
    {
        switch (text?.Trim().ToLowerInvariant())
        {
            case "week": range = HistoryRange.Week; return true;
            case "month": range = HistoryRange.Month; return true;
            case "3m": range = HistoryRange.ThreeMonths; return true;
            case "year": range = HistoryRange.Year; return true;
            case "5y": range = HistoryRange.FiveYears; return true;
            case "max": range = HistoryRange.Max; return true;
            default: range = default; return false;
        }
    }

    /// <summary>
    /// Phase 11, <c>--compare=</c>: same syntax as <see cref="TryParseFavorites"/> (codes separated by commas, each one
    /// valid and priced, duplicates removed). Membership in the favorites, the selected favorite and the series limit are
    /// applied by <see cref="Create"/>.
    /// </summary>
    public static bool TryParseCompare(string? text, out IReadOnlyList<string> codes) => TryParseFavorites(text, out codes);

    // ---------- Equality on the content of the favorites ----------

    public bool Equals(DemoProfile? other) =>
        other is not null
        && SourceCurrency == other.SourceCurrency
        && Amount.Equals(other.Amount)
        && AmountText == other.AmountText
        && Favorites.SequenceEqual(other.Favorites, StringComparer.Ordinal)
        && SelectedFavorite == other.SelectedFavorite
        && ChartRange == other.ChartRange
        && IncludeSamples == other.IncludeSamples
        && ComparedFavorites.SequenceEqual(other.ComparedFavorites, StringComparer.Ordinal);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(SourceCurrency);
        hash.Add(Amount);
        hash.Add(AmountText);
        foreach (var code in Favorites) hash.Add(code);
        hash.Add(SelectedFavorite);
        hash.Add(ChartRange);
        hash.Add(IncludeSamples);
        foreach (var code in ComparedFavorites) hash.Add(code);
        return hash.ToHashCode();
    }

    // ---------- Helpers ----------

    private static bool TryParseQuotedCode(string? text, out string code)
    {
        code = string.Empty;
        if (!CurrencyCode.TryParse(text, out var parsed) || !DemoQuotes.IsQuoted(parsed.Value)) return false;
        code = parsed.Value;
        return true;
    }

    private static bool IsValidAmount(double value) =>
        double.IsFinite(value) && value >= MinAmount && value <= AmountLimits.MaxAbsoluteAmount;

    /// <summary>Invariant text without grouping or exponent ("1250", "12.5", "1000000000000").</summary>
    private static string FormatAmount(double value) =>
        value.ToString("0.###############", CultureInfo.InvariantCulture);

    private static bool TryResolveFavorites(IReadOnlyList<string>? favorites, string source, out IReadOnlyList<string> result)
    {
        result = [];
        if (favorites is null) return false;

        var list = new List<string>(favorites.Count);
        foreach (var raw in favorites)
        {
            if (!TryParseQuotedCode(raw, out var code)) return false;
            if (code == source || list.Contains(code, StringComparer.Ordinal)) continue;
            list.Add(code);
        }
        if (list.Count is 0 or > AppPreferences.MaxFavorites) return false;
        result = list;
        return true;
    }

    /// <summary>
    /// <c>--compare</c>: an invalid code (or an absent option) gives no comparison; codes that are not final favorites,
    /// and the selected favorite, are dropped; at most <see cref="ComparisonSelection.MaxSeries"/> - 1 codes.
    /// </summary>
    private static IReadOnlyList<string> ResolveCompared(IReadOnlyList<string>? compare, IReadOnlyList<string> favorites, string selected)
    {
        if (compare is null) return [];

        var list = new List<string>(ComparisonSelection.MaxSeries - 1);
        foreach (var raw in compare)
        {
            if (!TryParseQuotedCode(raw, out var code)) return [];
            if (code == selected || !Contains(favorites, code) || list.Contains(code, StringComparer.Ordinal)) continue;
            if (list.Count == ComparisonSelection.MaxSeries - 1) break;
            list.Add(code);
        }
        return list;
    }

    private static IReadOnlyList<string> SeedFavoritesWithout(string source) =>
        [.. DemoPreferencesSeed.Favorites.Where(code => code != source)];

    private static bool Contains(IReadOnlyList<string> codes, string code) => codes.Contains(code, StringComparer.Ordinal);
}
