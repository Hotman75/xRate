using xRate.Core.Helpers;
using xRate.Core.Models;

namespace xRate.Presentation.Palette.Search;

/// <summary>
/// Marks a result shown at once from a stale cache while it is refreshed in the background: the first row carrying
/// the sync info gets a "Cached 3 h ago · updating…" tag (<see cref="IPaletteTexts.StaleRatesRefreshing"/>). Pure,
/// no I/O; the rows are returned as is when nothing is stale or the age is unknown.
/// </summary>
public static class StaleRatesMarker
{
    /// <param name="rows">Result rows of the query.</param>
    /// <param name="sync">Result whose sync state is shown (<see cref="PaletteRateSet.Sync"/>).</param>
    /// <param name="nowUtc">Clock of the age.</param>
    /// <param name="context">Culture and texts.</param>
    public static IReadOnlyList<PaletteRow> Apply(
        IReadOnlyList<PaletteRow> rows, ConversionResult? sync, DateTime nowUtc, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(context);

        if (TagOf(sync, nowUtc, context) is not { } tag) return rows;

        var result = new List<PaletteRow>(rows.Count);
        bool tagged = false;
        foreach (PaletteRow row in rows)
        {
            if (!tagged && row.WithSyncInfo)
            {
                result.Add(row with { Tags = [.. row.Tags, new PaletteTag(tag, PaletteTagTone.Warning)] });
                tagged = true;
            }
            else
            {
                result.Add(row);
            }
        }
        return result;
    }

    /// <summary>Tag text of a stale <paramref name="sync"/>; null when fresh, identity or of unknown age.</summary>
    public static string? TagOf(ConversionResult? sync, DateTime nowUtc, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (sync is null || sync.Source == RateSource.Identity) return null;
        if (sync.FetchedAtUtc is not { } fetchedAtUtc || !sync.IsStaleAt(nowUtc)) return null;

        string age = SyncStatusFormatter.FormatRelative(fetchedAtUtc, nowUtc, context.Culture, context.Texts.Sync);
        return context.Texts.StaleRatesRefreshing(age);
    }
}
