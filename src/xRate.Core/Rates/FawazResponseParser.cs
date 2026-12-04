using System.Text.Json;
using xRate.Core.Currencies;
using xRate.Core.Services;

namespace xRate.Core.Rates;

/// <summary>
/// Reads a fawazahmed0 <c>currencies/{base}.min.json</c> body:
/// <c>{ "date": "2026-11-29", "eur": { "usd": 1.0948, "usdt": 1.096, "1inch": 20.0, ... } }</c>.
/// The root key is the base code in lowercase, so the body is read with <see cref="JsonDocument"/>
/// (trim/AOT safe, no reflection). Keys are converted to uppercase and only codes known to the app
/// (<see cref="CurrencyService.IsValidCurrencyCode"/>) are kept (api-notes §3: never trust its catalog).
/// </summary>
internal static class FawazResponseParser
{
    /// <summary>Rates per uppercase code and publication date, or null when the body is unusable.</summary>
    public static (Dictionary<string, double> Rates, DateOnly? Date)? Parse(string json, CurrencyCode @base, IReadOnlyCollection<CurrencyCode>? quotes)
    {
        HashSet<string>? wanted = quotes is null ? null : new(quotes.Select(q => q.Value), StringComparer.Ordinal);
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!root.TryGetProperty(@base.Value.ToLowerInvariant(), out var table) || table.ValueKind != JsonValueKind.Object) return null;

            DateOnly? date = root.TryGetProperty("date", out var dateElement) && dateElement.ValueKind == JsonValueKind.String
                && FrankfurterQuery.TryParseDate(dateElement.GetString(), out var parsed) ? parsed : null;

            var rates = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in table.EnumerateObject())
            {
                if (!CurrencyCode.TryParse(property.Name, out var code) || property.Name.Length != code.Value.Length) continue;
                if (wanted is not null && !wanted.Contains(code.Value)) continue;
                if (code.Value != @base.Value && !CurrencyService.IsValidCurrencyCode(code.Value)) continue;
                if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetDouble(out double rate)) continue;
                if (!double.IsFinite(rate) || rate <= 0) continue;
                rates[code.Value] = rate;
            }
            return (rates, date);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
