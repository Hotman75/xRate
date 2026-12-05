using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Conversions;

/// <summary>Receipt words taken from the app texts (existing resw keys: RatesOf, IncludingFee, CustomRateTag).</summary>
public sealed class AppConversionReceiptTexts : IConversionReceiptTexts
{
    private readonly IAppTexts _texts;

    public AppConversionReceiptTexts(IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        _texts = texts;
    }

    public string RatesOf(string date) => _texts.RatesOf(date);

    public string IncludingFee(string percent) => _texts.IncludingFee(percent);

    public string CustomRate => _texts.CustomRateTag;
}
