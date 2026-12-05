using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Helpers;

namespace xRateExt.Items;

/// <summary>
/// Icon of a currency row, in order: the round flag (Assets\Round\{flag}.png) or the round token of metals and cryptos
/// (Assets\Tokens\{code}.png) when the file is shipped (rendered by tools/assets/Render-ExtIcons.ps1, same look as the
/// app); otherwise the former fallback: the emoji of metals and cryptos, the rectangular PNG flag, then the given glyph.
/// One icon per row: the title is never prefixed (the v1 page put the emoji in the title beside a glyph).
/// </summary>
/// <remarks>
/// One dictionary per process (code → emoji or flag path), one cache of round icons and one listing per asset folder,
/// built on first use, instead of a linear search and a <see cref="File.Exists(string)"/> per row. Codes outside the v1
/// list (KPW, XCG…) take their flag from <see cref="CurrencyMapper.GetFlagCode"/> when it is shipped; units without a flag
/// nor a token (XDR, CMD) keep the glyph.
/// </remarks>
internal static class CurrencyIconProvider
{
    private const string FlagsFolder = "Assets\\Flags";
    private const string RoundFolder = "Assets\\Round";
    private const string TokensFolder = "Assets\\Tokens";

    private static readonly Lazy<HashSet<string>> Shipped = new(() => ListFiles(FlagsFolder), LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<HashSet<string>> ShippedRound = new(() => ListFiles(RoundFolder), LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<HashSet<string>> ShippedTokens = new(() => ListFiles(TokensFolder), LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<Dictionary<string, Entry>> Entries = new(BuildEntries, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly ConcurrentDictionary<string, Entry> Others = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, RoundEntry> Rounds = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Icon and title (unchanged) of a row for the currency <paramref name="iso"/> (may be empty).</summary>
    public static (IconInfo Icon, string Title) Resolve(string? iso, string title, string fallbackGlyph)
    {
        if (string.IsNullOrEmpty(iso)) return (new IconInfo(fallbackGlyph), title);

        // Round flag or token first: the rectangular flags and the emoji are only a fallback when the file is missing.
        if (Rounds.GetOrAdd(iso, RoundEntryOf).RelativePath is { } round) return (IconHelpers.FromRelativePath(round), title);

        if (!Entries.Value.TryGetValue(iso, out Entry entry)) entry = Others.GetOrAdd(iso, OtherEntry);

        // Metals and cryptos: their emoji is the icon when no token is shipped; the title stays the plain text, so a row
        // never shows a glyph and an emoji side by side.
        if (entry.Emoji is { } emoji) return (new IconInfo(emoji), title);
        if (entry.FlagRelativePath is { } path) return (IconHelpers.FromRelativePath(path), title);
        return (new IconInfo(fallbackGlyph), title);
    }

    /// <summary>Round icon of a code: its round flag when shipped, otherwise its token when shipped, otherwise none.</summary>
    private static RoundEntry RoundEntryOf(string iso)
    {
        if (CurrencyMapper.GetFlagCode(iso) is { } flag)
        {
            string flagFile = $"{flag}.png";
            if (ShippedRound.Value.Contains(flagFile)) return new RoundEntry($"{RoundFolder}\\{flagFile}");
        }

        string tokenFile = $"{iso.ToLowerInvariant()}.png";
        return new RoundEntry(ShippedTokens.Value.Contains(tokenFile) ? $"{TokensFolder}\\{tokenFile}" : null);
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

    /// <summary>File names shipped in an asset folder (one listing); empty when the folder is missing or unreadable.</summary>
    private static HashSet<string> ListFiles(string relativeFolder)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relativeFolder);
            if (!Directory.Exists(folder)) return names;
            foreach (string file in Directory.EnumerateFiles(folder))
            {
                names.Add(Path.GetFileName(file));
            }
        }
#pragma warning disable CA1031 // Unreadable folder: the next fallback (glyph), as when a file is missing.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Listing of {relativeFolder} failed: {ex.Message}");
        }
        return names;
    }

    /// <summary>Emoji (metals, cryptos) or flag path of a currency; both null: the glyph.</summary>
    private readonly record struct Entry(string? Emoji, string? FlagRelativePath);

    /// <summary>Relative path of the round flag or token of a currency; null when neither is shipped.</summary>
    private readonly record struct RoundEntry(string? RelativePath);
}
