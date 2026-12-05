using System;
using System.Collections.Generic;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Details;

namespace xRateExt.Items;

/// <summary>
/// Maps a <see cref="PaletteDetails"/> to the Command Palette Details pane: text entries, tag entries, separators, the
/// buttons (History, Swap currencies, Create alert) and the "Open in xRate" link. The hero chart comes only from <see cref="IPairHeroProvider"/> (none by default), as a full-width body image (<see cref="HeroMarkdown"/>).
/// </summary>
internal static class DetailsMapper
{
    /// <summary>Details pane of <paramref name="details"/>.</summary>
    public static Details Map(PaletteDetails details, IPairHeroProvider? heroes = null) => Map(details, heroes, commands: null);

    /// <summary>
    /// Details pane of <paramref name="details"/>, with its buttons (<see cref="PaletteDetails.Actions"/>) turned into
    /// commands by <paramref name="commands"/> (the factory of the page, so that "Swap currencies" replaces its query);
    /// null: no buttons. A host without <see cref="IDetailsCommands"/> support ignores them.
    /// </summary>
    public static Details Map(PaletteDetails details, IPairHeroProvider? heroes, Func<PaletteAction, ICommand>? commands)
    {
        var metadata = new List<IDetailsElement>(details.Entries.Count + 3);
        foreach (PaletteDetailsEntry entry in details.Entries)
        {
            metadata.Add(entry.Kind switch
            {
                PaletteDetailsEntryKind.Tags => new DetailsElement { Key = entry.Key, Data = new DetailsTags { Tags = TagsOf(entry.Tags) } },
                PaletteDetailsEntryKind.Separator => new DetailsElement { Key = entry.Key, Data = new DetailsSeparator() },
                _ => new DetailsElement { Key = entry.Key, Data = new DetailsLink { Text = entry.Value } },
            });
        }

        if (commands is not null && details.Actions.Count > 0)
        {
            var buttons = new ICommand[details.Actions.Count];
            for (int i = 0; i < buttons.Length; i++) buttons[i] = commands(details.Actions[i]);
            metadata.Add(new DetailsElement { Key = string.Empty, Data = new DetailsCommands { Commands = buttons } });
        }

        if (details.Link is { } link)
        {
            metadata.Add(new DetailsElement { Key = string.Empty, Data = new DetailsLink { Link = link.Uri, Text = link.Text } });
        }

        // Hero chart as a body image (HeroMarkdown): Details.HeroImage is drawn as a 64 px icon, too small for a chart.
        string body = heroes?.TryGetHeroImage(details.From, details.To) is { Light.Length: > 0, Dark.Length: > 0 } hero
            ? HeroMarkdown.Append(details.Body, hero, $"{details.From.Value} → {details.To.Value}")
            : details.Body;
        return new Details
        {
            Title = details.Title,
            Body = body,
            Metadata = metadata.ToArray(),
        };
    }

    private static ITag[] TagsOf(IReadOnlyList<PaletteTag> tags)
    {
        var result = new ITag[tags.Count];
        for (int i = 0; i < tags.Count; i++) result[i] = TagPalette.ToTag(tags[i]);
        return result;
    }
}
