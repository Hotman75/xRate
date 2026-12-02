using xRate.Core.Currencies;
using xRate.Core.Rates;

namespace xRate.Core.Hosting;

/// <summary>
/// Frozen table of <see cref="DemoRateProvider"/> (28 currencies), read once through its public API: which codes are
/// priced, and the frozen cross rate of a pair. Used to validate the demo profile and to build the sample data.
/// </summary>
internal static class DemoQuotes
{
    // 1 EUR = EurRates[code] (EUR itself = 1). The demo provider answers synchronously (completed task).
    private static readonly Dictionary<string, double> EurRates = Load();

    /// <summary>Priced codes, upper case, in the order of the provider table.</summary>
    public static IReadOnlyCollection<string> Codes => EurRates.Keys;

    /// <summary>True when <paramref name="code"/> (upper case) is priced by the demo provider.</summary>
    public static bool IsQuoted(string code) => EurRates.ContainsKey(code);

    /// <summary>Frozen rate of 1 <paramref name="base"/> in <paramref name="quote"/> (both priced).</summary>
    public static double Rate(string @base, string quote) => EurRates[quote] / EurRates[@base];

    private static Dictionary<string, double> Load()
    {
        var eur = CurrencyCode.Parse("EUR");
        var snapshot = new DemoRateProvider().GetLatestAsync(eur, null, CancellationToken.None).GetAwaiter().GetResult()
            ?? throw new InvalidOperationException("DemoRateProvider returned no EUR table.");

        var rates = new Dictionary<string, double>(StringComparer.Ordinal) { [eur.Value] = 1.0 };
        foreach (var (code, rate) in snapshot.Rates) rates[code.ToUpperInvariant()] = rate;
        return rates;
    }
}
