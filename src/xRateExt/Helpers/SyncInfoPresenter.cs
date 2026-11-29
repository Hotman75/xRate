using System;
using System.Globalization;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Helpers;
using xRate.Core.Models;

namespace xRateExt.Helpers;

/// <summary>
/// Builds the "last sync" decorations of the rate item: subtitle suffix and status tags.
/// </summary>
internal static class SyncInfoPresenter
{
    private const string Separator = " · ";

    /// <summary>
    /// " · Rates from 27/11 · 12 min ago", or " · synced 12 min ago" when the rates date is unknown.
    /// Empty for identity conversions or when nothing is known.
    /// </summary>
    public static string BuildSuffix(ConversionResult result)
    {
        if (result.Source == RateSource.Identity) return string.Empty;

        var culture = CultureInfo.CurrentCulture;
        string suffix = string.Empty;

        if (result.RatesDate is { } ratesDate)
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            suffix += $"{Separator}Rates from {SyncStatusFormatter.FormatRatesDate(ratesDate, today, culture)}";
        }

        if (result.FetchedAtUtc is { } fetchedAtUtc)
        {
            string relative = SyncStatusFormatter.FormatRelative(fetchedAtUtc, DateTime.UtcNow, culture);
            suffix += result.RatesDate.HasValue ? $"{Separator}{relative}" : $"{Separator}synced {relative}";
        }

        return suffix;
    }

    /// <summary>"Offline" or "Update failed" tag; empty when the sync is fine or for identity conversions.</summary>
    public static ITag[] BuildTags(ConversionResult result)
    {
        if (result.Source == RateSource.Identity) return [];

        return result.Status switch
        {
            SyncStatus.Offline => [new Tag("Offline")],
            SyncStatus.Error => [new Tag("Update failed")],
            _ => []
        };
    }

    /// <summary>Joins a base subtitle with the sync suffix, without a leading separator when the base is empty.</summary>
    public static string AppendSuffix(string baseSubtitle, string suffix)
    {
        if (string.IsNullOrEmpty(suffix)) return baseSubtitle;
        return string.IsNullOrEmpty(baseSubtitle) ? suffix[Separator.Length..] : baseSubtitle + suffix;
    }
}
