using System.Globalization;

namespace xRate.Core.Helpers;

/// <summary>
/// Culture used to read and display the user's numbers: <see cref="CultureInfo.CurrentCulture"/>,
/// unless overridden for the current asynchronous flow (tests, preview of a language setting).
/// </summary>
public static class UserCulture
{
    private static readonly AsyncLocal<CultureInfo?> _override = new();

    /// <summary>Override if one is active on this flow, otherwise <see cref="CultureInfo.CurrentCulture"/>.</summary>
    public static CultureInfo Current => _override.Value ?? CultureInfo.CurrentCulture;

    /// <summary>
    /// Overrides <see cref="Current"/> for the current asynchronous flow until the returned scope is disposed.
    /// Scopes nest: disposing restores the previous value. Parallel tests do not see each other's override.
    /// </summary>
    public static IDisposable Override(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        var scope = new OverrideScope(_override.Value);
        _override.Value = culture;
        return scope;
    }

    private sealed class OverrideScope(CultureInfo? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _override.Value = previous;
        }
    }
}
