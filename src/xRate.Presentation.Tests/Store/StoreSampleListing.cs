namespace xRate.Presentation.Tests.Store;

/// <summary>Valid sample listing (app, en-US) to verify that the checks run, without a delivered listing.</summary>
internal static class StoreSampleListing
{
    public const string AppEnglish = """
        ## Title
        xRate - Quick Currency Converter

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

    /// <summary>The sample listing with <paramref name="oldText"/> replaced (line endings normalized: the source may be checked out as CRLF).</summary>
    public static StoreListing With(string oldText, string newText) =>
        StoreListingParser.Parse(AppEnglish.ReplaceLineEndings("\n")
            .Replace(oldText.ReplaceLineEndings("\n"), newText, StringComparison.Ordinal));
}
