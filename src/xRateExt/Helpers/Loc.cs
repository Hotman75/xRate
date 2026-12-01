using System;
using System.IO;
using Microsoft.Windows.ApplicationModel.Resources;
using xRate.Core.Helpers;

namespace xRateExt.Helpers;

/// <summary>
/// Localized strings of the extension (MRT Core, <c>Strings/&lt;lang&gt;/Resources.resw</c>), ported from
/// prototypes/LocProto without its debug suffixes. Language: Windows display language; Debug builds only also read
/// <c>lang-override.txt</c> in the shared folder (one BCP-47 tag, test aid kept from the prototype, never in Release).
/// Lookup failures (missing key, no resources.pri outside a package) return the fallback, never throw.
/// </summary>
internal static class Loc
{
    private static readonly Lazy<Func<string, string?>> _lookup = new(Create);

    /// <summary>String of <paramref name="key"/>, or <paramref name="key"/> itself when not found.</summary>
    public static string Get(string key) => Get(key, key);

    /// <summary>String of <paramref name="key"/>, or <paramref name="fallback"/> when not found.</summary>
    public static string Get(string key, string fallback)
    {
        try
        {
            string? value = _lookup.Value(key);
            return string.IsNullOrEmpty(value) ? fallback : value;
        }
#pragma warning disable CA1031 // Any MRT failure falls back to the given text.
        catch (Exception)
#pragma warning restore CA1031
        {
            return fallback;
        }
    }

    private static Func<string, string?> Create()
    {
        string? language = ReadOverride();
        if (string.IsNullOrEmpty(language))
        {
            var loader = new ResourceLoader();
            return key => loader.GetString(key);
        }

        var manager = new ResourceManager();
        var context = manager.CreateResourceContext();
        context.QualifierValues["Language"] = language;
        var map = manager.MainResourceMap.GetSubtree("Resources");
        return key => map.TryGetValue(key, context)?.ValueAsString;
    }

    private static string? ReadOverride()
    {
#if DEBUG
        try
        {
            string path = Path.Combine(PathHelper.GetAppDataFolder(), "lang-override.txt");
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
#pragma warning disable CA1031 // Unreadable override: Windows language.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
#else
        return null;
#endif
    }
}
