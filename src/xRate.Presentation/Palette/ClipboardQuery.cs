namespace xRate.Presentation.Palette;

/// <summary>
/// Clipboard text turned into a query of the "Convert clipboard" page (Lot E, E8), read by the shared parser like a typed
/// query: first non-empty line, trimmed, at most <see cref="MaxLength"/> characters. Pure.
/// </summary>
public static class ClipboardQuery
{
    /// <summary>Longest query kept (a pasted document is not a query).</summary>
    public const int MaxLength = 200;

    /// <summary>Query of <paramref name="clipboard"/>; null when it holds no text or only a long single block.</summary>
    public static string? Normalize(string? clipboard)
    {
        if (string.IsNullOrWhiteSpace(clipboard)) return null;

        foreach (string line in clipboard.Split('\n'))
        {
            string trimmed = line.Replace('\t', ' ').Trim();
            if (trimmed.Length == 0) continue;
            return trimmed.Length <= MaxLength ? trimmed : null;
        }
        return null;
    }
}
