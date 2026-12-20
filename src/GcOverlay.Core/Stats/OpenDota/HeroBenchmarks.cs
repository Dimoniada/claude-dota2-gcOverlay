using System.Text.Json;
using GcOverlay.Core.Json;

namespace GcOverlay.Core.Stats.OpenDota;

public sealed class HeroBenchmarks
{
    private readonly IReadOnlyDictionary<string, (double Percentile, double Value)[]> _tables;

    private HeroBenchmarks(IReadOnlyDictionary<string, (double, double)[]> tables) => _tables = tables;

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
