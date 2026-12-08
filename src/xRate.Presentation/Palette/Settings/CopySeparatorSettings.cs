using xRate.Core.Settings;

namespace xRate.Presentation.Palette.Settings;

/// <summary>
/// "Decimal separator in copies" list of the extension settings form: its choices (value = name of
/// <see cref="CopyDecimalSeparator"/>, same order as the app's settings panel) and the toast after a save. Pure, no I/O.
/// </summary>
public static class CopySeparatorSettings
{
    /// <summary>Automatic, Period, Comma: localized title and card value of each.</summary>
    public static IReadOnlyList<(string Title, string Value)> Choices(IPaletteTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return
        [
            (texts.SettingsCopySeparatorAutomatic, SettingsSubmission.SeparatorValue(CopyDecimalSeparator.Automatic)),
            (texts.SettingsCopySeparatorPeriod, SettingsSubmission.SeparatorValue(CopyDecimalSeparator.Period)),
            (texts.SettingsCopySeparatorComma, SettingsSubmission.SeparatorValue(CopyDecimalSeparator.Comma)),
        ];
    }

    /// <summary>
    /// Separator to write after a submission: <paramref name="submitted"/> when it differs from <paramref name="shown"/>
    /// (value the card was built with, read from preferences.json); null when the field was absent or left unchanged, so
    /// that saving the pair alone never writes preferences.json for nothing (demo, unreadable file, newer schema) nor
    /// reports a separator failure.
    /// </summary>
    public static CopyDecimalSeparator? ToSave(CopyDecimalSeparator? submitted, CopyDecimalSeparator? shown) =>
        submitted is { } value && value != shown ? value : null;

    /// <summary>
    /// Toast after the whole form was saved: <paramref name="pairMessage"/> (toast of the default pair,
    /// <see cref="DefaultPairSaveRules.Message"/>) unless the separator could not be written
    /// (<paramref name="separator"/> Unavailable or Invalid): then "Couldn't save settings", except when the pair already
    /// reports that the favorites are full. Null <paramref name="separator"/>: not attempted (field absent).
    /// </summary>
    public static string Message(string pairMessage, SharedCopyFormatEditResult? separator, IPaletteTexts texts)
    {
        ArgumentNullException.ThrowIfNull(pairMessage);
        ArgumentNullException.ThrowIfNull(texts);
        bool failed = separator is SharedCopyFormatEditResult.Unavailable or SharedCopyFormatEditResult.Invalid;
        if (!failed) return pairMessage;
        return pairMessage == texts.FavoritesFull(AppPreferences.MaxFavorites) ? pairMessage : texts.SettingsSaveFailed;
    }
}
