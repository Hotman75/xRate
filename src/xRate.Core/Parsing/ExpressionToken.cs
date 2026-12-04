namespace xRate.Core.Parsing;

internal enum ExpressionTokenKind
{
    Number,
    Plus,
    Minus,
    Star,
    Slash,
    Caret,
    Percent,
    OpenParen,
    CloseParen,
}

/// <summary>Token of an arithmetic expression.</summary>
/// <param name="Kind">Token kind.</param>
/// <param name="Value">Value of a <see cref="ExpressionTokenKind.Number"/> token.</param>
/// <param name="IsLiteral">
/// True for a number typed by the user; false for a value computed by the percent pass
/// (a computed value cannot take part in another percent rule).
/// </param>
internal readonly record struct ExpressionToken(ExpressionTokenKind Kind, decimal Value = 0, bool IsLiteral = false)
{
    public static ExpressionToken Literal(decimal value) => new(ExpressionTokenKind.Number, value, IsLiteral: true);

    public static ExpressionToken Computed(decimal value) => new(ExpressionTokenKind.Number, value, IsLiteral: false);

    public bool IsLiteralNumber => Kind == ExpressionTokenKind.Number && IsLiteral;

    public bool IsAdditive => Kind is ExpressionTokenKind.Plus or ExpressionTokenKind.Minus;
}
