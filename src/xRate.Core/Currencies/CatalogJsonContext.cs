using System.Text.Json.Serialization;

namespace xRate.Core.Currencies;

/// <summary>
/// Source-generated JSON for the catalog (API response and currencies.json):
/// compatible with PublishTrimmed and AOT (no reflection).
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = false)]
[JsonSerializable(typeof(FrankfurterCurrencyDto[]))]
[JsonSerializable(typeof(CatalogCacheFile))]
internal partial class CatalogJsonContext : JsonSerializerContext
{
}
