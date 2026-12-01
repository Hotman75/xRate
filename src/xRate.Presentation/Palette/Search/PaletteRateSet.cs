using xRate.Core.Models;

namespace xRate.Presentation.Palette.Search;

/// <summary>
/// Rates acquired for one query: the conversion result of each needed pair (absent when unknown), and the result
/// whose sync state is shown (<see cref="Sync"/>: suffix and Offline / Update failed badges). Immutable.
/// </summary>
public sealed class PaletteRateSet
{
    private readonly Dictionary<PaletteRatePair, ConversionResult> _results;

    /// <summary>No pair, no rate.</summary>
    public static PaletteRateSet Empty { get; } = new([], new Dictionary<PaletteRatePair, ConversionResult>());

    internal PaletteRateSet(IReadOnlyList<PaletteRatePair> pairs, Dictionary<PaletteRatePair, ConversionResult> results)
    {
        Pairs = pairs;
        _results = results;
        Sync = PickSync(pairs, results);
        Lookup = Rate;
    }

    /// <summary>Pairs the query needs, in term order.</summary>
    public IReadOnlyList<PaletteRatePair> Pairs { get; }

    /// <summary>Known results by pair.</summary>
    public IReadOnlyDictionary<PaletteRatePair, ConversionResult> Results => _results;

    /// <summary>Result shown with the sync info: the first non-identity result, otherwise the first one; null if none.</summary>
    public ConversionResult? Sync { get; }

    /// <summary>Rate lookup for <see cref="PaletteCalculator"/> over <see cref="Results"/>.</summary>
    public PaletteRateLookup Lookup { get; }

    /// <summary>True when every needed pair has a usable rate.</summary>
    public bool IsComplete => Pairs.All(p => RateOf(p) is not null);

    /// <summary>Rate of 1 <paramref name="from"/> in <paramref name="to"/> from <see cref="Results"/>; null when unknown.</summary>
    public double? Rate(string from, string to)
    {
        foreach (var (pair, result) in _results)
        {
            if (string.Equals(pair.From.Value, from, StringComparison.OrdinalIgnoreCase)
                && string.Equals(pair.To.Value, to, StringComparison.OrdinalIgnoreCase))
            {
                return RateOf(result);
            }
        }
        return null;
    }

    /// <summary>Usable rate of <paramref name="result"/> (finite, positive), or null.</summary>
    internal static double? RateOf(ConversionResult? result) =>
        result?.Rates is { Length: > 0 } rates && double.IsFinite(rates[0].Rate) && rates[0].Rate > 0 ? rates[0].Rate : null;

    private double? RateOf(PaletteRatePair pair) => _results.TryGetValue(pair, out var result) ? RateOf(result) : null;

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
