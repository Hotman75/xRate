using System.Globalization;
using System.Text.RegularExpressions;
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
