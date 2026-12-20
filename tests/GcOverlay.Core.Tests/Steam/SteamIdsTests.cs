using GcOverlay.Core.Steam;

namespace GcOverlay.Core.Tests.Steam;

public class SteamIdsTests
{
    [Fact]
    public void ToAccountId_strips_individual_base() =>
        Assert.Equal(22202u, SteamIds.ToAccountId(76561197960287930UL));

    [Fact]
    public void FromAccountId_adds_individual_base() =>
        Assert.Equal(76561197960287930UL, SteamIds.FromAccountId(22202u));

    [Theory]
    [InlineData("[U:1:22202]", 76561197960287930UL)]
    [InlineData("[A:1:123:1]", 90071996842377339UL)]
    public void TryParseBracketed_parses_known_ids(string text, ulong expected)
    {
        Assert.True(SteamIds.TryParseBracketed(text, out var id));
        Assert.Equal(expected, id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("[U:1:abc]")]
    [InlineData("[X:1:5]")]
    public void TryParseBracketed_rejects_bad_input(string? text) =>
        Assert.False(SteamIds.TryParseBracketed(text, out _));
}
