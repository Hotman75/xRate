using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Helpers;

namespace xRateExt.Items;

/// <summary>
/// Icon of a currency row: the PNG flag when the file is shipped, the emoji of metals and cryptos, otherwise the given
/// glyph. One icon per row: the title is never prefixed (the v1 page put the emoji in the title beside a glyph).
/// </summary>
/// <remarks>
/// One dictionary per process (code → emoji or flag path) and one listing of Assets\Flags, built on first
/// use, instead of a linear search and a <see cref="File.Exists(string)"/> per row. Codes outside the v1 list (KPW, XCG…)
/// take their flag from <see cref="CurrencyMapper.GetFlagCode"/> when it is shipped; units without a flag (XDR, CMD) keep
/// the glyph.
/// </remarks>
internal static class CurrencyIconProvider
{
    private const string FlagsFolder = "Assets\\Flags";

    private static readonly Lazy<HashSet<string>> Shipped = new(ShippedFlags, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<Dictionary<string, Entry>> Entries = new(BuildEntries, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly ConcurrentDictionary<string, Entry> Others = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Icon and title (unchanged) of a row for the currency <paramref name="iso"/> (may be empty).</summary>
    public static (IconInfo Icon, string Title) Resolve(string? iso, string title, string fallbackGlyph)
    {
        if (string.IsNullOrEmpty(iso)) return (new IconInfo(fallbackGlyph), title);
        if (!Entries.Value.TryGetValue(iso, out Entry entry)) entry = Others.GetOrAdd(iso, OtherEntry);

        // Metals and cryptos: their emoji is the icon (no image asset for them); the title stays the plain text, so a row
        // never shows a glyph and an emoji side by side.
        if (entry.Emoji is { } emoji) return (new IconInfo(emoji), title);
        if (entry.FlagRelativePath is { } path) return (IconHelpers.FromRelativePath(path), title);
        return (new IconInfo(fallbackGlyph), title);
    }

    /// <summary>Entry of each v1 currency: its emoji, or the relative path of its flag when the file is shipped.</summary>
    private static Dictionary<string, Entry> BuildEntries()
    {
        HashSet<string> shipped = Shipped.Value;
        var entries = new Dictionary<string, Entry>(CurrencyMapper.SupportedCurrencies.Count, StringComparer.OrdinalIgnoreCase);

        foreach (CurrencyItem item in CurrencyMapper.SupportedCurrencies)
        {
            if (entries.ContainsKey(item.IsoCode)) continue; // first match wins, as the former linear search

            if (item.IsEmoji)
            {
                entries[item.IsoCode] = new Entry(item.Emoji, null);
                continue;
            }

            string fileName = item.FlagPath[(item.FlagPath.LastIndexOf('/') + 1)..];
            entries[item.IsoCode] = new Entry(null, shipped.Contains(fileName) ? $"{FlagsFolder}\\{fileName}" : null);
        }
        return entries;
    }

    /// <summary>Entry of a code outside the v1 list: its flag (<see cref="CurrencyMapper.GetFlagCode"/>) when shipped.</summary>
    private static Entry OtherEntry(string iso)
    {
        string? flag = CurrencyMapper.GetFlagCode(iso);
        if (flag is null) return default;
        string fileName = $"{flag}.png";
        return new Entry(null, Shipped.Value.Contains(fileName) ? $"{FlagsFolder}\\{fileName}" : null);
    }

    /// <summary>File names of the flags shipped with the extension (one listing); empty when the folder is unreadable.</summary>
    private static HashSet<string> ShippedFlags()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, FlagsFolder);
            if (!Directory.Exists(folder)) return names;
            foreach (string file in Directory.EnumerateFiles(folder))
            {
                names.Add(Path.GetFileName(file));
            }
        }
#pragma warning disable CA1031 // Unreadable folder: glyphs instead of flags, as when a file is missing.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Flags listing failed: {ex.Message}");
        }
        return names;
    }

    /// <summary>Emoji (metals, cryptos) or flag path of a currency; both null: the glyph.</summary>
    private readonly record struct Entry(string? Emoji, string? FlagRelativePath);
}
