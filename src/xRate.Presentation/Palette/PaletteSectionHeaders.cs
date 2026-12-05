namespace xRate.Presentation.Palette;

/// <summary>
/// Section headers of a list of rows: a header before each run of rows whose <see cref="PaletteRow.Section"/> differs
/// from the previous row's and is not empty. No header before untitled rows, none repeated inside a run, none after
/// the last row. Pure.
/// </summary>
public static class PaletteSectionHeaders
{
    /// <summary>
    /// For each row of <paramref name="rows"/> (same order and count), the header to show just before it, or null.
    /// </summary>
    public static IReadOnlyList<string?> Before(IReadOnlyList<PaletteRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var headers = new string?[rows.Count];
        string current = string.Empty;
        for (int i = 0; i < rows.Count; i++)
        {
            string section = rows[i].Section ?? string.Empty;
            if (string.Equals(section, current, StringComparison.Ordinal)) continue;
            if (section.Length > 0) headers[i] = section;
            current = section;
        }
        return headers;
    }
}
