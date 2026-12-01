using xRate.Presentation.Launch;

namespace xRate.Presentation.Abstractions;

/// <summary>Content of one rate alert notification (Windows App SDK app notification).</summary>
/// <param name="Title">"EUR/USD is above 1.1000".</param>
/// <param name="Body">"1 EUR = 1.1012 USD".</param>
/// <param name="Tag">Notification tag (Id of the alert, or a fixed tag for the summary): a new one replaces the old.</param>
/// <param name="Target">Pair opened by a click on the notification.</param>
public sealed record AlertNotification(string Title, string Body, string Tag, ActivationRequest Target);
