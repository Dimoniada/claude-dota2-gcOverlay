using GcOverlay.Core.Gsi;

namespace GcOverlay.Core.Tests.Gsi;

public class GsiParserTests
{
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "gsi", name));

    [Fact]
    public void Parses_own_player_strategy_time()
    {
        Assert.True(GsiParser.TryParse(Fixture("own-player-strategy.json"), out var snapshot));

        Assert.Equal(76561197960287930UL, snapshot.OwnSteamId64);
        Assert.False(snapshot.IsSpectating);
        Assert.Empty(snapshot.Players);
        Assert.Equal("DOTA_GAMERULES_STATE_STRATEGY_TIME", snapshot.GameState);
        Assert.Equal(-38, snapshot.ClockTime);
        Assert.Equal("8640000123", snapshot.MatchId);
    }

    [Fact]
    public void Parses_spectator_ten_players()
    {
        Assert.True(GsiParser.TryParse(Fixture("spectator-ten-players.json"), out var snapshot));

        Assert.True(snapshot.IsSpectating);
        Assert.Null(snapshot.OwnSteamId64);
        Assert.Equal(10, snapshot.Players.Count);
        Assert.Equal(new GsiPlayer(5, 3, 76561198000000005UL, "x1", 74, "npc_dota_hero_invoker"), snapshot.Players[5]);
        Assert.Equal(Enumerable.Range(0, 10), snapshot.Players.Select(p => p.Slot));
    }

    [Fact]
    public void Empty_object_gives_empty_snapshot()
    {
        Assert.True(GsiParser.TryParse("{}", out var snapshot));

        Assert.Equal(GsiSnapshot.Empty.MatchId, snapshot.MatchId);
        Assert.Null(snapshot.GameState);
        Assert.Null(snapshot.ClockTime);
        Assert.Null(snapshot.OwnSteamId64);
        Assert.False(snapshot.IsSpectating);
        Assert.Empty(snapshot.Players);
    }

    [Fact]
    public void GsiParser_reads_own_hero_id()
    {
        Assert.True(GsiParser.TryParse(Fixture("own-player-strategy.json"), out var own));
        Assert.True(GsiParser.TryParse(Fixture("spectator-ten-players.json"), out var spectator));
        Assert.True(GsiParser.TryParse("{\"hero\":{\"id\":0}}", out var noHero));

        Assert.Equal(8, own.OwnHeroId);
        Assert.Null(spectator.OwnHeroId);
        Assert.Null(noHero.OwnHeroId);
    }

    [Fact]
    public void Invalid_json_returns_false()
    {
        Assert.False(GsiParser.TryParse("{ not json", out _));
    }

    [Fact]
    public void Reads_the_custom_game_name_only_when_set()
    {
        Assert.True(GsiParser.TryParse(Fixture("own-player-strategy.json"), out var normal));
        Assert.Null(normal.CustomGame);

        const string watchFriendLive = """
            {"map":{"name":"camp","matchid":"9160270236","game_state":"DOTA_GAMERULES_STATE_GAME_IN_PROGRESS",
              "customgamename":"D:\\dota 2 beta\\game\\dota_addons\\dark_carnival"},
             "player":{"steamid":"76561197985091208","name":"me","team_name":"spectator"},"hero":{"id":0}}
            """;
        Assert.True(GsiParser.TryParse(watchFriendLive, out var custom));
        Assert.Equal(@"D:\dota 2 beta\game\dota_addons\dark_carnival", custom.CustomGame);
        Assert.False(custom.IsSpectating);
        Assert.Empty(custom.Players);
    }
}
