using System;
using System.Collections.Generic;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Currencies;
using xRate.Core.Services;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Settings;
using xRateExt.Commands;
using xRateExt.Hosting;

namespace xRateExt.Pages.Settings;

/// <summary>
/// Settings form (default pair of settings.json v1, format unchanged). Phase 11 (V1, V2): choices from the localized
/// catalog (<see cref="SettingsChoices"/>), submission validated (<see cref="SettingsSubmission"/>). The save runs in the
/// background (<see cref="SafeInvoke.RunInBackground"/>, the COM thread is never blocked) and its outcome is announced by
/// a toast (<see cref="StatusToast"/>); the form stays open (no navigation is possible from the background).
/// </summary>
internal sealed partial class SettingsFormContent : FormContent
{
    private readonly PaletteHost _host;

    // Choices offered by the last card, used to validate the submission (a code outside them is refused).
    private volatile IReadOnlyList<SettingsChoice> _choices = [];

    public SettingsFormContent(PaletteHost host)
    {
        // No Reload here: it builds the Core services; the page reloads the card each time it opens (GetContent).
        _host = host;
    }

    /// <summary>Rebuilds the card from the current settings.json and catalog. Never throws (v1 list as a last resort).</summary>
    public void Reload()
    {
        IPaletteTexts texts = _host.Texts;
        try
        {
            UserSettings settings = _host.ReadSettings();
            CurrencyCode from = ParseOrEmpty(settings.DefaultFrom);
            CurrencyCode to = ParseOrEmpty(settings.DefaultTo);
            IReadOnlyList<SettingsChoice> choices = SettingsChoices.Build(_host.Catalog, from, to);

            _choices = choices;
            TemplateJson = SettingsCardBuilder.Build(texts, choices, settings.DefaultFrom, settings.DefaultTo);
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

        // Phase 11 review: the COM thread is never blocked on the file. The form stays open (the SDK offers no
        // navigation from the background, so no GoHome after the save); the outcome is announced by a toast.
        CurrencyCode from = submission.DefaultFrom;
        CurrencyCode to = submission.DefaultTo;
        return SafeInvoke.RunInBackground(
            async () => await _host.SaveDefaultPairAsync(from, to).ConfigureAwait(false) ? texts.SettingsSaved : texts.SettingsSaveFailed,
            texts,
            "Save settings");
    }

    private static CommandResult Toast(string message, ICommandResult then) =>
        CommandResult.ShowToast(new ToastArgs { Message = message, Result = then });

    private static CurrencyCode ParseOrEmpty(string? text) => CurrencyCode.TryParse(text, out CurrencyCode code) ? code : default;
}
