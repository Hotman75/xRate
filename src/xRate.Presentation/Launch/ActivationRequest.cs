using xRate.Core.Currencies;

namespace xRate.Presentation.Launch;

/// <summary>
/// Pair to show when xRate is activated by <c>xrate://pair</c>, a notification click or a widget; or command to run
/// (<see cref="Command"/>, Jump List task).
/// </summary>
/// <param name="Base">Source currency code; null when none.</param>
/// <param name="Quote">Quote currency code; null when none.</param>
public sealed record ActivationRequest(string? Base, string? Quote)
{
    /// <summary>No pair: just show the main window.</summary>
    public static ActivationRequest None { get; } = new(null, null);

    /// <summary>True when <see cref="Base"/> and <see cref="Quote"/> are both valid currency codes.</summary>
    public bool HasPair => CurrencyCode.TryParse(Base, out _) && CurrencyCode.TryParse(Quote, out _);

    /// <summary>
    /// <c>xrate://alert?from=…&amp;to=…</c>: once the pair is shown, the alert creation editor opens for it
    /// (<see cref="AlertLinkNavigator"/>). False for every other activation.
    /// </summary>
    public bool CreateAlert { get; init; }

    /// <summary>Threshold to prefill in the alert editor (<c>rate=1.08</c>); null to start from the current rate.</summary>
    public double? AlertRate { get; init; }

    /// <summary>
    /// Jump List task or <c>xrate://compact|quick|clipboard</c>: what to run instead of opening a pair
    /// (<see cref="ActivationRouter"/>). <see cref="ActivationCommand.None"/> for every other activation.
    /// </summary>
    public ActivationCommand Command { get; init; }

    /// <summary>True when <see cref="Command"/> is not <see cref="ActivationCommand.None"/>.</summary>
    public bool HasCommand => Command != ActivationCommand.None;
}
