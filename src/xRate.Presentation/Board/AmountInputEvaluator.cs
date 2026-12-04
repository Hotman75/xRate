using System.Globalization;
using System.Text.RegularExpressions;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Parsing;

namespace xRate.Presentation.Board;

/// <summary>Lecture de la saisie source (comportement v1.1).</summary>
/// <param name="Amount">Montant lu ; null si la saisie est vide, incomplète ou invalide.</param>
/// <param name="Error">Cause de l'invalidité ; <see cref="BoardInputError.None"/> si la saisie est valide, vide ou incomplète.</param>
/// <param name="Currency">Devise tapée dans le texte (« 100 usd »), normalisée ; null si aucune.</param>
internal readonly record struct SourceInput(double? Amount, BoardInputError Error, string? Currency)
{
    /// <summary>True quand le montant dépasse <see cref="AmountLimits"/> (« Amount too high »).</summary>
    public bool IsTooHigh => Error == BoardInputError.AmountTooHigh;
}

/// <summary>Évaluation des textes saisis dans la carte source et dans une ligne.</summary>
internal static partial class AmountInputEvaluator
{
    /// <summary>
    /// Saisie source, comme en v1.1 (<see cref="InputParser"/>) : expressions, symboles et codes,
    /// une devise seule vaut 1. Une saisie refusée est qualifiée (<see cref="ClassifyInvalid"/>).
    /// </summary>
    public static SourceInput EvaluateSource(string text, CultureInfo culture)
    {
        text ??= string.Empty;
        var status = InputParser.TryParse(text, culture, out double amount, out string from, out _);
        return status switch
        {
            ParseResult.InvalidAmount => new SourceInput(null, ClassifyInvalid(text, culture), null),
            ParseResult.Incomplete => new SourceInput(null, BoardInputError.None, null),
            _ => new SourceInput(amount, BoardInputError.None, string.IsNullOrEmpty(from) ? null : from),
        };
    }

    /// <summary>
    /// Saisie source, phase 7b (§2.2, §2.7). La clause finale de date est d'abord retirée (<see cref="QueryDateParser"/> :
    /// un texte sans clause reste inchangé) ; une clause invalide est une erreur de date. Le reste est lu par
    /// <see cref="QueryParser"/> : s'il additionne au moins deux devises distinctes, c'est une requête multi-devises
    /// (le lecteur v1 retire les lettres et lirait « 100 usd + 50 gbp » comme 150 USD). Sinon la lecture v1
    /// (<see cref="EvaluateSource(string, CultureInfo)"/>) s'applique telle quelle : une saisie v1 se comporte comme avant.
    /// </summary>
    public static BoardInput EvaluateBoard(string text, CultureInfo culture, DateOnly today)
    {
        text ??= string.Empty;
        if (string.IsNullOrWhiteSpace(text)) return new BoardInput(EvaluateSource(text, culture), null, null);

        QueryDateResult dated = QueryDateParser.Extract(text, culture, today);
        if (!dated.IsSuccess) return new BoardInput(new SourceInput(null, DateErrorOf(dated.Status), null), null, null);

        string body = dated.Text;
        ConversionQuery? parsed = QueryParser.Parse(body, culture, today) is { IsSuccess: true, Query: { } q } ? q : null;
        if (parsed is not null && IsMultiCurrency(parsed))
        {
            return new BoardInput(new SourceInput(null, BoardInputError.None, null), parsed, dated.AsOf, parsed.Target);
        }
        var source = EvaluateSource(body, culture);
        return new BoardInput(source, null, dated.AsOf, SimpleTarget(parsed, source));
    }

    /// <summary>
    /// Target of a single-currency input (docs/v2/RETOURS-TESTS.md §1.3, D3): the <see cref="QueryParser"/> target, only
    /// when its single term has the same currency as the v1 reading (<see cref="SourceInput.Currency"/>) and the target
    /// differs from it. "150 eur usd" → USD; "100 to eur" (term without currency) keeps its v1 behavior → null.
    /// </summary>
    internal static CurrencyCode? SimpleTarget(ConversionQuery? query, SourceInput source)
    {
        if (query is not { Target: { IsEmpty: false } target, Terms.Count: 1 }) return null;
        if (query.Terms[0].Currency is not { IsEmpty: false } term || source.Currency is not { } from) return null;
        if (!string.Equals(term.Value, from, StringComparison.OrdinalIgnoreCase)) return null;
        return string.Equals(target.Value, from, StringComparison.OrdinalIgnoreCase) ? null : target;
    }

    /// <summary>
    /// Texte sans sa clause finale de date (valide ou non) ; inchangé sans clause. Revue phase 7b : le texte
    /// mémorisé (LastAmountText) et le texte après retrait de la date n'en gardent pas.
    /// </summary>
    public static string StripDateClause(string text, CultureInfo culture, DateOnly today) =>
        string.IsNullOrWhiteSpace(text) ? text ?? string.Empty : QueryDateParser.Extract(text, culture, today).Text;

    /// <summary>True quand les termes portent au moins deux devises explicites distinctes.</summary>
    internal static bool IsMultiCurrency(ConversionQuery query)
    {
        string? first = null;
        foreach (var term in query.Terms)
        {
            if (term.Currency is not { IsEmpty: false } code) continue;
            if (first is null) first = code.Value;
            else if (!string.Equals(first, code.Value, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static BoardInputError DateErrorOf(QueryParseStatus status) => status switch
    {
        QueryParseStatus.DateInFuture => BoardInputError.DateInFuture,
        QueryParseStatus.DateTooOld => BoardInputError.DateTooOld,
        _ => BoardInputError.InvalidDate,
    };

    /// <summary>
    /// Saisie dans une ligne : montants et expressions seulement (pas de codes ni de symboles),
    /// dans les limites de <see cref="AmountLimits"/>. Null si invalide.
    /// </summary>
    public static double? EvaluateRow(string text, CultureInfo culture)
    {
        var result = ExpressionEvaluator.Evaluate(text, culture);
        return result.IsSuccess && AmountLimits.IsWithinLimit(result.Value) ? result.Value : null;
    }

    /// <summary>
    /// Cause d'un <see cref="ParseResult.InvalidAmount"/>, sur la partie calcul du texte (lettres et symboles
    /// retirés, comme <see cref="InputParser"/>) : un montant lisible (y compris le premier nombre d'une
    /// expression en cours de saisie) est forcément hors limites ; sinon le statut de l'évaluateur tranche.
    /// </summary>
    private static BoardInputError ClassifyInvalid(string text, CultureInfo culture)
    {
        string math = CurrencyPart().Replace(text, " ").Trim();
        if (InputParser.TryExtractAmount(math, culture, out _)) return BoardInputError.AmountTooHigh;

        return ExpressionEvaluator.Evaluate(math, culture).Status switch
        {
            EvaluationStatus.DivisionByZero => BoardInputError.DivisionByZero,
            EvaluationStatus.NotFinite or EvaluationStatus.Success => BoardInputError.AmountTooHigh,
            _ => BoardInputError.InvalidExpression,
        };
    }

    /// <summary>Même motif que <see cref="InputParser"/> pour isoler la partie calcul.</summary>
    [GeneratedRegex(@"[a-zA-Z\p{Sc}]+")]
    private static partial Regex CurrencyPart();
}
