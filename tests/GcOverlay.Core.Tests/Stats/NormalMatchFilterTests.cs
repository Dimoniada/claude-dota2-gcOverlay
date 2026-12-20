using GcOverlay.Core.Stats.OpenDota;

namespace GcOverlay.Core.Tests.Stats;

public class NormalMatchFilterTests
{
    [Theory]
    [InlineData(7, 22, true)]
    [InlineData(0, 22, true)]
    [InlineData(0, 1, true)]
    [InlineData(0, 2, true)]
    [InlineData(0, 3, true)]
    [InlineData(0, 4, true)]
    [InlineData(0, 5, true)]
    [InlineData(0, 16, true)]
    [InlineData(0, 23, false)]
    [InlineData(0, 15, false)]
    [InlineData(0, 18, false)]
    [InlineData(1, 2, false)]
    [InlineData(1, 22, false)]
    [InlineData(2, 22, false)]
    public void Only_normal_ranked_and_unranked_modes_count(int lobbyType, int gameMode, bool expected) =>
        Assert.Equal(expected, NormalMatchFilter.IsNormal(lobbyType, gameMode));
}
