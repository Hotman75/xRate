using System;
using System.Globalization;
using System.Text.RegularExpressions;
using xRate.Core.Parsing;

namespace xRate.Core.Helpers;

/// <summary>
/// Facade over <see cref="ExpressionEvaluator"/> tolerant to input being typed:
/// an incomplete expression ("10 +") falls back to its first number.
/// </summary>
public static class MathEvaluator
{
    /// <summary>
    /// Historical behaviour, culture-independent: numbers are read with the "last separator is decimal" heuristic
    /// ("1,5" = 1.5, "1.234,56" = 1234.56, "1 000" = 1000), evaluation stops at the first non-math character.
    /// </summary>
    public static bool TryEvaluate(string expression, out double result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(expression)) return false;

        var cleanMatch = Regex.Match(expression, @"^[0-9\s\+\-\*\/\(\)\,\.\%]*");
        string sanitized = cleanMatch.Value;

        if (string.IsNullOrWhiteSpace(sanitized)) return false;

        sanitized = NormalizeNumbers(sanitized);

        EvaluationResult evaluation = ExpressionEvaluator.Evaluate(sanitized, CultureInfo.InvariantCulture);
        return Complete(evaluation, out result, () => TryLegacyFirstNumber(expression, out double first) ? first : null);
    }

    /// <summary>
    /// Culture-aware evaluation: numbers are read with <see cref="NumberParser"/> rules for <paramref name="culture"/>
    /// ("1 234,5" in fr-FR, "1,234.5" in en-US, Unicode digits), '^' is supported,
    /// evaluation stops at the first character that cannot belong to an expression.
    /// </summary>
    public static bool TryEvaluate(string expression, CultureInfo culture, out double result)
    {
        ArgumentNullException.ThrowIfNull(culture);
        result = 0;
        if (string.IsNullOrWhiteSpace(expression)) return false;

        string sanitized = expression[..MathPrefixLength(expression, culture)];
        if (string.IsNullOrWhiteSpace(sanitized)) return false;

        EvaluationResult evaluation = ExpressionEvaluator.Evaluate(sanitized, culture);
        return Complete(evaluation, out result, () => TryFirstNumber(expression, culture, out double first) ? first : null);
    }

    /// <summary>
    /// Success → value. Division by zero or NaN/infinity → invalid, without fallback.
    /// Anything else (expression being typed, e.g. "10 +") → first number of the input.
    /// </summary>
    private static bool Complete(EvaluationResult evaluation, out double result, Func<double?> firstNumber)
    {
        result = 0;
        switch (evaluation.Status)
        {
            case EvaluationStatus.Success:
                result = evaluation.Value;
                return true;
            case EvaluationStatus.DivisionByZero:
            case EvaluationStatus.NotFinite:
                return false;
            default:
                double? first = firstNumber();
                if (first is not { } value) return false;
                result = value;
                return true;
        }
    }

    private static bool TryLegacyFirstNumber(string expression, out double result)
    {
        result = 0;
        var firstNumMatch = Regex.Match(expression, @"-?\d+([.,]\d+)?");
        if (!firstNumMatch.Success) return false;
        return double.TryParse(firstNumMatch.Value.Replace(',', '.'),
            NumberStyles.Any, CultureInfo.InvariantCulture, out result);
    }

    private static bool TryFirstNumber(string expression, CultureInfo culture, out double result)
    {
        result = 0;
        int start = 0;
        while (start < expression.Length && !ExpressionTokenizer.IsNumberStart(expression, start, culture)) start++;
        if (start >= expression.Length) return false;

        int end = ExpressionTokenizer.ScanNumber(expression, start, culture);
        if (!NumberParser.TryParse(expression.AsSpan(start, end - start), culture, out result))
        {
            // Unreadable grouping ("10 20"): keep the leading digits only.
            end = start;
            while (end < expression.Length && NumberCharacters.IsDigit(expression[end])) end++;
            if (end == start || !NumberParser.TryParse(expression.AsSpan(start, end - start), culture, out result)) return false;
        }

        if (start > 0 && NumberCharacters.IsMinusSign(expression[start - 1], culture)) result = -result;
        return true;
    }

    /// <summary>Length of the leading part made of digits, separators, operators and spaces.</summary>
    private static int MathPrefixLength(string expression, CultureInfo culture)
    {
        int i = 0;
        while (i < expression.Length)
        {
            char c = expression[i];
            bool isMath = char.IsWhiteSpace(c)
                || NumberCharacters.IsDigit(c)
                || NumberCharacters.IsSeparator(c, culture)
                || NumberCharacters.IsMinusSign(c, culture)
                || "+-*/^%()×÷＋＊／＾％（）".Contains(c);
            if (!isMath) break;
            i++;
        }
        return i;
    }

    private static string NormalizeNumbers(string input)
    {
        return Regex.Replace(input, @"[\d\,\.\s]+", match =>
        {
            string num = match.Value.Trim().Replace(" ", "");
            if (string.IsNullOrEmpty(num)) return "";

            int lastComma = num.LastIndexOf(',');
            int lastDot = num.LastIndexOf('.');

            if (lastComma > -1 && lastDot > -1)
            {
                return (lastComma > lastDot) ? num.Replace(".", "").Replace(",", ".") : num.Replace(",", "");
            }
            if (lastComma > -1)
            {
                return (num.IndexOf(',') != lastComma) ? num.Replace(",", "") : num.Replace(",", ".");
            }
            if (lastDot > -1 && num.IndexOf('.') != lastDot) return num.Replace(".", "");

            return num;
        });
    }
}
