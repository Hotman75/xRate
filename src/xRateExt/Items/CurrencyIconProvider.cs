using System;
using System.IO;
using System.Linq;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Helpers;

namespace xRateExt.Items;

/// <summary>
/// Icon of a currency row: the PNG flag when the file is shipped, otherwise the given glyph; metals and
/// cryptos have an emoji that is prefixed to the title (same logic as the v1 page).
/// </summary>
internal static class CurrencyIconProvider
{
    /// <summary>Icon and title of a row for the currency <paramref name="iso"/> (may be empty).</summary>
    public static (IconInfo Icon, string Title) Resolve(string? iso, string title, string fallbackGlyph)
    {
        IconInfo icon = new(fallbackGlyph);
        string finalTitle = title;

        if (!string.IsNullOrEmpty(iso))
        {
            var item = CurrencyMapper.SupportedCurrencies.FirstOrDefault(c =>
                string.Equals(c.IsoCode, iso, StringComparison.OrdinalIgnoreCase));

            if (item != null)
            {
                if (item.IsEmoji)
                {
                    finalTitle = $"{item.Emoji} {title}";
                }
                else
                {
                    string fileName = item.FlagPath.Split('/').Last();
                    string relativePath = $"Assets\\Flags\\{fileName}";
                    string fullPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relativePath);

                    if (File.Exists(fullPath))
                    {
                        icon = IconHelpers.FromRelativePath(relativePath);
                    }
                }
            }
        }

        return (icon, finalTitle);
    }
}
