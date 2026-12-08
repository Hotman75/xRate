using xRate.Core.Models;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;

namespace xRate.Presentation.Tests.Palette.Results;

/// <summary>Live rate sets built from <see cref="PaletteFixtures"/> for the pairs a query needs.</summary>
internal static class ResultFixtures
{
    public static readonly DateOnly Today = new(2026, 12, 5);
    public static readonly DateTime NowUtc = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

    public static PaletteIntent Interpret(string text) => PaletteInterpreter.Interpret(text, PaletteFixtures.Context(), Today);

    /// <summary>Cached rates of every pair of <paramref name="intent"/>, fetched <paramref name="ageMinutes"/> ago.</summary>
    public static PaletteRateSet Live(PaletteIntent intent, int ageMinutes = 10)
    {
        var context = PaletteFixtures.Context();
        IReadOnlyList<PaletteRatePair> pairs = PaletteRateAcquirer.PairsOf(intent, context);
        var results = new Dictionary<PaletteRatePair, ConversionResult>();
        foreach (PaletteRatePair pair in pairs)
        {
            if (PaletteFixtures.Rate(pair.From.Value, pair.To.Value) is not { } rate) continue;
            results[pair] = Result(pair, rate, ageMinutes);
        }
        return new PaletteRateSet(pairs, results);
    }

    public static ConversionResult Result(PaletteRatePair pair, double rate, int ageMinutes = 10, SyncStatus status = SyncStatus.Ok) => new()
    {
        Rates = [new RateResponse { Base = pair.From.Value, Quote = pair.To.Value, Rate = rate, Date = "2026-12-04" }],
        Source = RateSource.Cache,
        SourceName = "Frankfurter",
        RatesDate = new DateOnly(2026, 12, 4),
        FetchedAtUtc = NowUtc.AddMinutes(-ageMinutes),
        Status = status,
    };
}
