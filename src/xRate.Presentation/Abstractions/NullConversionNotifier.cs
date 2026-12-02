namespace xRate.Presentation.Abstractions;

/// <summary><see cref="IConversionNotifier"/> that shows nothing (demo mode, tests, notifications unsupported).</summary>
public sealed class NullConversionNotifier : IConversionNotifier
{
    public static NullConversionNotifier Instance { get; } = new();

    public void Show(ConversionNotification n)
    {
    }
}
