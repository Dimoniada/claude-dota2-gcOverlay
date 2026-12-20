namespace GcOverlay.Core.Dota;

public sealed record VdfNode(string? Value, IReadOnlyDictionary<string, VdfNode> Children)
{
    public static VdfNode Leaf(string value) =>
        new(value, new Dictionary<string, VdfNode>(StringComparer.OrdinalIgnoreCase));
}
