using GcOverlay.Presentation.Overlay;

namespace GcOverlay.Presentation.Tests.Overlay;

public class SamplePlayersTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    [InlineData(50)]
    public void Sample_players_have_as_many_games_as_the_setting(int games)
    {
        var stats = SamplePlayers.Stats(DateTimeOffset.UnixEpoch, games);

        Assert.All(stats.Where(s => s.History!.IsMatchDataPublic), s => Assert.Equal(games, s.History!.Games.Count));
    }
}
