using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;

namespace xRateExt.Pages;

/// <summary>
/// Content of a form page whose <c>GetContent</c> failed: one "Something went wrong" line instead of an exception
/// thrown to the Command Palette host. Never throws (empty content as a last resort).
/// </summary>
internal static class ContentPageFallback
{
    /// <summary>Error content of a page; logs <paramref name="error"/> under <paramref name="page"/>.</summary>
    public static IContent[] Error(string page, Exception error, IPaletteTexts texts)
    {
        System.Diagnostics.Debug.WriteLine($"{page} content failed: {error?.Message}");
        try
        {
            return [new MarkdownContent(texts.CommandFailed)];
        }
#pragma warning disable CA1031 // Last resort: an empty page rather than an exception in the host.
        catch (Exception)
#pragma warning restore CA1031
        {
            return [];
        }
    }
}
