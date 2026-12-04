using xRate.Core.Currencies;
using xRate.Core.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Rates;

/// <summary>Fixtures (Fixtures/ next to the test assembly) and provider factories wired to a <see cref="RoutingHttpHandler"/>.</summary>
internal static class RateTestHelpers
{
    public const string FrankfurterRoot = "https://frankfurter.invalid/v2/";
    public const string JsDelivrRoot = "https://jsdelivr.invalid/v1/";
    public const string MirrorRoot = "https://mirror.invalid/v1/";

    public static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    public static string Fixture(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName));

    public static CurrencyCode Code(string code) => CurrencyCode.Parse(code);

    public static FrankfurterProvider Frankfurter(RoutingHttpHandler handler, TimeProvider? clock = null) =>
        new(handler.CreateClient(), clock ?? new ManualTimeProvider(Now));

    public static FawazProvider Fawaz(RoutingHttpHandler handler, TimeProvider? clock = null) =>
        new(new HttpClient(handler), clock ?? new ManualTimeProvider(Now), new Uri(JsDelivrRoot), new Uri(MirrorRoot));

    public static FailoverRateProvider Failover(RoutingHttpHandler handler, ManualTimeProvider clock, Func<bool>? online = null) =>
        new(Frankfurter(handler, clock), Fawaz(handler, clock), online ?? (() => true), clock);

    /// <summary>Matches the "all EUR rates" request (<c>GET rates</c>, no query).</summary>
    public static bool IsAllRates(string url) => url == FrankfurterRoot + "rates";

    public static bool IsFawazEur(string url) => url.EndsWith("/currencies/eur.min.json", StringComparison.Ordinal);
}
