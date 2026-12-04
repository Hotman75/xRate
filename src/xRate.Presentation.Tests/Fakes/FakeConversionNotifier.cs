using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Notificateur de test : mémorise les notifications de conversion.</summary>
internal sealed class FakeConversionNotifier : IConversionNotifier
{
    public List<ConversionNotification> Shown { get; } = [];

    public ConversionNotification? Last => Shown.Count == 0 ? null : Shown[^1];

    public void Show(ConversionNotification n) => Shown.Add(n);
}
