using System.Net;
using GcOverlay.Core.Stats;
using GcOverlay.Core.Stats.Stratz;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Stats;

public class StratzClientTests
{
    private const string Token = "STRATZ-SECRET";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fixture() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "stratz", "players-two.json"));

    private static StratzClient NewClient(RoutingHttpHandler handler) => new(new HttpClient(handler), Token, impScale: 12);

    private static async Task<List<HistoryResult>> Load(StratzClient client)
    {
        var results = new List<HistoryResult>();
        await foreach (var r in client.GetHistoriesAsync([1002u, 1003u], 10, Ct))
        {
            results.Add(r);
        }

        return results;
    }

    [Fact]
    public void Query_has_one_alias_per_player_with_take_and_filters()
    {
        var query = StratzQuery.Build([1002u, 1003u], 10);

        Assert.Contains("p0: player(steamAccountId: 1002)", query);
        Assert.Contains("p1: player(steamAccountId: 1003)", query);
        Assert.Contains("players(steamAccountId: 1002)", query);
        Assert.Contains("players(steamAccountId: 1003)", query);
        Assert.Contains("take: 10", query);
        Assert.Contains("lobbyTypeIds: [0, 7]", query);
        Assert.Contains("gameModeIds: [1, 2, 3, 4, 5, 16, 22]", query);
        Assert.Contains("imp partyId", query);
        Assert.Contains("steamAccount { name isAnonymous seasonRank seasonLeaderboardRank dotaAccountLevel smurfFlag }", query);
    }

    [Fact]
    public async Task One_request_for_all_players_with_bearer_and_user_agent()
    {
        string? body = null;
        var handler = new RoutingHttpHandler().On(_ => true, request =>
        {
            body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture());
        });

        var results = await Load(NewClient(handler));

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://api.stratz.com/graphql", request.RequestUri!.ToString());
        Assert.Equal("Bearer " + Token, request.Headers.Authorization!.ToString());
        Assert.Equal("STRATZ_API", request.Headers.UserAgent.ToString());
        Assert.Contains("\"query\"", body);
        Assert.Contains("p1: player(steamAccountId: 1003)", body);
        Assert.Equal(2, results.Count);
    }

    [Fact]
    public async Task Maps_games_side_result_ranked()
    {
        var handler = new RoutingHttpHandler().On("graphql", HttpStatusCode.OK, Fixture());

        var history = (await Load(NewClient(handler))).Single(r => r.AccountId == 1002u).History!;

        Assert.Equal(HistoryProvider.Stratz, history.Provider);
        Assert.Equal("Player 2", history.Name);
        Assert.Equal(75, history.RankTier);
        Assert.Equal(1240, history.LeaderboardRank);
        Assert.Equal(173, history.AccountLevel);
        Assert.Equal(2, history.SmurfFlag);
        Assert.Equal(812, history.TotalMatches);
        Assert.True(history.IsMatchDataPublic);
        Assert.Equal(3, history.Games.Count);
        var first = history.Games[0];
        Assert.Equal((8000000201UL, 53, true, true, true), (first.MatchId, first.HeroId, first.IsRadiant, first.Won, first.IsRanked));
        Assert.Equal((10, 2, 8, 700, 555L), (first.Kills, first.Deaths, first.Assists, first.Gpm, first.PartyId));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1797700000), first.StartTime);
        Assert.False(history.Games[1].IsRanked);
        Assert.False(history.Games[1].IsRadiant);
        Assert.False(history.Games[1].Won);
        Assert.True(history.Games[2].IsRanked);
    }

    [Fact]
    public async Task Imp_zero_maps_to_50_percent()
    {
        var handler = new RoutingHttpHandler().On("graphql", HttpStatusCode.OK, Fixture());

        var games = (await Load(NewClient(handler))).Single(r => r.AccountId == 1002u).History!.Games;

        Assert.Equal(88, games[0].PerformancePct);
        Assert.Equal(50, games[1].PerformancePct);
        Assert.Equal(27, games[2].PerformancePct);
    }

    [Fact]
    public async Task Anonymous_player_is_not_public()
    {
        var handler = new RoutingHttpHandler().On("graphql", HttpStatusCode.OK, Fixture());

        var history = (await Load(NewClient(handler))).Single(r => r.AccountId == 1003u).History!;

        Assert.False(history.IsMatchDataPublic);
        Assert.Empty(history.Games);
        Assert.Null(history.LeaderboardRank);
        Assert.Null(history.AccountLevel);
        Assert.Null(history.SmurfFlag);
    }

    [Fact]
    public async Task Graphql_errors_array_is_an_error()
    {
        var handler = new RoutingHttpHandler().On("graphql", HttpStatusCode.OK,
            "{\"errors\":[{\"message\":\"Bad things with STRATZ-SECRET\"}],\"data\":null}");

        var results = await Load(NewClient(handler));

        Assert.Equal(2, results.Count);
        Assert.All(results, r => Assert.IsType<StatsApiException>(r.Error));
        Assert.All(results, r => Assert.DoesNotContain(Token, r.Error!.Message));
    }

    [Fact]
    public async Task Http_429_is_rate_limited_for_every_player()
    {
        var handler = new RoutingHttpHandler().On("graphql", HttpStatusCode.TooManyRequests, "");

        var results = await Load(NewClient(handler));

        Assert.All(results, r => Assert.IsType<RateLimitedException>(r.Error));
    }

    [Fact]
    public async Task Http_error_and_network_failure_never_leak_token()
    {
        var failing = new RoutingHttpHandler().On("graphql", HttpStatusCode.Forbidden, "");
        var throwing = new RoutingHttpHandler().On(_ => true, _ => throw new HttpRequestException($"failed with {Token}"));

        var forbidden = await Load(NewClient(failing));
        var network = await Load(NewClient(throwing));

        Assert.All(forbidden, r => Assert.Equal(403, ((StatsApiException)r.Error!).StatusCode));
        Assert.All(network, r => Assert.DoesNotContain(Token, r.Error!.Message));
    }

    [Fact]
    public async Task Missing_player_is_an_error_for_that_player_only()
    {
        var handler = new RoutingHttpHandler().On("graphql", HttpStatusCode.OK,
            "{\"data\":{\"p0\":null,\"p1\":{\"steamAccount\":{\"name\":\"B\"},\"matches\":[]}}}");

        var results = await Load(NewClient(handler));

        Assert.Null(results[0].History);
        Assert.IsType<StatsApiException>(results[0].Error);
        Assert.NotNull(results[1].History);
        Assert.Null(results[1].Error);
    }
}
