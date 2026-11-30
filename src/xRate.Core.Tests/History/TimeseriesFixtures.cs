using System.Globalization;
using System.Text.Json;
using xRate.Core.History;

namespace xRate.Core.Tests.History;

/// <summary>Reads the captured Frankfurter series (Fixtures/frankfurter-timeseries-*.json) grouped by quote.</summary>
internal static class TimeseriesFixtures
{
    public static Dictionary<string, List<RatePoint>> Load(string fileName)
    {
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName));
        using var doc = JsonDocument.Parse(json);

        var result = new Dictionary<string, List<RatePoint>>();
        foreach (var row in doc.RootElement.EnumerateArray())
        {
            string quote = row.GetProperty("quote").GetString()!;
            var date = DateOnly.ParseExact(row.GetProperty("date").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            double rate = row.GetProperty("rate").GetDouble();
            if (!result.TryGetValue(quote, out var list)) result[quote] = list = [];
            list.Add(new RatePoint(date, rate));
        }
        return result;
    }

    /// <summary>Synthetic daily series (one point per day, slowly varying).</summary>
    public static List<RatePoint> Daily(DateOnly from, DateOnly to, double start = 1.10)
    {
        var points = new List<RatePoint>();
        int i = 0;
        for (var d = from; d <= to; d = d.AddDays(1), i++)
            points.Add(new RatePoint(d, start + 0.01 * Math.Sin(i / 10.0)));
        return points;
    }
}
