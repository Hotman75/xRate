using System.Globalization;

namespace xRate.Presentation.Text.Resources;

/// <summary>
/// Lookup of a resw template with its English fallback: a missing or empty key, or a malformed template, gives the
/// English text; never an exception nor a key shown to the user (docs/v2/PHASE8.md §2.1).
/// </summary>
public sealed class ResourceTextFormatter(IStringSource source, Func<CultureInfo> culture)
{
    private readonly IStringSource _source = source ?? throw new ArgumentNullException(nameof(source));
    private readonly Func<CultureInfo> _culture = culture ?? throw new ArgumentNullException(nameof(culture));

    /// <summary>Language of the source (plural rule).</summary>
    public string LanguageTag => _source.LanguageTag;

    /// <summary>Culture of the numbers put into the templates (counts).</summary>
    public CultureInfo Culture => _culture();

    /// <summary>Text of <paramref name="key"/>, or <paramref name="english"/> when missing.</summary>
    public string Get(string key, string english)
    {
        string? value = Find(key);
        return string.IsNullOrEmpty(value) ? english : value;
    }

    /// <summary>
    /// Template of <paramref name="key"/> filled with <paramref name="args"/> (<c>{0}</c>, <c>{1}</c>…);
    /// <paramref name="english"/> when the key is missing or the template is malformed.
    /// </summary>
    public string Format(string key, Func<string> english, params string[] args)
    {
        ArgumentNullException.ThrowIfNull(english);
        string? template = Find(key);
        if (string.IsNullOrEmpty(template)) return english();

        try
        {
            return string.Format(_culture(), template, args);
        }
        catch (FormatException)
        {
            return english();
        }
    }

    /// <summary>
    /// <c>key_One</c> or <c>key_Other</c> (see <see cref="PluralRule"/>) filled with <paramref name="count"/> as
    /// <c>{0}</c>; <paramref name="english"/> when that variant is missing or malformed.
    /// </summary>
    public string Plural(string key, int count, Func<string> english)
    {
        string variant = PluralRule.IsOne(count, _source.LanguageTag) ? "_One" : "_Other";
        return Format(key + variant, english, Count(count));
    }

    /// <summary><paramref name="count"/> in the culture of the texts.</summary>
    public string Count(int count) => count.ToString(_culture());

    private string? Find(string key)
    {
        try
        {
            return _source.Find(key);
        }
#pragma warning disable CA1031 // A failing source falls back to English, never breaks the interface.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }
}
