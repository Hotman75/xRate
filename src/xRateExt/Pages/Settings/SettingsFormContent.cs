using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Currencies;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Settings;
using xRateExt.Commands;
using xRateExt.Hosting;

namespace xRateExt.Pages.Settings;

/// <summary>
/// Settings form (default pair of the palette: shown as resolved by <see cref="PaletteHost.ResolveDefaultPair"/>, saved
/// by <see cref="DefaultPairWriter"/> to preferences.json and settings.json v1, format unchanged). Choices from the localized
/// catalog (<see cref="SettingsChoices"/>), submission validated (<see cref="SettingsSubmission"/>). The decimal separator of
/// copies is saved to preferences.json after the pair (<see cref="PaletteHost.SharedCopyFormat"/>). The save runs in the
/// background (<see cref="SafeInvoke.RunInBackground"/>, the COM thread is never blocked) and its outcome is announced by
/// a toast (<see cref="StatusToast"/>); the form stays open (no navigation is possible from the background).
/// </summary>
internal sealed partial class SettingsFormContent : FormContent
{
    private readonly PaletteHost _host;
    private readonly DefaultPairWriter _writer;

    // Choices offered by the last card, used to validate the submission (a code outside them is refused).
    private volatile IReadOnlyList<SettingsChoice> _choices = [];

    // Separator the last card showed (read from preferences.json); null when the card has no such list. A submission
    // that leaves it unchanged writes nothing (see CopySeparatorSettings.ToSave).
    private readonly Lock _separatorGate = new();
    private CopyDecimalSeparator? _shownSeparator;

    public SettingsFormContent(PaletteHost host)
    {
        // No Reload here: it builds the Core services; the page reloads the card each time it opens (GetContent).
        _host = host;
        _writer = new DefaultPairWriter(host);
    }

    /// <summary>
    /// Rebuilds the card from the default pair the palette uses (<see cref="PaletteHost.ResolveDefaultPair"/>: source and
    /// first favorite of preferences.json, otherwise settings.json, otherwise the region) and the catalog. Never throws
    /// (v1 list as a last resort).
    /// </summary>
    public void Reload()
    {
        IPaletteTexts texts = _host.Texts;
        try
        {
            ResolvedDefaultPair pair = _host.ResolveDefaultPair();
            CurrencyCode from = pair.Source;
            CurrencyCode to = pair.Target;
            IReadOnlyList<SettingsChoice> choices = SettingsChoices.Build(_host.Catalog, from, to);

            CopyDecimalSeparator separator = _host.ReadCopyDecimalSeparator();

            _choices = choices;
            lock (_separatorGate) _shownSeparator = separator;
            TemplateJson = SettingsCardBuilder.Build(texts, choices, from.Value, to.Value, separator);
        }
#pragma warning disable CA1031 // Unreadable catalog or settings: built-in v1 list with the v1 defaults.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Settings form reload failed: {ex.Message}");
            var defaults = new UserSettings();
            IReadOnlyList<SettingsChoice> choices = SettingsChoices.Build(
                currencies: null, [ParseOrEmpty(defaults.DefaultFrom), ParseOrEmpty(defaults.DefaultTo)]);

            _choices = choices;
            lock (_separatorGate) _shownSeparator = null;
            TemplateJson = SettingsCardBuilder.Build(texts, choices, defaults.DefaultFrom, defaults.DefaultTo);
        }
    }

    public override ICommandResult SubmitForm(string inputs, string data) =>
        SafeInvoke.Run(() => Submit(inputs), _host.Texts, "Save settings");

    private ICommandResult Submit(string inputs)
    {
        IPaletteTexts texts = _host.Texts;
        SettingsSubmission submission = SettingsSubmission.Parse(inputs, _choices);
        if (!submission.IsValid) return Toast(submission.ErrorMessage(texts) ?? texts.SettingsSaveFailed, CommandResult.KeepOpen());

        // The COM thread is never blocked on the file. The form stays open (the SDK offers no
        // navigation from the background, so no GoHome after the save); the outcome is announced by a toast.
        CurrencyCode from = submission.DefaultFrom;
        CurrencyCode to = submission.DefaultTo;
        CopyDecimalSeparator? shown;
        lock (_separatorGate) shown = _shownSeparator;
        // Unchanged separator: nothing written, so no "Couldn't save settings" when preferences.json cannot be written.
        CopyDecimalSeparator? separator = CopySeparatorSettings.ToSave(submission.CopyDecimalSeparator, shown);
        return SafeInvoke.RunInBackground(
            async () =>
            {
                string pairMessage = await _writer.SaveAsync(from, to).ConfigureAwait(false);
                SharedCopyFormatEditResult? separatorResult = separator is { } value ? await SaveSeparatorAsync(value).ConfigureAwait(false) : null;
                return CopySeparatorSettings.Message(pairMessage, separatorResult, texts);
            },
            texts,
            "Save settings");
    }

    /// <summary>
    /// Writes the decimal separator of copies to preferences.json (after the pair, so that the pair keeps its v1 path);
    /// Unavailable on any failure. Never throws.
    /// </summary>
    private async Task<SharedCopyFormatEditResult> SaveSeparatorAsync(CopyDecimalSeparator separator)
    {
        try
        {
            return await _host.SharedCopyFormat.SetDecimalSeparatorAsync(separator).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Any failure is reported to the user as "Couldn't save settings".
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Copy separator save failed: {ex.Message}");
            return SharedCopyFormatEditResult.Unavailable;
        }
    }

    private static CommandResult Toast(string message, ICommandResult then) =>
        CommandResult.ShowToast(new ToastArgs { Message = message, Result = then });

    private static CurrencyCode ParseOrEmpty(string? text) => CurrencyCode.TryParse(text, out CurrencyCode code) ? code : default;
}
