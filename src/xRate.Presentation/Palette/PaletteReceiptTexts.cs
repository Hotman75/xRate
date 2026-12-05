using xRate.Presentation.Conversions;

namespace xRate.Presentation.Palette;

/// <summary>
/// Receipt words taken from the palette texts (extension resw keys already used by the tags: RatesOf, TagFee,
/// TagCustomRate), so the extension receipt needs no new resource.
/// </summary>
public sealed class PaletteReceiptTexts : IConversionReceiptTexts
{
    private readonly IPaletteTexts _texts;

    public PaletteReceiptTexts(IPaletteTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        _texts = texts;
    }

    public string RatesOf(string date) => _texts.RatesOf(date);

    public string IncludingFee(string percent) => _texts.TagFee(percent);

    public string CustomRate => _texts.TagCustomRate;
}
