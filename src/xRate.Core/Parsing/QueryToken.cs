using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

internal enum QueryTokenKind
{
    /// <summary>Typed number, raw text kept for culture-aware evaluation ("1 234,5").</summary>
    Number,

    /// <summary>Arithmetic operator, canonical in <see cref="QueryToken.Operator"/> (+ - * / ^ % ( )).</summary>
    Operator,

    /// <summary>Word not resolved yet (lexer output only).</summary>
    Word,

    /// <summary>Resolved currency (code, name or symbol).</summary>
    Currency,

    /// <summary>Connector introducing the target ("to", "en", "→").</summary>
    Connector,

    /// <summary>List separator (',' ';' '、'…), only valid between the targets after the connector ("to eur, gbp").</summary>
    Separator,
}

/// <summary>Token of a natural-language query.</summary>
/// <param name="Kind">Token kind.</param>
/// <param name="Text">Original text of the token.</param>
/// <param name="Operator">Canonical operator for <see cref="QueryTokenKind.Operator"/>.</param>
/// <param name="Currency">Code for <see cref="QueryTokenKind.Currency"/>.</param>
internal readonly record struct QueryToken(QueryTokenKind Kind, string Text, char Operator = '\0', CurrencyCode Currency = default)
{
    public static QueryToken Number(string text) => new(QueryTokenKind.Number, text);

    public static QueryToken Op(char op, string text) => new(QueryTokenKind.Operator, text, op);

    public static QueryToken Word(string text) => new(QueryTokenKind.Word, text);

    public static QueryToken CurrencyOf(CurrencyCode code, string text) => new(QueryTokenKind.Currency, text, Currency: code);

    public static QueryToken Connector(string text) => new(QueryTokenKind.Connector, text);

    public static QueryToken Separator(string text) => new(QueryTokenKind.Separator, text);

    /// <summary>
    /// True for a word typed right after a number, without space ("100k", "5mxn", "100万円"): lets
    /// <see cref="QueryMagnitudeResolver"/> split a magnitude prefix from a currency.
    /// </summary>
    public bool Glued { get; init; }

    public bool IsAdditive => Kind == QueryTokenKind.Operator && Operator is '+' or '-';

    /// <summary>True when an additive operator after this token is binary (number, ')', '%' or currency).</summary>
    public bool EndsOperand =>
        Kind is QueryTokenKind.Number or QueryTokenKind.Currency
        || (Kind == QueryTokenKind.Operator && Operator is ')' or '%');
}
