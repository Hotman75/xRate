using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette;

/// <summary>
/// Reads a palette query: shared <c>QueryParser</c> first, v1 <c>InputParser</c> as fallback, error of the new
/// parser when both fail. Missing currencies come from <see cref="PaletteContext.DefaultSource"/> /
/// <see cref="PaletteContext.DefaultTarget"/> (v1 rule, frozen by the T6 corpus). Pure, no I/O.
/// </summary>
/// <remarks>
/// <para>The intent keeps the query as typed (null currencies = defaults, see <see cref="PaletteDefaults"/>),
/// so that <see cref="HasExplicitCurrency"/> stays meaningful.</para>
/// <para>The v1 fallback only rescues malformed queries (<see cref="LegacyQueryReader.MayRescue"/>): an unknown or
/// ambiguous word or a division by zero is reported instead of being silently ignored as in v1.</para>
/// <para>Phase 7b: a final date clause ("on 2024-03-01") gives <see cref="ConversionQuery.AsOf"/>; its errors are
/// <see cref="PaletteErrorKind.InvalidDate"/>, <see cref="PaletteErrorKind.DateInFuture"/> and <see cref="PaletteErrorKind.DateTooOld"/>.</para>
/// </remarks>
public static class PaletteInterpreter
{
    private static readonly PaletteIntent EmptyIntent = new(PaletteIntentKind.Empty, null);

    /// <summary>Intent of <paramref name="text"/> (blank: <see cref="PaletteIntentKind.Empty"/>).</summary>
    public static PaletteIntent Interpret(string? text, PaletteContext context) => Interpret(text, context, null);

    /// <summary>Intent of <paramref name="text"/>; <paramref name="today"/> dates the clause ("yesterday", future check).</summary>
    public static PaletteIntent Interpret(string? text, PaletteContext context, DateOnly today) => Interpret(text, context, (DateOnly?)today);

    private static PaletteIntent Interpret(string? text, PaletteContext context, DateOnly? today)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(text)) return EmptyIntent;

        QueryParseResult parsed = today is { } day ? QueryParser.Parse(text, context.Culture, day) : QueryParser.Parse(text, context.Culture);
        if (parsed.IsSuccess) return Checked(new PaletteIntent(PaletteIntentKind.Convert, parsed.Query), context);
        if (parsed.Status == QueryParseStatus.Empty) return EmptyIntent;

        bool legacyTooHigh = false;
        if (LegacyQueryReader.MayRescue(parsed.Status))
        {
            if (LegacyQueryReader.TryRead(text, out ConversionQuery? legacy, out legacyTooHigh))
            {
                return Checked(new PaletteIntent(PaletteIntentKind.Convert, legacy, FromLegacyParser: true), context);
            }
        }

        // v1 threshold: an amount over AmountLimits reads "Amount too high" even when the new parser stops earlier.
        PaletteErrorKind error = legacyTooHigh ? PaletteErrorKind.AmountTooHigh : PaletteErrorMapper.FromParse(parsed.Status);
        return Error(error, PaletteErrorMapper.KeepsDetail(error) ? parsed.Detail : null);
    }

    /// <summary>Distinct currency codes whose rates the intent needs (terms and target, defaults applied).</summary>
    public static IReadOnlyList<CurrencyCode> RequiredCodes(PaletteIntent intent, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(context);
        if (intent.Kind != PaletteIntentKind.Convert || intent.Query is not { } query) return [];

        var codes = new List<CurrencyCode>(query.Terms.Count + 1);
        foreach (ConversionTerm term in query.Terms) AddDistinct(codes, PaletteDefaults.SourceOf(term, context));
        AddDistinct(codes, PaletteDefaults.TargetOf(query, context));
        return codes;
    }

    /// <summary>True when the query names at least one currency itself (fallback result outside the page).</summary>
    public static bool HasExplicitCurrency(PaletteIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        if (intent.Kind != PaletteIntentKind.Convert || intent.Query is not { } query) return false;
        return query.Target is not null || query.Terms.Any(t => t.Currency is not null);
    }

    /// <summary>A conversion whose currencies cannot be completed by the defaults is a <see cref="PaletteErrorKind.MissingTarget"/>.</summary>
    private static PaletteIntent Checked(PaletteIntent intent, PaletteContext context)
    {
        ConversionQuery query = intent.Query!;
        if (PaletteDefaults.TargetOf(query, context).IsEmpty) return Error(PaletteErrorKind.MissingTarget, null);
        if (query.Terms.Any(t => PaletteDefaults.SourceOf(t, context).IsEmpty)) return Error(PaletteErrorKind.MissingTarget, null);
        return intent;
    }

    private static PaletteIntent Error(PaletteErrorKind error, string? detail) =>
        new(PaletteIntentKind.Error, null, error, detail) { Candidates = PaletteErrorMapper.Candidates(error, detail) };

    private static void AddDistinct(List<CurrencyCode> codes, CurrencyCode code)
    {
        if (!code.IsEmpty && !codes.Contains(code)) codes.Add(code);
    }
}
