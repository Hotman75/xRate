using System;
using System.Globalization;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Settings;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Fees;
using xRateExt.Commands;
using xRateExt.Hosting;

namespace xRateExt.Pages.Fees;

/// <summary>
/// Fee form. Prefilled from preferences.json (<see cref="FeeChoices"/>), submission validated
/// (<see cref="FeeSubmission"/>), saved by the targeted editor of the Fees node (<see cref="ISharedFeeEditor"/>: only
/// that node is rewritten, unknown fields kept; a missing file is created from the initial preferences) in the
/// background (the COM thread is never
/// blocked), then confirmed or reported by a toast (<see cref="StatusToast"/>); the form stays open.
/// </summary>
internal sealed partial class FeesFormContent : FormContent
{
    private readonly PaletteHost _host;

    public FeesFormContent(PaletteHost host)
    {
        // No Reload here: it builds the Core services; the page reloads the card each time it opens (GetContent).
        _host = host;
    }

    /// <summary>Rebuilds the card from the current preferences. Never throws (no fee selected as a last resort).</summary>
    public void Reload()
    {
        IPaletteTexts texts = _host.Texts;
        CultureInfo culture = Culture();
        FeePreferences? fees = null;
        try
        {
            fees = _host.Preferences.ReadLatest().Fees;
        }
#pragma warning disable CA1031 // Unreadable preferences: empty form (the save reports "unavailable").
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Fees form reload failed: {ex.Message}");
        }

        TemplateJson = FeesCardBuilder.Build(
            texts, FeeChoices.Build(texts, culture), FeeChoices.Selected(fees).ToString(), FeeChoices.CustomPercentValue(fees));
    }

    public override ICommandResult SubmitForm(string inputs, string data) =>
        SafeInvoke.Run(() => Submit(inputs), _host.Texts, "Save fee");

    private ICommandResult Submit(string inputs)
    {
        IPaletteTexts texts = _host.Texts;
        FeeSubmission submission = FeeSubmission.Parse(inputs);
        if (!submission.IsValid) return Toast(submission.ErrorMessage(texts, Culture()) ?? texts.FeeSaveFailed, CommandResult.KeepOpen());

        // The COM thread is never blocked on preferences.json. The form stays open (the SDK offers no
        // navigation from the background, so no GoHome after the save); the outcome is announced by a toast.
        ISharedFeeEditor editor = _host.Services.SharedFees;
        return SafeInvoke.RunInBackground(
            async () => Message(await editor.SetAsync(submission.Preset, submission.CustomPercent).ConfigureAwait(false), submission),
            texts,
            "Save fee");
    }

    /// <summary>Toast text of the outcome of a fee save.</summary>
    private string Message(SharedFeeEditResult outcome, FeeSubmission submission)
    {
        IPaletteTexts texts = _host.Texts;
        return outcome switch
        {
            SharedFeeEditResult.Saved or SharedFeeEditResult.Unchanged => texts.FeeSaved,
            SharedFeeEditResult.InvalidPercent =>
                new FeeSubmission(FeeSubmissionStatus.InvalidPercent, submission.Preset, submission.CustomPercent).ErrorMessage(texts, Culture())
                    ?? texts.FeeSaveFailed,
            SharedFeeEditResult.Unavailable => texts.FeeUnavailable,
            _ => texts.FeeSaveFailed,
        };
    }

    private CultureInfo Culture()
    {
        try
        {
            return _host.CreateContext().Culture;
        }
#pragma warning disable CA1031 // Formatting culture only.
        catch (Exception)
#pragma warning restore CA1031
        {
            return CultureInfo.CurrentCulture;
        }
    }

    private static CommandResult Toast(string message, ICommandResult then) =>
        CommandResult.ShowToast(new ToastArgs { Message = message, Result = then });
}
