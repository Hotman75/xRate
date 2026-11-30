using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using xRate.Core.Parsing;
using xRate.Core.Services;

namespace xRate.Core.Helpers;

public enum ParseResult { Incomplete, InvalidAmount, AmountOnly, CurrencyOnly, Success }

public static class InputParser
{
    public static bool TryExtractAmount(string input, out double amount) => MathEvaluator.TryEvaluate(input, out amount);

    /// <summary>Culture-aware variant of <see cref="TryExtractAmount(string, out double)"/>.</summary>
    public static bool TryExtractAmount(string input, CultureInfo culture, out double amount) =>
        MathEvaluator.TryEvaluate(input, culture, out amount);

    /// <summary>Historical, culture-independent parsing (see <see cref="MathEvaluator.TryEvaluate(string, out double)"/>).</summary>
    public static ParseResult TryParse(string input, out double amount, out string from, out string to) =>
        Parse(input, culture: null, out amount, out from, out to);

    /// <summary>Same as <see cref="TryParse(string, out double, out string, out string)"/>, numbers read in <paramref name="culture"/>.</summary>
    public static ParseResult TryParse(string input, CultureInfo culture, out double amount, out string from, out string to)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return Parse(input, culture, out amount, out from, out to);
    }

    private static ParseResult Parse(string input, CultureInfo? culture, out double amount, out string from, out string to)
    {
        amount = 0; from = string.Empty; to = string.Empty;
        if (string.IsNullOrWhiteSpace(input)) return ParseResult.Incomplete;

        string mathPart = Regex.Replace(input, @"[a-zA-Z\p{Sc}]+", " ").Trim();

        bool hasMath = !string.IsNullOrWhiteSpace(mathPart) && mathPart.Any(char.IsDigit);

        if (hasMath)
        {
            bool evaluated = culture is null
                ? MathEvaluator.TryEvaluate(mathPart, out amount)
                : MathEvaluator.TryEvaluate(mathPart, culture, out amount);
            if (!evaluated || !AmountLimits.IsWithinLimit(amount)) return ParseResult.InvalidAmount;
        }
        else
        {
            amount = 1;
        }

        string currencyPart = Regex.Replace(input, @"[^a-zA-Z\p{Sc}]+", " ").Trim();

        if (!string.IsNullOrWhiteSpace(currencyPart))
        {
            while (!string.IsNullOrWhiteSpace(currencyPart) && string.IsNullOrEmpty(to))
            {
                int index = 0;
                string found = ExtractNextCurrency(currencyPart, ref index);

                if (!string.IsNullOrEmpty(found))
                {
                    if (string.IsNullOrEmpty(from))
                    {
                        from = found;
                    }
                    else if (!string.Equals(found, from, StringComparison.OrdinalIgnoreCase))
                    {
                        to = found;
                    }
                    currencyPart = currencyPart.Substring(index).Trim();
                }
                else
                {
                    int nextSpace = currencyPart.IndexOf(' ');
                    if (nextSpace > 0) currencyPart = currencyPart.Substring(nextSpace).Trim();
                    else currencyPart = currencyPart.Substring(1).Trim();
                }
            }
        }

        if (string.IsNullOrEmpty(from)) return hasMath ? ParseResult.AmountOnly : ParseResult.Incomplete;

        if (!hasMath) return string.IsNullOrEmpty(to) ? ParseResult.CurrencyOnly : ParseResult.Success;

        return string.IsNullOrEmpty(to) ? ParseResult.AmountOnly : ParseResult.Success;
    }

    private static string ExtractNextCurrency(string text, ref int currentIndex)
    {
        if (string.IsNullOrEmpty(text) || currentIndex >= text.Length) return string.Empty;
        string sub = text.Substring(currentIndex).TrimStart();
        if (string.IsNullOrEmpty(sub)) return string.Empty;

        // 4- and 5-letter codes (USDT, USDC) only when they form a whole word, so that glued pairs
        // keep their historical reading ("usdtry" = USD then TRY).
        int wordLength = 0;
        while (wordLength < sub.Length && char.IsAsciiLetter(sub[wordLength])) wordLength++;
        if (wordLength is 4 or 5)
        {
            string word = sub.Substring(0, wordLength);
            if (CurrencyService.IsValidCurrencyCode(word))
            {
                currentIndex += (text.Length - sub.Length) + wordLength;
                return word.ToUpperInvariant();
            }
        }

        if (sub.Length >= 3)
        {
            string potential = sub.Substring(0, 3);
            if (CurrencyService.IsValidCurrencyCode(potential))
            {
                currentIndex += (text.Length - sub.Length) + 3;
                return potential.ToUpperInvariant();
            }
        }

        for (int len = 2; len >= 1; len--)
        {
            if (sub.Length >= len)
            {
                string potential = sub.Substring(0, len);
                string normalized = CurrencyMapper.Normalize(potential);

                if (!normalized.Equals(potential, StringComparison.OrdinalIgnoreCase))
                {
                    currentIndex += (text.Length - sub.Length) + len;
                    return normalized;
                }
            }
        }
        return string.Empty;
    }
}