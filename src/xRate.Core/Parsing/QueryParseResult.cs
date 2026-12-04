namespace xRate.Core.Parsing;

/// <summary>Result of <see cref="QueryParser.Parse"/>.</summary>
/// <param name="Status">Outcome of the parse.</param>
/// <param name="Query">Parsed query; null unless <paramref name="Status"/> is <see cref="QueryParseStatus.Success"/>.</param>
/// <param name="Detail">Offending text for <see cref="QueryParseStatus.UnknownCurrency"/>,
/// <see cref="QueryParseStatus.AmbiguousCurrency"/> and some syntax errors; null otherwise.</param>
public sealed record QueryParseResult(QueryParseStatus Status, ConversionQuery? Query, string? Detail = null)
{
    public bool IsSuccess => Status == QueryParseStatus.Success;

    public static QueryParseResult Failure(QueryParseStatus status, string? detail = null) => new(status, null, detail);
}
