using System;
using System.Globalization;
using xRateExt.Helpers;

namespace xRateExt.Text;

/// <summary>Resource lookup with <c>{0}</c> arguments and an English fallback, shared by the Resource*Texts.</summary>
internal static class ResourceFormat
{
    /// <summary>
    /// Template of <paramref name="key"/> with <paramref name="args"/>; <paramref name="english"/> when the key is
    /// missing or the template is malformed.
    /// </summary>
    public static string Get(string key, Func<string> english, params string[] args)
    {
        string template = Loc.Get(key, string.Empty);
        if (string.IsNullOrEmpty(template)) return english();

        try
        {
            return string.Format(CultureInfo.CurrentCulture, template, args);
        }
        catch (FormatException)
        {
            return english();
        }
    }
}
