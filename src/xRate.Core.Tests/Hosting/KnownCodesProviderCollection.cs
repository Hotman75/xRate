namespace xRate.Core.Tests.Hosting;

/// <summary>
/// Tests that set the static <see cref="Services.CurrencyService.KnownCodesProvider"/>: run alone
/// (no other test in parallel), the previous value is restored by each test class.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class KnownCodesProviderCollection
{
    public const string Name = "KnownCodesProvider";
}
