namespace xRate.Presentation.Board;

/// <summary>Égalité de valeur de deux <see cref="BoardState"/> (lignes comparées une à une).</summary>
internal static class BoardStateEquality
{
    public static bool AreEqual(BoardState? a, BoardState? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null) return false;

        return a.Source == b.Source
            && string.Equals(a.SourceText, b.SourceText, StringComparison.Ordinal)
            && Nullable.Equals(a.Amount, b.Amount)
            && a.Driver == b.Driver
            && a.Selected == b.Selected
            && string.Equals(a.Error, b.Error, StringComparison.Ordinal)
            && a.ErrorKind == b.ErrorKind
            && Equals(a.Context, b.Context)
            && Equals(a.Query, b.Query)
            && a.TemporaryLimitReached == b.TemporaryLimitReached
            && a.Quotes.SequenceEqual(b.Quotes);
    }
}
