namespace xRate.Presentation.Board;

/// <summary>
/// Keystroke rule of the typed target (docs/v2/RETOURS-TESTS.md D4): a temporary currency created by typing stays
/// provisional while the text keeps extending the text that created it ("usd" → "usdt", "kr" → "krw",
/// "dollar" → "dollar canadien"); a new target then replaces it. Deterministic, no timer.
/// </summary>
internal static class TypedTargetRule
{
    /// <summary>
    /// True when <paramref name="current"/> starts with <paramref name="previous"/> (case-insensitive, same text
    /// included): the user is still typing the same input. False when <paramref name="previous"/> is null.
    /// </summary>
    public static bool Extends(string? previous, string? current) =>
        previous is not null
        && current is not null
        && current.StartsWith(previous, StringComparison.OrdinalIgnoreCase);
}
