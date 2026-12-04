using xRate.Presentation.Launch;

namespace xRate.Presentation.Abstractions;

/// <summary>
/// Content of the notification of a clipboard conversion (phase 7b §2.3, group "conversions", fixed tag: a new one
/// replaces the old).
/// </summary>
/// <param name="Title">"100 USD = 92.41 EUR", or "Nothing to convert".</param>
/// <param name="Body">"Rate 0.9241 · Dec 1", or "The clipboard doesn't contain an amount.".</param>
/// <param name="Target">Pair opened by a click (<c>xrate://pair</c>); null for a failure (click just opens xRate).</param>
public sealed record ConversionNotification(string Title, string Body, ActivationRequest? Target);
