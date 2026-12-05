using System.Collections.Generic;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Details;

namespace xRateExt.Items;

/// <summary>
/// Maps a <see cref="PaletteDetails"/> to the Command Palette Details pane: text entries, tag entries, separators and
/// the "Open in xRate" link. The hero image comes only from <see cref="IPairHeroProvider"/> (none by default).
/// </summary>
internal static class DetailsMapper
{
    /// <summary>Details pane of <paramref name="details"/>.</summary>
    public static Details Map(PaletteDetails details, IPairHeroProvider? heroes = null)
    {
        var metadata = new List<IDetailsElement>(details.Entries.Count + 2);
        foreach (PaletteDetailsEntry entry in details.Entries)
        {
            metadata.Add(entry.Kind switch
            {
                PaletteDetailsEntryKind.Tags => new DetailsElement { Key = entry.Key, Data = new DetailsTags { Tags = TagsOf(entry.Tags) } },
                PaletteDetailsEntryKind.Separator => new DetailsElement { Key = entry.Key, Data = new DetailsSeparator() },
                _ => new DetailsElement { Key = entry.Key, Data = new DetailsLink { Text = entry.Value } },
            });
        }

        if (details.Link is { } link)
        {
            metadata.Add(new DetailsElement { Key = string.Empty, Data = new DetailsLink { Link = link.Uri, Text = link.Text } });
        }

        var result = new Details
        {
            Title = details.Title,
            Body = details.Body,
            Metadata = metadata.ToArray(),
        };

        // Light and dark variants: the palette picks the one of the current theme.
        if (heroes?.TryGetHeroImage(details.From, details.To) is { Light.Length: > 0, Dark.Length: > 0 } hero)
        {
            result.HeroImage = new IconInfo(new IconData(hero.Light), new IconData(hero.Dark));
        }
        return result;
    }

    private static ITag[] TagsOf(IReadOnlyList<PaletteTag> tags)
    {
        var result = new ITag[tags.Count];
        for (int i = 0; i < tags.Count; i++) result[i] = TagPalette.ToTag(tags[i]);
        return result;
    }
}
