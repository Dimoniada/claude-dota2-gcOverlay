using GcOverlay.Core.Steam;

namespace GcOverlay.Core.Tests.Steam;

public class RealtimeStatsParserTests
{
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "steam", name));

    [Fact]
    public void Parses_ten_players_with_team_and_slot()
    {
        var match = RealtimeStatsParser.Parse(Fixture("realtime-strategy-ten-players.json"));

        Assert.NotNull(match);
        Assert.Equal(8000000001UL, match.MatchId);
        Assert.Equal(10, match.Players.Count);
        var owner = Assert.Single(match.Players, p => p.AccountId == 1001u);
        Assert.Equal("Player 1", owner.Name);
        Assert.Equal(3, owner.TeamNumber);
        Assert.Equal(0, owner.TeamSlot);
        Assert.Equal(5, match.Players.Count(p => p.TeamNumber == 2));
        Assert.All(match.Players, p => Assert.Equal(0, p.HeroId));
    }

    [Fact]
    public void Keeps_non_ascii_names()
    {
        var match = RealtimeStatsParser.Parse(Fixture("realtime-strategy-ten-players.json"));

        Assert.Equal("Игрок 😀", match!.Players.Single(p => p.AccountId == 1003u).Name);
    }

    [Fact]
    public void Hero_selection_answer_has_no_players()
    {
        var match = RealtimeStatsParser.Parse(Fixture("realtime-hero-selection-no-teams.json"));

        Assert.NotNull(match);
        Assert.Equal(8000000001UL, match.MatchId);
        Assert.Empty(match.Players);
    }

    [Fact]
    public void Reads_hero_and_numeric_match_id()
    {
        const string json = "{\"match\":{\"match_id\":8000000002,\"game_state\":5},\"teams\":[{\"team_number\":2,"
            + "\"players\":[{\"accountid\":\"1005\",\"name\":\"X\",\"team\":2,\"team_slot\":4,\"heroid\":53}]}]}";

        var match = RealtimeStatsParser.Parse(json);

        Assert.Equal(8000000002UL, match!.MatchId);
        Assert.Equal(5, match.GameState);
        Assert.Equal(new RealtimePlayer(1005u, "X", 2, 4, 53), match.Players.Single());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"teams\":[]}")]
    [InlineData("{\"match\":\"oops\"}")]
    public void Returns_null_for_garbage_or_missing_match(string json) =>
        Assert.Null(RealtimeStatsParser.Parse(json));

    [Fact]
    public void Skips_players_without_account_and_odd_shapes()
    {
        const string json = "{\"match\":{\"match_id\":\"1\"},\"teams\":[\"oops\",{\"team_number\":3,"
            + "\"players\":[{\"name\":\"no id\"},7,{\"accountid\":1009,\"team_slot\":\"x\"}]}]}";

        var match = RealtimeStatsParser.Parse(json);

        var player = Assert.Single(match!.Players);
        Assert.Equal(1009u, player.AccountId);
        Assert.Equal(3, player.TeamNumber);
        Assert.Equal(string.Empty, player.Name);
    }
}
