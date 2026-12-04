namespace xRate.Presentation.Abstractions;

/// <summary>Shows the notification of a clipboard conversion, implemented by the app (Windows App SDK notifications).</summary>
public interface IConversionNotifier
{
    /// <summary>Shows <paramref name="n"/>, replacing the previous one; never throws (a failure is swallowed).</summary>
    void Show(ConversionNotification n);
}
