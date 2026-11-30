using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Parsing;

namespace xRate.Presentation.Board;

/// <summary>Lecture de la saisie source (comportement v1.1).</summary>
/// <param name="Amount">Montant lu ; null si la saisie est vide, incomplète ou trop grande.</param>
/// <param name="IsTooHigh">True quand le montant dépasse <see cref="AmountLimits"/> (« Amount too high »).</param>
/// <param name="Currency">Devise tapée dans le texte (« 100 usd »), normalisée ; null si aucune.</param>
internal readonly record struct SourceInput(double? Amount, bool IsTooHigh, string? Currency);

/// <summary>Évaluation des textes saisis dans la carte source et dans une ligne.</summary>
internal static class AmountInputEvaluator
{
    /// <summary>
    /// Saisie source, comme en v1.1 (<see cref="InputParser"/>) : expressions, symboles et codes,
    /// une devise seule vaut 1.
    /// </summary>
    public static SourceInput EvaluateSource(string text, CultureInfo culture)
    {
        var status = InputParser.TryParse(text ?? string.Empty, culture, out double amount, out string from, out _);
        return status switch
        {
            ParseResult.InvalidAmount => new SourceInput(null, true, null),
            ParseResult.Incomplete => new SourceInput(null, false, null),
            _ => new SourceInput(amount, false, string.IsNullOrEmpty(from) ? null : from),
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
}
