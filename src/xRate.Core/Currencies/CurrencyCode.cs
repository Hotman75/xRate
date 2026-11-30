using System.Diagnostics.CodeAnalysis;

namespace xRate.Core.Currencies;

/// <summary>
/// Currency code: 3 to 5 uppercase ASCII letters.
/// Covers ISO 4217 codes (EUR, USD), metals (XAU) and crypto assets with longer codes
/// (USDT, USDC, AAVE: see docs/v2/api-notes.md §1.3).
/// </summary>
public readonly record struct CurrencyCode
{
    public const int MinLength = 3;
    public const int MaxLength = 5;

    /// <summary>Uppercase code. Empty for <c>default(CurrencyCode)</c>.</summary>
    public string Value => _value ?? string.Empty;

    private readonly string? _value;

    private CurrencyCode(string value) => _value = value;

    /// <summary>True for <c>default(CurrencyCode)</c> (no code).</summary>
    public bool IsEmpty => _value is null;

    /// <summary>
    /// Parses a code, case-insensitive and trimmed ("usdt" → "USDT").
    /// Fails unless the result is 3 to 5 ASCII letters.
    /// </summary>
    public static bool TryParse([NotNullWhen(true)] string? text, out CurrencyCode code)
    {
        code = default;
        if (text is null) return false;

        ReadOnlySpan<char> span = text.AsSpan().Trim();
        if (span.Length < MinLength || span.Length > MaxLength) return false;

        Span<char> buffer = stackalloc char[span.Length];
        for (int i = 0; i < span.Length; i++)
        {
            char c = span[i];
            if (!char.IsAsciiLetter(c)) return false;
            buffer[i] = char.ToUpperInvariant(c);
        }

        code = new CurrencyCode(new string(buffer));
        return true;
    }

    /// <summary>Same as <see cref="TryParse"/>, throwing <see cref="FormatException"/> on failure.</summary>
    public static CurrencyCode Parse(string text) =>
        TryParse(text, out var code) ? code : throw new FormatException($"Invalid currency code: '{text}'.");

    public static implicit operator string(CurrencyCode code) => code.Value;

    public override string ToString() => Value;
}
