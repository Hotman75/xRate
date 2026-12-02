using System.Runtime.InteropServices;
using System.Text;

namespace xRate.Core.Currencies;

/// <summary>
/// <c>ucurr_getName</c> of the ICU shipped with Windows (<c>icu.dll</c>, Windows 10 1903 and later), by
/// <see cref="LibraryImportAttribute"/>: source-generated marshalling, compatible with AOT and trimming, no reflection.
/// Probe of docs/v2/PHASE8.md (Lot 0, T0.f).
/// </summary>
internal static partial class IcuCurrencyNative
{
    /// <summary><c>UCURR_LONG_NAME</c>: "US Dollar", "dollar des États-Unis".</summary>
    private const int LongNameStyle = 1;

    /// <summary><c>U_USING_DEFAULT_WARNING</c>: no name in the locale nor its parents, the code itself is returned.</summary>
    internal const int UsingDefaultWarning = -127;

    /// <summary>Longest locale accepted (ICU's <c>ULOC_FULLNAME_CAPACITY</c> is 157; tags here are short).</summary>
    private const int MaxLocaleLength = 64;

    // const UChar* ucurr_getName(const UChar* currency, const char* locale, UCurrNameStyle nameStyle,
    //                            UBool* isChoiceFormat, int32_t* len, UErrorCode* ec);
    // The returned pointer is ICU static data: never freed.
    [LibraryImport("icu.dll", EntryPoint = "ucurr_getName", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial IntPtr UcurrGetName(
        string currency, byte[] locale, int nameStyle, out sbyte isChoiceFormat, out int length, ref int errorCode);

    /// <summary>
    /// Long name of <paramref name="code"/> in <paramref name="locale"/> ("fr_FR", "zh_Hans"); null when ICU has no
    /// name (default warning, error, empty or equal to the code) or the locale is not a plain ASCII tag.
    /// </summary>
    /// <exception cref="DllNotFoundException">icu.dll is missing (Windows older than 1903).</exception>
    /// <exception cref="EntryPointNotFoundException">icu.dll without <c>ucurr_getName</c>.</exception>
    public static string? GetLongName(string code, string locale)
    {
        if (!IsPlainLocale(locale)) return null;

        byte[] localeBytes = new byte[locale.Length + 1];   // zero-terminated
        Encoding.ASCII.GetBytes(locale, localeBytes);

        int error = 0;
        IntPtr name = UcurrGetName(code, localeBytes, LongNameStyle, out _, out int length, ref error);
        if (name == IntPtr.Zero || error > 0 || error == UsingDefaultWarning || length <= 0) return null;

        string? value = Marshal.PtrToStringUni(name, length);
        return string.IsNullOrWhiteSpace(value) || string.Equals(value.Trim(), code, StringComparison.OrdinalIgnoreCase)
            ? null
            : value.Trim();
    }

    private static bool IsPlainLocale(string locale)
    {
        if (locale.Length is 0 or > MaxLocaleLength) return false;
        foreach (char c in locale)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c != '_') return false;
        }
        return true;
    }
}
