namespace xRate.Core.Tests.Currencies;

/// <summary>Reads the captured API responses copied next to the test assembly (Fixtures/).</summary>
internal static class CatalogFixtures
{
    public static string Read(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName));

    public static string FrankfurterCurrencies => Read("frankfurter-currencies.json");
}
