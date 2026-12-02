using xRate.Core.Currencies;

namespace xRate.Core.Tests.Currencies;

/// <summary>Noms de devises localisés par l'ICU de Windows (PHASE8 T10 ; sonde T0.f).</summary>
public class IcuCurrencyNameLocalizerTests
{
    private static CurrencyInfo Info(string code, string name, CurrencyKind kind = CurrencyKind.Fiat) =>
        new(CurrencyCode.Parse(code), name, kind, null);

    private static readonly CurrencyInfo Eur = Info("EUR", "Euro");
    private static readonly CurrencyInfo Usd = Info("USD", "United States Dollar");
    private static readonly CurrencyInfo Jpy = Info("JPY", "Japanese Yen");
    private static readonly CurrencyInfo Xau = Info("XAU", "Gold", CurrencyKind.Metal);
    private static readonly CurrencyInfo Btc = Info("BTC", "Bitcoin", CurrencyKind.Crypto);

    private readonly IcuCurrencyNameLocalizer _icu = new();

    [Theory]
    [InlineData("fr-FR", "EUR", "Euro")]
    [InlineData("fr-FR", "USD", "Dollar des États-Unis")]
    [InlineData("fr-FR", "JPY", "Yen japonais")]
    [InlineData("fr-FR", "XAU", "Or")]
    [InlineData("de-DE", "EUR", "Euro")]
    [InlineData("de-DE", "USD", "US-Dollar")]
    [InlineData("de-DE", "JPY", "Japanischer Yen")]
    [InlineData("de-DE", "XAU", "Unze Gold")]
    [InlineData("ja-JP", "EUR", "ユーロ")]
    [InlineData("ja-JP", "USD", "米ドル")]
    [InlineData("ja-JP", "JPY", "日本円")]
    [InlineData("ja-JP", "XAU", "金")]
    public void RealIcu_LocalizedNames(string language, string code, string expected)
    {
        var info = new[] { Eur, Usd, Jpy, Xau }.Single(c => c.Code.Value == code);

        Assert.Equal(expected, _icu.GetName(info, language));
        Assert.True(_icu.IsAvailable);
    }

    [Theory]
    [InlineData("fr_FR")]
    [InlineData("fr")]
    [InlineData(" fr-CH ")]
    public void RealIcu_TagVariants_Accepted(string language)
    {
        Assert.Equal("Yen japonais", _icu.GetName(Jpy, language));
    }

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("de-DE")]
    [InlineData("ja-JP")]
    [InlineData("zh-Hans")]
    public void RealIcu_CryptoWithoutName_FallsBackOnEnglish(string language)
    {
        Assert.Equal("Bitcoin", _icu.GetName(Btc, language));
    }

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("ja-JP")]
    public void RealIcu_LongOrCryptoCodes_NeverTruncatedToIso(string language)
    {
        // ucurr_getName reads only 3 letters: USDT must not come back as the US dollar.
        Assert.Equal("Tether", _icu.GetName(Info("USDT", "Tether", CurrencyKind.Crypto), language));
        Assert.Equal("USD Coin", _icu.GetName(Info("USDC", "USD Coin", CurrencyKind.Crypto), language));
        Assert.Equal("Tether", _icu.GetName(Info("USDT", "Tether"), language));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("en-US")]
    [InlineData("en")]
    [InlineData("en-GB")]
    public void EnglishOrBlank_CatalogNameUnchanged(string? language)
    {
        Assert.Equal("United States Dollar", _icu.GetName(Usd, language));
    }

    [Fact]
    public void InvalidTag_EnglishWithoutException()
    {
        Assert.Equal("Euro", _icu.GetName(Eur, "fr;FR\0"));
        Assert.Equal("Japanese Yen", _icu.GetName(Jpy, "not a tag"));
    }

    [Fact]
    public void Cache_OneLookupPerLanguageAndCode()
    {
        int calls = 0;
        var localizer = new IcuCurrencyNameLocalizer((code, locale) =>
        {
            calls++;
            return code == "EUR" ? "euro" : null;
        });

        Assert.Equal("Euro", localizer.GetName(Eur, "fr-FR"));
        Assert.Equal("Euro", localizer.GetName(Eur, "fr_FR"));
        Assert.Equal("Bitcoin", localizer.GetName(Btc, "fr-FR"));
        Assert.Equal("Bitcoin", localizer.GetName(Btc, "fr-FR"));
        Assert.Equal("Euro", localizer.GetName(Eur, "es-ES"));

        Assert.Equal(2, calls);   // (fr-FR, EUR), (es-ES, EUR); crypto codes never reach ICU
    }

    [Fact]
    public void LookupReceivesIcuLocale()
    {
        string? locale = null;
        var localizer = new IcuCurrencyNameLocalizer((_, l) => { locale = l; return null; });

        localizer.GetName(Eur, "zh-Hans");

        Assert.Equal("zh_Hans", locale);
    }

    [Fact]
    public void MissingIcu_EnglishFromThenOn_NeverThrows()
    {
        int calls = 0;
        var localizer = new IcuCurrencyNameLocalizer((_, _) =>
        {
            calls++;
            throw new DllNotFoundException("icu.dll");
        });

        Assert.Equal("Euro", localizer.GetName(Eur, "fr-FR"));
        Assert.False(localizer.IsAvailable);
        Assert.Equal("Japanese Yen", localizer.GetName(Jpy, "de-DE"));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void OtherFailure_EnglishForThatName_IcuStaysAvailable()
    {
        var localizer = new IcuCurrencyNameLocalizer((code, _) =>
            code == "EUR" ? throw new InvalidOperationException("boom") : "yen japonais");

        Assert.Equal("Euro", localizer.GetName(Eur, "fr-FR"));
        Assert.True(localizer.IsAvailable);
        Assert.Equal("Yen japonais", localizer.GetName(Jpy, "fr-FR"));
    }

    [Fact]
    public void Neutral_AlwaysEnglish()
    {
        Assert.Equal("Euro", NeutralCurrencyNameLocalizer.Instance.GetName(Eur, "fr-FR"));
        Assert.Equal("Japanese Yen", NeutralCurrencyNameLocalizer.Instance.GetName(Jpy, "ja-JP"));
    }
}
