using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>
/// Everything the pure palette logic needs from the host (Command Palette extension), read once per query:
/// number culture (Windows culture), default pair from settings.json v1, localized texts.
/// </summary>
public sealed record PaletteContext(CultureInfo Culture, CurrencyCode DefaultSource, CurrencyCode DefaultTarget, IPaletteTexts Texts);
