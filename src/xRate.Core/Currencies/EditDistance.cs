namespace xRate.Core.Currencies;

/// <summary>Edit-distance checks used by the typo tolerance of <see cref="CurrencyTypoMatcher"/>.</summary>
internal static class EditDistance
{
    /// <summary>
    /// True when <paramref name="a"/> and <paramref name="b"/> differ by exactly one edit: one insertion, deletion,
    /// substitution, or one swap of two adjacent characters (restricted Damerau-Levenshtein distance 1). Ordinal.
    /// </summary>
    public static bool IsOneEdit(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a.Length == b.Length) return IsOneSubstitution(a, b) || IsAdjacentSwap(a, b);
        if (Math.Abs(a.Length - b.Length) != 1) return false;

        string shorter = a.Length < b.Length ? a : b;
        string longer = a.Length < b.Length ? b : a;
        int i = 0;
        while (i < shorter.Length && shorter[i] == longer[i]) i++;
        return shorter.AsSpan(i).SequenceEqual(longer.AsSpan(i + 1));
    }

    /// <summary>True when <paramref name="a"/> becomes <paramref name="b"/> by swapping two adjacent characters ("uds" / "usd").</summary>
    public static bool IsAdjacentSwap(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a.Length != b.Length || a.Length < 2) return false;

        int i = 0;
        while (i < a.Length && a[i] == b[i]) i++;
        if (i >= a.Length - 1) return false;
        return a[i] == b[i + 1] && a[i + 1] == b[i] && a[i] != a[i + 1]
            && a.AsSpan(i + 2).SequenceEqual(b.AsSpan(i + 2));
    }

    private static bool IsOneSubstitution(string a, string b)
    {
        int differences = 0;
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i] && ++differences > 1) return false;
        }
        return differences == 1;
    }
}
