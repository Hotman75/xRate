using System.Globalization;
using xRate.Core.Helpers;

namespace xRate.Core.Parsing;

/// <summary>
/// Splits an arithmetic expression into tokens. Numbers are read with <see cref="NumberParser"/> rules
/// (culture separators, Unicode digits); ASCII and fullwidth operators are accepted (+ - * / ^ % ( ), × ÷ −).
/// </summary>
internal static class ExpressionTokenizer
{
    public static EvaluationStatus Tokenize(string expression, CultureInfo culture, List<ExpressionToken> tokens)
    {
        int i = 0;
        while (i < expression.Length)
        {
            char c = expression[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            if (IsNumberStart(expression, i, culture))
            {
                int end = ScanNumber(expression, i, culture);
                switch (NumberParser.TryParseDecimal(expression.AsSpan(i, end - i), culture, out decimal value))
                {
                    case NumberParseOutcome.Invalid: return EvaluationStatus.InvalidNumber;
                    case NumberParseOutcome.OutOfRange: return EvaluationStatus.NotFinite;
                }
                tokens.Add(ExpressionToken.Literal(value));
                i = end;
                continue;
            }

            if (!TryGetOperator(c, culture, out ExpressionTokenKind kind)) return EvaluationStatus.SyntaxError;
            tokens.Add(new ExpressionToken(kind));
            i++;
        }
        return EvaluationStatus.Success;
    }

    /// <summary>
    /// End (exclusive) of the number starting at <paramref name="start"/>: digits, plus separators
    /// that are immediately followed by a digit ("1 000", "1.234,5", "1'234").
    /// </summary>
    public static int ScanNumber(string text, int start, CultureInfo culture)
    {
        int i = start;
        while (i < text.Length)
        {
            char c = text[i];
            if (NumberCharacters.IsDigit(c))
            {
                i++;
                continue;
            }
            if (NumberCharacters.IsSeparator(c, culture) && i + 1 < text.Length && NumberCharacters.IsDigit(text[i + 1]))
            {
                i++;
                continue;
            }
            break;
        }
        return i;
    }

    /// <summary>A digit, or a decimal-capable separator followed by a digit (".5").</summary>
    public static bool IsNumberStart(string text, int index, CultureInfo culture)
    {
        char c = text[index];
        if (NumberCharacters.IsDigit(c)) return true;
        if (index + 1 >= text.Length || !NumberCharacters.IsDigit(text[index + 1])) return false;
        char separator = NumberCharacters.Canonicalize(c, culture);
        return separator is '.' or ',' or NumberCharacters.DecimalMarker;
    }

    private static bool TryGetOperator(char c, CultureInfo culture, out ExpressionTokenKind kind)
    {
        kind = c switch
        {
            '+' or '＋' => ExpressionTokenKind.Plus,
            '-' or '−' or '－' => ExpressionTokenKind.Minus,
            '*' or '×' or '＊' => ExpressionTokenKind.Star,
            '/' or '÷' or '／' => ExpressionTokenKind.Slash,
            '^' or '＾' => ExpressionTokenKind.Caret,
            '%' or '％' => ExpressionTokenKind.Percent,
            '(' or '（' => ExpressionTokenKind.OpenParen,
            ')' or '）' => ExpressionTokenKind.CloseParen,
            _ => (ExpressionTokenKind)(-1),
        };
        if (kind == (ExpressionTokenKind)(-1) && NumberCharacters.IsMinusSign(c, culture)) kind = ExpressionTokenKind.Minus;
        return kind != (ExpressionTokenKind)(-1);
    }
}
