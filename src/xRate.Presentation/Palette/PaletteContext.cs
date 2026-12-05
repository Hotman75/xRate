using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>
/// Everything the pure palette logic needs from the host (Command Palette extension), read once per query:
/// number culture (Windows culture), default pair from settings.json v1, localized texts.
/// </summary>
public sealed record PaletteContext(CultureInfo Culture, CurrencyCode DefaultSource, CurrencyCode DefaultTarget, IPaletteTexts Texts)
{
    private readonly CultureInfo? _copyCulture;

    /// <summary>
    /// Culture of the formatted copies ("Copy result", "Copy rate"): <see cref="Culture"/> with the decimal separator of
    /// preferences.json (<see cref="Formatting.CopyCulture.Resolve"/>); <see cref="Culture"/> when not set. Display,
    /// sentences, receipts and raw copies keep <see cref="Culture"/>.
    /// </summary>
    public CultureInfo CopyCulture
    {
        get => _copyCulture ?? Culture;
        init => _copyCulture = value;
    }
}
