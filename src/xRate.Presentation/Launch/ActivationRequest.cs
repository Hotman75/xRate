using xRate.Core.Currencies;

namespace xRate.Presentation.Launch;

/// <summary>Pair to show when xRate is activated by <c>xrate://pair</c>, a notification click or a widget.</summary>
/// <param name="Base">Source currency code; null when none.</param>
/// <param name="Quote">Quote currency code; null when none.</param>
public sealed record ActivationRequest(string? Base, string? Quote)
{
    /// <summary>No pair: just show the main window.</summary>
    public static ActivationRequest None { get; } = new(null, null);

    /// <summary>True when <see cref="Base"/> and <see cref="Quote"/> are both valid currency codes.</summary>
    public bool HasPair => CurrencyCode.TryParse(Base, out _) && CurrencyCode.TryParse(Quote, out _);
}
