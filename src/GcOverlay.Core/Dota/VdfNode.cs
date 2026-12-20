namespace GcOverlay.Core.Dota;

/// <summary>One node of a Valve KeyValues (VDF) text file: either a string value or a block of children.</summary>
public sealed record VdfNode(string? Value, IReadOnlyDictionary<string, VdfNode> Children)
{
    public static VdfNode Leaf(string value) =>
        new(value, new Dictionary<string, VdfNode>(StringComparer.OrdinalIgnoreCase));
}
