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
/// app); otherwise the emoji of metals and cryptos, then the given glyph. The rectangular PNG flags are no longer shipped:
/// every catalog code has a round icon (ExtensionIconAssetsTests), other codes keep the glyph.
/// One icon per row: the title is never prefixed (the v1 page put the emoji in the title beside a glyph).
/// </summary>
/// <remarks>
/// One dictionary per process (code → emoji), one cache of round icons and one listing per asset folder, built on first
/// use, instead of a linear search and a <see cref="File.Exists(string)"/> per row. Codes outside the v1 list (KPW,
/// XCG…) take their round flag from <see cref="CurrencyMapper.GetFlagCode"/> when it is shipped; units without a flag nor
/// a token (XDR, CMD) keep the glyph.
/// </remarks>
internal static class CurrencyIconProvider
{
    private const string RoundFolder = "Assets\\Round";
    private const string TokensFolder = "Assets\\Tokens";

    private static readonly Lazy<HashSet<string>> ShippedRound = new(() => ListFiles(RoundFolder), LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<HashSet<string>> ShippedTokens = new(() => ListFiles(TokensFolder), LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<Dictionary<string, string>> Emojis = new(BuildEmojis, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly ConcurrentDictionary<string, RoundEntry> Rounds = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Icon and title (unchanged) of a row for the currency <paramref name="iso"/> (may be empty).</summary>
    public static (IconInfo Icon, string Title) Resolve(string? iso, string title, string fallbackGlyph)
    {
        if (string.IsNullOrEmpty(iso)) return (new IconInfo(fallbackGlyph), title);

        // Round flag or token first: the emoji is only a fallback when the file is missing.
        if (Rounds.GetOrAdd(iso, RoundEntryOf).RelativePath is { } round) return (IconHelpers.FromRelativePath(round), title);

        // Metals and cryptos: their emoji is the icon when no token is shipped; the title stays the plain text, so a row
        // never shows a glyph and an emoji side by side.
        if (Emojis.Value.TryGetValue(iso, out string? emoji)) return (new IconInfo(emoji), title);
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

    /// <summary>Emoji of each v1 metal and crypto (first match wins, as the former linear search).</summary>
    private static Dictionary<string, string> BuildEmojis()
    {
        var emojis = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (CurrencyItem item in CurrencyMapper.SupportedCurrencies)
        {
            if (item.IsEmoji && item.Emoji is { } emoji) emojis.TryAdd(item.IsoCode, emoji);
        }
        return emojis;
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

    /// <summary>Relative path of the round flag or token of a currency; null when neither is shipped.</summary>
    private readonly record struct RoundEntry(string? RelativePath);
}
