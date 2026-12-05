using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette;

/// <summary>
/// Reading of a palette query by <see cref="PaletteInterpreter.Interpret"/>.
/// <paramref name="Query"/> is set for <see cref="PaletteIntentKind.Convert"/>; <paramref name="Error"/> (and
/// <paramref name="ErrorDetail"/>: word or code) for <see cref="PaletteIntentKind.Error"/>.
/// <paramref name="FromLegacyParser"/>: the query was understood by the v1 fallback (<c>InputParser</c>).
/// </summary>
public sealed record PaletteIntent(
    PaletteIntentKind Kind,
    ConversionQuery? Query,
    PaletteErrorKind? Error = null,
    string? ErrorDetail = null,
    bool FromLegacyParser = false)
{
    /// <summary>
    /// Currencies the word of a <see cref="PaletteErrorKind.AmbiguousCurrency"/> error may mean ("peso" → MXN, ARS…),
    /// shown as "Did you mean ...?"; empty otherwise.
    /// </summary>
    public IReadOnlyList<CurrencyCode> Candidates { get; init; } = [];

    /// <summary>
    /// Bank markup query ("112 eur = 120 usd", <see cref="Markup.BankMarkupReader.Apply"/>): the intent is then the
    /// conversion of the paid amount, used to acquire the market rate, and the result shows the markup
    /// (<see cref="Markup.BankMarkupRowComposer"/>). Null for every other query.
    /// </summary>
    public Markup.BankMarkupQuery? BankMarkup { get; init; }
}
