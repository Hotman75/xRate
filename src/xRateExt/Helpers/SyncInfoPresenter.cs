using System;
using System.Globalization;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Helpers;
using xRate.Core.Models;
using xRate.Core.Text;
using xRateExt.Text;

namespace xRateExt.Helpers;

/// <summary>
/// Builds the "last sync" decorations of the rate item: subtitle suffix and status tags.
/// Texts come from <see cref="ISyncTexts"/> (extension resources by default; English output is unchanged).
/// </summary>
internal static class SyncInfoPresenter
{
    /// <summary>
    /// " · Rates from 27/11 · 12 min ago", or " · synced 12 min ago" when the rates date is unknown.
    /// Empty for identity conversions or when nothing is known.
    /// </summary>
    public static string BuildSuffix(ConversionResult result, ISyncTexts? texts = null)
    {
        if (result.Source == RateSource.Identity) return string.Empty;

        texts ??= ResourceSyncTexts.Instance;
        string separator = texts.Separator;
        var culture = CultureInfo.CurrentCulture;
        string suffix = string.Empty;

        if (result.RatesDate is { } ratesDate)
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            suffix += $"{separator}{texts.RatesFrom(SyncStatusFormatter.FormatRatesDate(ratesDate, today, culture))}";
        }

        if (result.FetchedAtUtc is { } fetchedAtUtc)
        {
            string relative = SyncStatusFormatter.FormatRelative(fetchedAtUtc, DateTime.UtcNow, culture, texts);
            suffix += result.RatesDate.HasValue ? $"{separator}{relative}" : $"{separator}{texts.Synced(relative, capitalized: false)}";
        }

        return suffix;
    }

    /// <summary>"Offline" or "Update failed" tag; empty when the sync is fine or for identity conversions.</summary>
    public static ITag[] BuildTags(ConversionResult result, ISyncTexts? texts = null)
    {
        if (result.Source == RateSource.Identity) return [];

        texts ??= ResourceSyncTexts.Instance;
        return result.Status switch
        {
            SyncStatus.Offline => [new Tag(texts.Offline)],
            SyncStatus.Error => [new Tag(texts.UpdateFailed)],
            _ => []
        };
    }

    /// <summary>Joins a base subtitle with the sync suffix, without a leading separator when the base is empty.</summary>
    /// <param name="separator">Separator the suffix starts with (defaults to the resource one).</param>
    public static string AppendSuffix(string baseSubtitle, string suffix, string? separator = null)
    {
        if (string.IsNullOrEmpty(suffix)) return baseSubtitle;
        separator ??= ResourceSyncTexts.Instance.Separator;
        if (!string.IsNullOrEmpty(baseSubtitle)) return baseSubtitle + suffix;
        return suffix.StartsWith(separator, StringComparison.Ordinal) ? suffix[separator.Length..] : suffix;
    }
}
