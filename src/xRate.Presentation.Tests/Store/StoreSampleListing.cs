namespace xRate.Presentation.Tests.Store;

/// <summary>Fiche d'essai valide (app, en-US) pour vérifier que les contrôles s'exécutent, sans fiche livrée.</summary>
internal static class StoreSampleListing
{
    public const string AppEnglish = """
        ## Title
        xRate: Currency Converter

        ## Short description
        A fast currency converter for Windows, with daily exchange rates.

        ## Description
        Convert more than 150 currencies, precious metals and cryptocurrencies.

        ## Features
        - Convert between currencies
        - History chart

        ## Keywords
        - currency converter
        - exchange rates

        ## What's new
        Version 2.0.

        ## Copyright
        © 2026 Othman AMOR

        ## Screenshot captions
        - 01-main: Every currency at a glance
        - 02-chart: Five years of history
        """;

    /// <summary>La fiche d'essai avec <paramref name="oldText"/> remplacé.</summary>
    public static StoreListing With(string oldText, string newText) =>
        StoreListingParser.Parse(AppEnglish.Replace(oldText, newText, StringComparison.Ordinal));
}
