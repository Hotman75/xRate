using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Text;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Text.Resources;

/// <summary>
/// <see cref="IAppTexts"/> read from the resw files (docs/v2/PHASE8.md §3). Key = member name, arguments <c>{0}</c>,
/// <c>{1}</c>… in the member's parameter order; enum values <c>Member_Value</c>; plurals <c>Member_One</c> /
/// <c>Member_Other</c>. Any missing key or malformed template falls back to the fallback texts
/// (<see cref="EnglishAppTexts"/> by default). Brand and proper names (xRate, Visa, Mastercard) stay in the code.
/// Members are split by domain in the partial files (<c>.Board</c>, <c>.Favorites</c>, <c>.Chart</c>,
/// <c>.Alerts</c>, <c>.Shell</c>, <c>.Conversions</c>).
/// </summary>
/// <param name="source">Localized strings.</param>
/// <param name="fallback">Texts used for a missing key; English by default.</param>
/// <param name="culture">Culture of the counts and of the dates composed here; <see cref="UserCulture.Current"/> by default.</param>
public sealed partial class ResourceAppTexts(IStringSource source, IAppTexts? fallback = null, Func<CultureInfo>? culture = null)
    : IAppTexts
{
    private readonly IStringSource _source = source ?? throw new ArgumentNullException(nameof(source));
    private readonly Func<CultureInfo> _culture = culture ?? DefaultCulture;
    private readonly IAppTexts _english = fallback ?? EnglishAppTexts.Instance;
    private readonly ResourceTextFormatter _text = new(source, culture ?? DefaultCulture);
    private ISyncTexts? _sync;

    /// <summary>Sync texts of the same source (keys <c>Sync*</c>), falling back to the fallback's sync texts.</summary>
    public ISyncTexts Sync => _sync ??= new ResourceSyncTexts(_source, _english.Sync, _culture);

    /// <summary>BCP-47 tag of the strings (<see cref="IStringSource.LanguageTag"/>), e.g. for the currency names.</summary>
    public string LanguageTag => _source.LanguageTag;

    private ResourceTextFormatter Text => _text;

    /// <summary><paramref name="value"/> in the culture of the texts.</summary>
    private string Number(int value) => _text.Count(value);

    private static CultureInfo DefaultCulture() => UserCulture.Current;
}
