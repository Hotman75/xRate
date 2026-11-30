namespace xRate.Core.Rates;

/// <summary>Value returned by a provider with its <see cref="ProviderStatus"/>.</summary>
internal readonly record struct ProviderResult<T>(T? Value, ProviderStatus Status) where T : class
{
    public static ProviderResult<T> Ok(T value) => new(value, ProviderStatus.Ok);

    public static ProviderResult<T> NoData => new(null, ProviderStatus.NoData);

    public static ProviderResult<T> Unavailable => new(null, ProviderStatus.Unavailable);
}
