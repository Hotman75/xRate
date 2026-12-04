namespace xRate.Core.Rates;

/// <summary>Names of the rate sources, as exposed in <see cref="RateSnapshot.Source"/> and stored in rates_all.json.</summary>
public static class RateSourceNames
{
    /// <summary>Main source (api.frankfurter.dev).</summary>
    public const string Frankfurter = "Frankfurter";

    /// <summary>Fallback source (fawazahmed0/exchange-api), used only when Frankfurter is down.</summary>
    public const string Fawaz = "fawazahmed0";
}
