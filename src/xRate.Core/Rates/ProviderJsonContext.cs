using System.Text.Json.Serialization;
using xRate.Core.Models;

namespace xRate.Core.Rates;

/// <summary>
/// Source-generated JSON for the rate providers (PublishTrimmed / AOT, no reflection).
/// The fawazahmed0 body has a dynamic root key (the base code) and is read with JsonDocument.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = false)]
[JsonSerializable(typeof(RateResponse[]))]
[JsonSerializable(typeof(FrankfurterErrorDto))]
internal partial class ProviderJsonContext : JsonSerializerContext
{
}
