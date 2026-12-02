using System;
using System.Globalization;
using Windows.Globalization.NumberFormatting;
using xRate.Core.Helpers;
using xRate.Presentation.Formatting;

namespace xRate.App.Controls;

/// <summary>
/// <c>NumberBox.NumberFormatter</c> of the app (phase 8 §2.8, T7): thin WinUI wrapper over
/// <see cref="CultureNumberText"/>. Numbers in the culture of the numbers (<see cref="UserCulture.Current"/>, set by
/// <c>StartupCulture</c>), not in the WinUI default <c>DecimalFormatter</c> (app language, refuses "1.5" in fr-FR,
/// rounds to 0.001). Both "1,5" and "1.5" read 1.5 in fr-FR; no rounding below 10 significant digits.
/// <c>partial</c>: the WinRT interfaces are projected by CsWinRT at build time (trimmed, no reflection).
/// </summary>
public sealed partial class CultureNumberFormatter : INumberFormatter2, INumberParser
{
    private readonly Func<CultureInfo> _culture;

    /// <param name="culture">Culture read on each call; <see cref="UserCulture.Current"/> by default.</param>
    public CultureNumberFormatter(Func<CultureInfo>? culture = null)
    {
        _culture = culture ?? (static () => UserCulture.Current);
    }

    // ---------- INumberFormatter2 ----------

    public string FormatDouble(double value) => CultureNumberText.Format(value, _culture());

    public string FormatInt(long value) => CultureNumberText.FormatInteger(value, _culture());

    public string FormatUInt(ulong value) =>
        value <= long.MaxValue ? CultureNumberText.FormatInteger((long)value, _culture()) : value.ToString("0", _culture());

    // ---------- INumberParser ----------

    public double? ParseDouble(string text) => CultureNumberText.Parse(text, _culture());

    public long? ParseInt(string text) =>
        CultureNumberText.Parse(text, _culture()) is { } value
            && value == Math.Truncate(value) && value >= long.MinValue && value <= long.MaxValue
            ? (long)value
            : null;

    public ulong? ParseUInt(string text) =>
        CultureNumberText.Parse(text, _culture()) is { } value
            && value == Math.Truncate(value) && value >= 0 && value <= ulong.MaxValue
            ? (ulong)value
            : null;
}
