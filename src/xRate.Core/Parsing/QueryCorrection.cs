using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>
/// A word of the query read as a currency after a typo correction ("uds" → USD, "dollr" → USD),
/// see <see cref="CurrencyAliases.TryCorrectTypo"/>. Shown to the user so that the correction is never silent.
/// </summary>
/// <param name="Typed">Word as typed ("uds").</param>
/// <param name="Suggestion">What it was read as: a code ("USD") or a normalized name ("dollar").</param>
/// <param name="Currency">Currency used.</param>
public sealed record QueryCorrection(string Typed, string Suggestion, CurrencyCode Currency);
