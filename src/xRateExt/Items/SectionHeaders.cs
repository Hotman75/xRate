using System;
using System.Collections.Generic;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;

namespace xRateExt.Items;

/// <summary>
/// Section headers of a list: a titled <see cref="Separator"/> item before each run of rows of the same non-empty
/// section (<see cref="PaletteSectionHeaders"/>). The items keep an empty <see cref="ListItem.Section"/>, so a host
/// that groups by section does not show each header twice.
/// </summary>
internal static class SectionHeaders
{
    /// <summary>Items of <paramref name="rows"/> (built by <paramref name="create"/>, in order) with their section headers.</summary>
    public static IListItem[] Build(IReadOnlyList<PaletteRow> rows, Func<PaletteRow, IListItem> create)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(create);

        IReadOnlyList<string?> headers = PaletteSectionHeaders.Before(rows);
        var items = new List<IListItem>(rows.Count + 4);
        for (int i = 0; i < rows.Count; i++)
        {
            if (headers[i] is { } header) items.Add(new Separator(header));

            IListItem item = create(rows[i]);
            if (item is ListItem listItem && !string.IsNullOrEmpty(listItem.Section)) listItem.Section = string.Empty;
            items.Add(item);
        }
        return items.ToArray();
    }
}
