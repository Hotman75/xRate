using System;
using Microsoft.Windows.ApplicationModel.Resources;

namespace xRateExt.Helpers;

/// <summary>
/// Localized strings of the extension (MRT Core, <c>Strings/&lt;lang&gt;/Resources.resw</c>), ported from
/// prototypes/LocProto without its debug suffixes. Language: <see cref="ExtensionLanguage.Tag"/> (language chosen in the
/// app, phase 11 V10; Debug builds: <c>lang-override.txt</c> first), otherwise the Windows display language.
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
        string? language = ExtensionLanguage.Tag;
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
}
