using System.Text.Json;
using GcOverlay.Core.Json;

namespace GcOverlay.Core.Stats.OpenDota;

/// <summary>
/// One hero's benchmark tables from OpenDota (<c>/benchmarks?hero_id=…</c>): for each metric, the values reached
/// at given percentiles by everyone playing that hero.
/// </summary>
public sealed class HeroBenchmarks
{
    private readonly IReadOnlyDictionary<string, (double Percentile, double Value)[]> _tables;

    private HeroBenchmarks(IReadOnlyDictionary<string, (double, double)[]> tables) => _tables = tables;

    /// <summary>The tables, or null when the answer has no <c>result</c> object.</summary>
    public static HeroBenchmarks? Parse(string json)
    {
        using var doc = JsonRead.TryParse(json);
        if (JsonRead.Object(doc?.RootElement, "result") is not { } result)
        {
            return null;
        }

        var tables = new Dictionary<string, (double, double)[]>(StringComparer.Ordinal);
        foreach (var metric in result.EnumerateObject())
        {
            if (metric.Value.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var points = metric.Value.EnumerateArray()
                .Where(p => JsonRead.Child(p, "percentile")?.ValueKind == JsonValueKind.Number
                    && JsonRead.Child(p, "value")?.ValueKind == JsonValueKind.Number)
                .Select(p => (p.GetProperty("percentile").GetDouble(), p.GetProperty("value").GetDouble()))
                .OrderBy(p => p.Item1)
                .ToArray();
            if (points.Length > 0)
            {
                tables[metric.Name] = points;
            }
        }

        return new HeroBenchmarks(tables);
    }

    /// <summary>
    /// The percentile (0–1) of <paramref name="value"/> for <paramref name="metric"/>, interpolated linearly between
    /// the table's points. Below the first point it scales linearly from 0; above the last point it is the last
    /// point's percentile. Null when the metric has no table.
    /// </summary>
    public double? PercentileOf(string metric, double value)
    {
        if (!_tables.TryGetValue(metric, out var points))
        {
            return null;
        }

        var (firstP, firstV) = points[0];
        if (value <= firstV)
        {
            return firstV > 0 ? firstP * Math.Max(0, value) / firstV : firstP;
        }

        for (var i = 0; i < points.Length - 1; i++)
        {
            var (p0, v0) = points[i];
            var (p1, v1) = points[i + 1];
            if (value >= v0 && value < v1)
            {
                return v1 > v0 ? p0 + ((p1 - p0) * (value - v0) / (v1 - v0)) : p0;
            }
        }

        return points[^1].Percentile;
    }
}
