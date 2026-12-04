using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Board;

/// <summary>
/// Saisie source lue (phase 7b) : lecture v1 (<see cref="Source"/>), requête multi-devises (§2.7) et date de la
/// clause finale (§2.2).
/// </summary>
/// <param name="Source">Lecture v1 du texte sans sa clause de date ; montant null pour une requête multi-devises.</param>
/// <param name="Query">Requête à plusieurs devises (« 100 usd + 50 gbp ») ; null pour une saisie v1.</param>
/// <param name="AsOf">Date de la clause finale (« … on 2024-03-01 ») ; null sans clause ou pour « aujourd'hui ».</param>
/// <param name="Target">
/// Target currency typed in the text ("150 eur usd", "100 usd to jpy", "… to jpy" of a multi-currency query), read by
/// <see cref="QueryParser"/> (whole tokens only); null when none (docs/v2/RETOURS-TESTS.md D3).
/// </param>
internal readonly record struct BoardInput(SourceInput Source, ConversionQuery? Query, DateOnly? AsOf, CurrencyCode? Target = null);
