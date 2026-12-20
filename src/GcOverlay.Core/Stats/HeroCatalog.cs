using System.Globalization;
using System.Text.Json;
using GcOverlay.Core.Json;

namespace GcOverlay.Core.Stats;

public sealed class HeroCatalog
{
    private const string ResourceName = "GcOverlay.Core.Data.heroes.json";
    private volatile IReadOnlyDictionary<int, string> _names;

    private HeroCatalog(IReadOnlyDictionary<int, string> names) => _names = names;

    public static HeroCatalog LoadBundled()
    {
        using var stream = typeof(HeroCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource {ResourceName} is missing.");
        using var reader = new StreamReader(stream);
        var names = new Dictionary<int, string>();
        using var doc = JsonRead.TryParse(reader.ReadToEnd());
        if (doc?.RootElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (int.TryParse(p.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && p.Value.ValueKind == JsonValueKind.String)
                {
                    names[id] = p.Value.GetString()!;
                }
            }
        }

        return new HeroCatalog(names);
    }

    public string? NameOf(int heroId) => _names.GetValueOrDefault(heroId);

    public void Replace(IReadOnlyDictionary<int, string> names)
    {
        if (names.Count == 0)
        {
            return;
        }

        var merged = new Dictionary<int, string>(_names);
        foreach (var (id, name) in names)
        {
            merged[id] = name;
        }

        _names = merged;
    }

    public static IReadOnlyDictionary<int, string> ParseOpenDotaConstants(string json)
    {
        var names = new Dictionary<int, string>();
        using var doc = JsonRead.TryParse(json);
        if (doc?.RootElement.ValueKind != JsonValueKind.Object)
        {
            return names;
        }

        foreach (var p in doc.RootElement.EnumerateObject())
        {
            if (int.TryParse(p.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                && JsonRead.String(p.Value, "localized_name") is { Length: > 0 } name)
            {
                names[id] = name;
            }
        }

        return names;
    }
}
