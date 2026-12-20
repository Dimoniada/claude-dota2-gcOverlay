using System.Globalization;
using System.Text.Json;

namespace GcOverlay.Core.Json;

/// <summary>Lenient readers for answers whose shape can't be trusted: a field of the wrong type counts as missing.</summary>
internal static class JsonRead
{
    /// <summary>The named property of an object; null when <paramref name="element"/> isn't an object or lacks it.</summary>
    public static JsonElement? Child(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : null;

    public static JsonElement? Child(JsonElement? element, string name) =>
        element is { } e ? Child(e, name) : null;

    public static JsonElement? Object(JsonElement? element, string name) =>
        Child(element, name) is { ValueKind: JsonValueKind.Object } value ? value : null;

    public static JsonElement? Array(JsonElement? element, string name) =>
        Child(element, name) is { ValueKind: JsonValueKind.Array } value ? value : null;

    public static string? String(JsonElement? element, string name) =>
        Child(element, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    /// <summary>A JSON number, or a string holding one.</summary>
    public static long? Long(JsonElement? element, string name) =>
        Child(element, name) switch
        {
            { ValueKind: JsonValueKind.Number } n when n.TryGetInt64(out var v) => v,
            { ValueKind: JsonValueKind.String } s when long.TryParse(s.GetString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v) => v,
            _ => null,
        };

    /// <summary>A JSON number, or a string holding one; null when it doesn't fit an unsigned 64-bit number.</summary>
    public static ulong? ULong(JsonElement? element, string name) =>
        Child(element, name) switch
        {
            { ValueKind: JsonValueKind.Number } n when n.TryGetUInt64(out var v) => v,
            { ValueKind: JsonValueKind.String } s when ulong.TryParse(s.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var v) => v,
            _ => null,
        };

    public static int? Int(JsonElement? element, string name) =>
        Long(element, name) is { } v and >= int.MinValue and <= int.MaxValue ? (int)v : null;

    public static bool? Bool(JsonElement? element, string name) =>
        Child(element, name)?.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        };

    public static double? Double(JsonElement? element, string name) =>
        Child(element, name) is { ValueKind: JsonValueKind.Number } n && n.TryGetDouble(out var v) && double.IsFinite(v) ? v : null;

    /// <summary>Parses <paramref name="json"/>; null when it isn't valid JSON.</summary>
    public static JsonDocument? TryParse(string json)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
