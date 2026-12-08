using xRate.Core.Parsing;
using xRate.Core.Settings;
using xRate.Presentation.Conversions;

namespace xRate.Presentation.Text.Resources;

/// <summary>Fees and custom rates, past dates, clipboard shortcut and conversion history.</summary>
public sealed partial class ResourceAppTexts
{
    public string FeesAndCustomRates => Text.Get(nameof(FeesAndCustomRates), _english.FeesAndCustomRates);

    public string FeesHeader => Text.Get(nameof(FeesHeader), _english.FeesHeader);

    public string Fee => Text.Get(nameof(Fee), _english.Fee);

    public string FeePresetLabel => Text.Get(nameof(FeePresetLabel), _english.FeePresetLabel);

    /// <summary>None, Bank and Custom from the resw; Visa and Mastercard are brand names kept in the code.</summary>
    public string FeePresetName(FeePreset preset) => preset switch
    {
        FeePreset.Visa or FeePreset.Mastercard => _english.FeePresetName(preset),
        FeePreset.Bank => Text.Get("FeePresetName_Bank", _english.FeePresetName(preset)),
        FeePreset.Custom => Text.Get("FeePresetName_Custom", _english.FeePresetName(preset)),
        _ => Text.Get("FeePresetName_None", _english.FeePresetName(preset)),
    };

    public string FeeHint => Text.Get(nameof(FeeHint), _english.FeeHint);

    public string BankCheckHeader => Text.Get(nameof(BankCheckHeader), _english.BankCheckHeader);

    public string BankCheckPaid => Text.Get(nameof(BankCheckPaid), _english.BankCheckPaid);

    public string BankCheckReceived => Text.Get(nameof(BankCheckReceived), _english.BankCheckReceived);

    public string BankCheckHint => Text.Get(nameof(BankCheckHint), _english.BankCheckHint);

    public string BankCheckNoRate => Text.Get(nameof(BankCheckNoRate), _english.BankCheckNoRate);

    public string BankCheckApply => Text.Get(nameof(BankCheckApply), _english.BankCheckApply);

    public string BankCheckRate(string rate, string gap) =>
        Text.Format(nameof(BankCheckRate), () => _english.BankCheckRate(rate, gap), rate, gap);

    public string BankCheckBelowMarket(string percent) =>
        Text.Format(nameof(BankCheckBelowMarket), () => _english.BankCheckBelowMarket(percent), percent);

    public string BankCheckAboveMarket(string percent) =>
        Text.Format(nameof(BankCheckAboveMarket), () => _english.BankCheckAboveMarket(percent), percent);

    public string BankCheckAtMarket => Text.Get(nameof(BankCheckAtMarket), _english.BankCheckAtMarket);

    public string BankCheckMarket(string rate) =>
        Text.Format(nameof(BankCheckMarket), () => _english.BankCheckMarket(rate), rate);

    public string BankCheckCost(string amount) =>
        Text.Format(nameof(BankCheckCost), () => _english.BankCheckCost(amount), amount);

    public string BankCheckSaving(string amount) =>
        Text.Format(nameof(BankCheckSaving), () => _english.BankCheckSaving(amount), amount);

    public string FeePill(string percent) => Text.Format(nameof(FeePill), () => _english.FeePill(percent), percent);

    public string IncludingFee(string percent) =>
        Text.Format(nameof(IncludingFee), () => _english.IncludingFee(percent), percent);

    public string SetCustomRate => Text.Get(nameof(SetCustomRate), _english.SetCustomRate);

    public string UseMarketRate => Text.Get(nameof(UseMarketRate), _english.UseMarketRate);

    public string CustomRateTag => Text.Get(nameof(CustomRateTag), _english.CustomRateTag);

    public string ConvertAtPastDate => Text.Get(nameof(ConvertAtPastDate), _english.ConvertAtPastDate);

    public string RatesOf(string date) => Text.Format(nameof(RatesOf), () => _english.RatesOf(date), date);

    public string RateOf(string date) => Text.Format(nameof(RateOf), () => _english.RateOf(date), date);

    public string DateInFuture => Text.Get(nameof(DateInFuture), _english.DateInFuture);

    /// <summary>Template "No rates before {0}" with the first date of rates in the culture of the texts.</summary>
    public string NoRatesBefore => Text.Format(nameof(NoRatesBefore), () => _english.NoRatesBefore,
        ConversionDateFormatter.LongDate(QueryDateParser.MinDate, _culture()));

    public string NoRateForOn(string code, string date) =>
        Text.Format(nameof(NoRateForOn), () => _english.NoRateForOn(code, date), code, date);

    public string InvalidDate => Text.Get(nameof(InvalidDate), _english.InvalidDate);

    public string ClipboardShortcut => Text.Get(nameof(ClipboardShortcut), _english.ClipboardShortcut);

    public string ClipboardCopyResult => Text.Get(nameof(ClipboardCopyResult), _english.ClipboardCopyResult);

    public string ClipboardUseSelection => Text.Get(nameof(ClipboardUseSelection), _english.ClipboardUseSelection);

    public string QuickConvertShortcut => Text.Get(nameof(QuickConvertShortcut), _english.QuickConvertShortcut);

    public string QuickConvertShortcutDescription =>
        Text.Get(nameof(QuickConvertShortcutDescription), _english.QuickConvertShortcutDescription);

    public string NothingToConvert => Text.Get(nameof(NothingToConvert), _english.NothingToConvert);

    public string ClipboardNoAmount => Text.Get(nameof(ClipboardNoAmount), _english.ClipboardNoAmount);

    public string RateOnDate(string rate, string date) =>
        Text.Format(nameof(RateOnDate), () => _english.RateOnDate(rate, date), rate, date);

    public string HistoryRate(string rate) => Text.Format(nameof(HistoryRate), () => _english.HistoryRate(rate), rate);

    public string HistoryHeader => Text.Get(nameof(HistoryHeader), _english.HistoryHeader);

    public string NoConversionsYet => Text.Get(nameof(NoConversionsYet), _english.NoConversionsYet);

    public string CopyResult => Text.Get(nameof(CopyResult), _english.CopyResult);

    public string CopyReceipt => Text.Get(nameof(CopyReceipt), _english.CopyReceipt);

    public string ClearHistory => Text.Get(nameof(ClearHistory), _english.ClearHistory);

    public string KeepConversionHistory => Text.Get(nameof(KeepConversionHistory), _english.KeepConversionHistory);
}
