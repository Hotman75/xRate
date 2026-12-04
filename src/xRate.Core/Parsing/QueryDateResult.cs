namespace xRate.Core.Parsing;

/// <summary>Result of <see cref="QueryDateParser.Extract"/> (phase 7b).</summary>
/// <param name="Status">
/// <see cref="QueryParseStatus.Success"/> (with or without a date clause), <see cref="QueryParseStatus.InvalidDate"/>,
/// <see cref="QueryParseStatus.DateInFuture"/> or <see cref="QueryParseStatus.DateTooOld"/>.
/// </param>
/// <param name="Text">
/// Query without its date clause; the original text, unchanged, when there is no clause
/// (or when the clause is not entirely a date: the extraction is additive).
/// </param>
/// <param name="AsOf">Date of the clause; null without clause, on failure, or for today (current rates).</param>
/// <param name="Detail">Offending text of a failed clause; null otherwise.</param>
public sealed record QueryDateResult(QueryParseStatus Status, string Text, DateOnly? AsOf, string? Detail = null)
{
    /// <summary>True when the clause (if any) was read.</summary>
    public bool IsSuccess => Status == QueryParseStatus.Success;

    /// <summary>No date clause: <paramref name="text"/> is left as is.</summary>
    public static QueryDateResult NoDate(string text) => new(QueryParseStatus.Success, text, null);

    /// <summary>Clause found but rejected (<paramref name="status"/> is one of the date errors).</summary>
    public static QueryDateResult Failure(QueryParseStatus status, string text, string? detail = null) => new(status, text, null, detail);
}
