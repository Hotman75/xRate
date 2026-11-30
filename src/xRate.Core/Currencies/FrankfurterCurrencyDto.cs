using System.Text.Json.Serialization;

namespace xRate.Core.Currencies;

/// <summary>
/// One entry of Frankfurter <c>GET /currencies</c> (docs/v2/api-notes.md §1.2).
/// Also the storage format of the entries in currencies.json. Unused fields
/// (iso_numeric, start_date, end_date) are ignored.
/// </summary>
internal sealed class FrankfurterCurrencyDto
{
    [JsonPropertyName("iso_code")]
    public string? IsoCode { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>May be null (CMD). Not used for display: symbols come from CurrencyMapper.</summary>
    [JsonPropertyName("symbol")]
    public string? Symbol { get; set; }

    /// <summary>"currency", "metal" or "crypto".</summary>
    [JsonPropertyName("type")]
    public string? Type { get; set; }
}
