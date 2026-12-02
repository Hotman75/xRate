using xRate.Core.History;
using xRate.Core.Models;

namespace xRate.Presentation.Palette.Search;

/// <summary>
/// Rates acquired for one query: the conversion result of each needed pair (absent when unknown), and the result
/// whose sync state is shown (<see cref="Sync"/>: suffix and Offline / Update failed badges). Immutable.
/// </summary>
/// <remarks>
/// Phase 7b: a dated set (<see cref="AsOf"/> not null) only holds dated rates (<see cref="DatedRates"/>), never the
/// current ones: <see cref="Rate"/> reads them alone (an identity pair is 1), <see cref="Sync"/> is null.
/// </remarks>
public sealed class PaletteRateSet
{
    private static readonly Dictionary<PaletteRatePair, HistoricalRate> NoDatedRates = [];

    private readonly Dictionary<PaletteRatePair, ConversionResult> _results;
    private readonly Dictionary<PaletteRatePair, HistoricalRate> _dated;

    /// <summary>No pair, no rate.</summary>
    public static PaletteRateSet Empty { get; } = new([], new Dictionary<PaletteRatePair, ConversionResult>());

    internal PaletteRateSet(IReadOnlyList<PaletteRatePair> pairs, Dictionary<PaletteRatePair, ConversionResult> results)
    {
        Pairs = pairs;
        _results = results;
        _dated = NoDatedRates;
        Sync = PickSync(pairs, results);
        Lookup = Rate;
    }

    /// <summary>Dated set of <paramref name="asOf"/>: <paramref name="dated"/> holds the known dated rates by pair.</summary>
    internal PaletteRateSet(IReadOnlyList<PaletteRatePair> pairs, DateOnly asOf, Dictionary<PaletteRatePair, HistoricalRate> dated)
    {
        Pairs = pairs;
        _results = [];
        _dated = dated;
        AsOf = asOf;
        EffectiveDate = PickEffective(pairs, asOf, dated);
        Lookup = Rate;
    }

    /// <summary>Pairs the query needs, in term order.</summary>
    public IReadOnlyList<PaletteRatePair> Pairs { get; }

    /// <summary>Known results by pair (current rates; empty for a dated set).</summary>
    public IReadOnlyDictionary<PaletteRatePair, ConversionResult> Results => _results;

    /// <summary>Requested date of a dated set; null = current rates.</summary>
    public DateOnly? AsOf { get; }

    /// <summary>Known dated rates by pair (empty for current rates).</summary>
    public IReadOnlyDictionary<PaletteRatePair, HistoricalRate> DatedRates => _dated;

    /// <summary>
    /// Effective date shown in "rate of Feb 29, 2024": the earliest effective date of the dated rates when it differs
    /// from <see cref="AsOf"/>; null otherwise (and for current rates).
    /// </summary>
    public DateOnly? EffectiveDate { get; }

    /// <summary>Result shown with the sync info: the first non-identity result, otherwise the first one; null if none or dated.</summary>
    public ConversionResult? Sync { get; }

    /// <summary>Rate lookup for <see cref="PaletteCalculator"/> over <see cref="Results"/> (or <see cref="DatedRates"/>).</summary>
    public PaletteRateLookup Lookup { get; }

    /// <summary>True when every needed pair has a usable rate.</summary>
    public bool IsComplete => Pairs.All(p => RateOf(p) is not null);

    /// <summary>Rate of 1 <paramref name="from"/> in <paramref name="to"/> from <see cref="Results"/>; null when unknown.</summary>
    public double? Rate(string from, string to)
    {
        if (AsOf is not null) return DatedRate(from, to);
        foreach (var (pair, result) in _results)
        {
            if (Matches(pair, from, to)) return RateOf(result);
        }
        return null;
    }

    /// <summary>Usable rate of <paramref name="result"/> (finite, positive), or null.</summary>
    internal static double? RateOf(ConversionResult? result) =>
        result?.Rates is { Length: > 0 } rates && double.IsFinite(rates[0].Rate) && rates[0].Rate > 0 ? rates[0].Rate : null;

    /// <summary>Usable rate of a dated <paramref name="rate"/> (finite, positive), or null.</summary>
    internal static double? RateOf(HistoricalRate? rate) =>
        rate is { Rate: var r } && double.IsFinite(r) && r > 0 ? r : null;

    private double? DatedRate(string from, string to)
    {
        if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase)) return 1;
        foreach (var (pair, rate) in _dated)
        {
            if (Matches(pair, from, to)) return RateOf(rate);
        }
        return null;
    }

    private double? RateOf(PaletteRatePair pair)
    {
        if (AsOf is not null) return DatedRate(pair.From.Value, pair.To.Value);
        return _results.TryGetValue(pair, out var result) ? RateOf(result) : null;
    }

    private static bool Matches(PaletteRatePair pair, string from, string to) =>
        string.Equals(pair.From.Value, from, StringComparison.OrdinalIgnoreCase)
        && string.Equals(pair.To.Value, to, StringComparison.OrdinalIgnoreCase);

    private static DateOnly? PickEffective(IReadOnlyList<PaletteRatePair> pairs, DateOnly asOf, Dictionary<PaletteRatePair, HistoricalRate> dated)
    {
        DateOnly? earliest = null;
        foreach (var pair in pairs)
        {
            if (!dated.TryGetValue(pair, out var rate) || rate.Effective >= asOf) continue;
            if (earliest is null || rate.Effective < earliest) earliest = rate.Effective;
        }
        return earliest;
    }

    private static ConversionResult? PickSync(IReadOnlyList<PaletteRatePair> pairs, Dictionary<PaletteRatePair, ConversionResult> results)
    {
        ConversionResult? first = null;
        foreach (var pair in pairs)
        {
            if (!results.TryGetValue(pair, out var result)) continue;
            first ??= result;
            if (result.Source != RateSource.Identity) return result;
        }
        return first;
    }
}
