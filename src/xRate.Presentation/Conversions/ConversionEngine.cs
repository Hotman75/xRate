using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Parsing;
using xRate.Core.Rates.Adjustments;
using xRate.Core.Settings;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;

namespace xRate.Presentation.Conversions;

/// <summary>
/// Free-text conversion of the app outside the board (clipboard shortcut §2.3, quick convert §2.4): palette engine
/// (shared <c>QueryParser</c>, v1 fallback, date clause), board defaults, fee and custom rates of the preferences.
/// <list type="bullet">
/// <item>Rates: <see cref="PaletteRateAcquirer.AcquireAsync"/> (dated query: historical rates only, never today's).</item>
/// <item>Text without date clause: date of the board (<see cref="ConversionDefaults.AsOf"/>).</item>
/// </list>
/// The text is never logged. Thread-safe (no state besides the dependencies).
/// </summary>
public sealed class ConversionEngine
{
    private readonly PaletteRateAcquirer _acquirer;
    private readonly IPreferencesService _preferences;
    private readonly Func<ConversionDefaults> _defaults;
    private readonly TimeProvider _time;
    private readonly Func<CultureInfo> _culture;

    /// <param name="acquirer">Rates of a query (current and dated).</param>
    /// <param name="preferences">Fee and custom rates (read at each conversion).</param>
    /// <param name="defaults">Defaults read at each conversion (typically <see cref="ConversionDefaults.FromBoard"/>).</param>
    /// <param name="time">Today for the date clause ("yesterday", future check); null = system clock.</param>
    /// <param name="culture">Number culture; null = <see cref="UserCulture.Current"/> at each conversion.</param>
    public ConversionEngine(
        PaletteRateAcquirer acquirer,
        IPreferencesService preferences,
        Func<ConversionDefaults> defaults,
        TimeProvider? time = null,
        Func<CultureInfo>? culture = null)
    {
        ArgumentNullException.ThrowIfNull(acquirer);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(defaults);
        _acquirer = acquirer;
        _preferences = preferences;
        _defaults = defaults;
        _time = time ?? TimeProvider.System;
        _culture = culture ?? (() => UserCulture.Current);
    }

    /// <summary>Number culture of the conversions (formatting of the results).</summary>
    public CultureInfo Culture => _culture();

    /// <summary>Today in local time (date clause).</summary>
    public DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

    /// <summary>
    /// Converts <paramref name="text"/>. Never throws for a bad text or a missing rate (error outcome);
    /// <see cref="OperationCanceledException"/> when <paramref name="ct"/> is cancelled.
    /// </summary>
    public async Task<ConversionOutcome> ConvertAsync(string? text, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text)) return ConversionOutcome.Empty;
        string expression = text.Trim();

        ConversionDefaults defaults = _defaults();
        var context = new PaletteContext(_culture(), defaults.Source, defaults.Target, EnglishPaletteTexts.Instance);
        PaletteIntent intent = PaletteInterpreter.Interpret(expression, context, Today);
        if (intent.Kind == PaletteIntentKind.Empty) return ConversionOutcome.Empty;
        if (intent.Kind == PaletteIntentKind.Error || intent.Query is not { } query)
        {
            return ConversionOutcome.Failed(expression, intent.Error ?? PaletteErrorKind.AmountError, intent.ErrorDetail, null);
        }

        if (query.AsOf is null && defaults.AsOf is { } boardDate && boardDate < Today)
        {
            query = query with { AsOf = boardDate };
            intent = intent with { Query = query };
        }

        PaletteRateSet rates = await _acquirer.AcquireAsync(intent, context, ct).ConfigureAwait(false);
        // Dated mode: custom rates ignored, only the dated market rate (with the fee) counts.
        RateAdjustment adjustment = RateAdjustmentFactory.FromPreferences(_preferences.Current).ForDate(rates.AsOf);
        PaletteComputation computation = PaletteCalculator.Compute(intent, context, PaletteAdjustments.Decorate(rates.Lookup, adjustment));
        return Outcome(expression, query, computation, rates, adjustment);
    }

    private static ConversionOutcome Outcome(
        string expression, ConversionQuery query, PaletteComputation computation, PaletteRateSet rates, RateAdjustment adjustment)
    {
        if (computation.Status != QueryEvaluationStatus.Success || computation.Total is not { } total
            || computation.Target is not { IsEmpty: false } target || computation.Lines.Count == 0)
        {
            PaletteErrorKind error = PaletteErrorMapper.FromEvaluation(computation.Status);
            if (error == PaletteErrorKind.MissingRate && query.AsOf is not null) error = PaletteErrorKind.MissingDatedRate;
            string? detail = error is PaletteErrorKind.MissingRate or PaletteErrorKind.MissingDatedRate ? computation.MissingCode : null;
            return ConversionOutcome.Failed(expression, error, detail, query.AsOf);
        }

        CurrencyCode? source = SingleSource(computation.Lines);
        double? amount = source is null ? null : computation.Lines.Sum(l => l.Amount);
        double? rate = source is not null && amount is { } a && a != 0 ? total / a : computation.Lines.Count == 1 ? computation.Lines[0].Rate : null;

        bool fee = false, custom = false;
        if (!adjustment.IsNone)
        {
            foreach (var pair in rates.Pairs)
            {
                switch (RateAdjuster.KindOf(pair.From.Value, pair.To.Value, adjustment))
                {
                    case RateAdjustmentKind.Fee: fee = true; break;
                    case RateAdjustmentKind.Custom: custom = true; break;
                }
            }
        }

        return new ConversionOutcome
        {
            Expression = expression,
            Total = total,
            Target = target,
            Source = source,
            Amount = amount,
            Rate = rate,
            Lines = computation.Lines,
            FeePercent = fee ? adjustment.FeePercent : null,
            UsesCustomRate = custom,
            AsOf = query.AsOf,
            EffectiveDate = rates.EffectiveDate,
            RatesDate = query.AsOf is null ? rates.Sync?.RatesDate : null,
        };
    }

    private static CurrencyCode? SingleSource(IReadOnlyList<PaletteLine> lines)
    {
        CurrencyCode first = lines[0].Currency;
        foreach (var line in lines)
        {
            if (line.Currency != first) return null;
        }
        return first;
    }
}
