using System.Net;
using GcOverlay.Core.Steam;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Steam;

public class SteamWebApiClientTests
{
    private const string Key = "K-SECRET";

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "steam", name));

    private static (SteamWebApiClient Client, FakeHttpHandler Handler) NewClient(HttpStatusCode status, string body)
    {
        var handler = new FakeHttpHandler().Respond(status, body);
        return (new SteamWebApiClient(new HttpClient(handler), Key), handler);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetPlayerSummary_calls_exact_url_and_parses_fields()
    {
        var (client, handler) = NewClient(HttpStatusCode.OK, Fixture("player-summary-in-game.json"));

        var summary = await client.GetPlayerSummaryAsync(76561197960287930UL, Ct);

        Assert.Equal(
            "https://api.steampowered.com/ISteamUser/GetPlayerSummaries/v2/?key=K-SECRET&steamids=76561197960287930",
            handler.Requests.Single().ToString());
        Assert.NotNull(summary);
        Assert.Equal(76561197960287930UL, summary.SteamId64);
        Assert.Equal("You", summary.PersonaName);
        Assert.Equal(3, summary.CommunityVisibilityState);
        Assert.Equal(1300000000L, summary.TimeCreated);
        Assert.Equal("570", summary.GameId);
        Assert.Equal(90071996842377339UL, summary.GameServerSteamId);
    }

    [Fact]
    public async Task GetPlayerSummary_treats_fields_of_unexpected_type_as_missing()
    {
        var (client, _) = NewClient(HttpStatusCode.OK,
            "{\"response\":{\"players\":[{\"steamid\":\"76561197960287930\",\"personaname\":\"You\","
            + "\"communityvisibilitystate\":\"3\",\"timecreated\":null,\"gameserversteamid\":123}]}}");

        var summary = await client.GetPlayerSummaryAsync(76561197960287930UL, Ct);

        Assert.NotNull(summary);
        Assert.Equal(0, summary.CommunityVisibilityState);
        Assert.Null(summary.TimeCreated);
        Assert.Null(summary.GameServerSteamId);
    }

    [Theory]
    [InlineData("{\"response\":{\"players\":[\"oops\"]}}")]
    [InlineData("{\"response\":[]}")]
    [InlineData("[]")]
    public async Task GetPlayerSummary_returns_null_for_unexpected_shapes(string body)
    {
        var (client, _) = NewClient(HttpStatusCode.OK, body);

        Assert.Null(await client.GetPlayerSummaryAsync(1UL, Ct));
    }

    [Fact]
    public async Task Network_failure_message_never_contains_key()
    {
        var handler = new FakeHttpHandler().Throw(new HttpRequestException(
            "Request to https://api.steampowered.com/x?key=K-SECRET&steamids=1 failed (K-SECRET)"));
        var client = new SteamWebApiClient(new HttpClient(handler), Key);

        var error = await Assert.ThrowsAsync<SteamApiException>(() => client.GetPlayerSummaryAsync(1UL, Ct));

        Assert.Null(error.StatusCode);
        Assert.DoesNotContain(Key, error.Message);
    }

    [Fact]
    public async Task GetPlayerSummary_returns_null_for_empty_players()
    {
        var (client, _) = NewClient(HttpStatusCode.OK, "{\"response\":{\"players\":[]}}");

        Assert.Null(await client.GetPlayerSummaryAsync(76561197960287930UL, Ct));
    }

    [Fact]
    public async Task GetRealtimeStatsRaw_calls_exact_url_and_returns_body()
    {
        const string body = "{\"match\":{\"server_steam_id\":\"90071996842377339\"},\"teams\":[]}";
        var (client, handler) = NewClient(HttpStatusCode.OK, body);

        var raw = await client.GetRealtimeStatsRawAsync(90071996842377339UL, Ct);

        Assert.Equal(
            "https://api.steampowered.com/IDOTA2MatchStats_570/GetRealtimeStats/v1/?key=K-SECRET&server_steam_id=90071996842377339",
            handler.Requests.Single().ToString());
        Assert.Equal(body, raw);
    }

    [Fact]
    public async Task GetRealtimeStatsRaw_returns_empty_object_text_as_is()
    {
        var (client, _) = NewClient(HttpStatusCode.OK, "{}");

        Assert.Equal("{}", await client.GetRealtimeStatsRawAsync(90071996842377339UL, Ct));
    }

    [Fact]
    public async Task Http_403_throws_SteamApiException_without_key()
    {
        var (client, _) = NewClient(HttpStatusCode.Forbidden, "<html>Forbidden</html>");

        var error = await Assert.ThrowsAsync<SteamApiException>(() => client.GetPlayerSummaryAsync(1UL, Ct));

        Assert.Equal(403, error.StatusCode);
        Assert.DoesNotContain(Key, error.Message);
    }

    [Fact]
    public async Task Http_429_throws_SteamApiException_with_status()
    {
        var (client, _) = NewClient(HttpStatusCode.TooManyRequests, "");

        var error = await Assert.ThrowsAsync<SteamApiException>(() => client.GetRealtimeStatsRawAsync(1UL, Ct));

        Assert.Equal(429, error.StatusCode);
    }

    private static IReadOnlyList<ulong> Ids(int count) =>
        Enumerable.Range(1, count).Select(i => SteamIds.FromAccountId((uint)(1000 + i))).ToList();

    [Fact]
    public async Task Summaries_are_requested_in_one_call_for_ten_ids()
    {
        var (client, handler) = NewClient(HttpStatusCode.OK, Fixture("player-summaries-two.json"));

        var summaries = await client.GetPlayerSummariesAsync(Ids(10), Ct);

        var url = handler.Requests.Single().ToString();
        Assert.StartsWith("https://api.steampowered.com/ISteamUser/GetPlayerSummaries/v2/?key=K-SECRET&steamids=", url);
        Assert.Equal(10, url[(url.IndexOf("steamids=", StringComparison.Ordinal) + 9)..].Split(',').Length);
        Assert.Equal(2, summaries.Count);
        Assert.Equal("Player 1", summaries[0].PersonaName);
        Assert.Equal(3, summaries[0].CommunityVisibilityState);
        Assert.Equal(1500000000L, summaries[0].TimeCreated);
        Assert.Equal(1, summaries[1].CommunityVisibilityState);
        Assert.Null(summaries[1].TimeCreated);
    }

    [Fact]
    public async Task Summaries_split_above_100_ids()
    {
        var handler = new FakeHttpHandler()
            .Respond(HttpStatusCode.OK, Fixture("player-summaries-two.json"))
            .Respond(HttpStatusCode.OK, "{\"response\":{\"players\":[]}}");
        var client = new SteamWebApiClient(new HttpClient(handler), Key);

        var summaries = await client.GetPlayerSummariesAsync(Ids(150), Ct);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(2, summaries.Count);
    }

    [Fact]
    public async Task Summaries_for_no_ids_make_no_call()
    {
        var (client, handler) = NewClient(HttpStatusCode.OK, "{}");

        Assert.Empty(await client.GetPlayerSummariesAsync([], Ct));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Steam_level_parsed()
    {
        var (client, handler) = NewClient(HttpStatusCode.OK, Fixture("steam-level.json"));

        Assert.Equal(7, await client.GetSteamLevelAsync(76561197960266729UL, Ct));
        Assert.Equal(
            "https://api.steampowered.com/IPlayerService/GetSteamLevel/v1/?key=K-SECRET&steamid=76561197960266729",
            handler.Requests.Single().ToString());
    }

    [Fact]
    public async Task Steam_level_missing_returns_null()
    {
        var (client, _) = NewClient(HttpStatusCode.OK, "{\"response\":{}}");

        Assert.Null(await client.GetSteamLevelAsync(1UL, Ct));
    }

    [Fact]
    public async Task Owned_games_reads_count_and_dota_minutes()
    {
        var (client, handler) = NewClient(HttpStatusCode.OK, Fixture("owned-games.json"));

        var games = await client.GetOwnedGamesAsync(76561197960266729UL, Ct);

        Assert.Equal(new OwnedGames(42, 123456), games);
        Assert.Equal(
            "https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?key=K-SECRET&steamid=76561197960266729"
            + "&include_played_free_games=1&include_appinfo=0",
            handler.Requests.Single().ToString());
    }

    [Fact]
    public async Task Owned_games_private_returns_null()
    {
        var (client, _) = NewClient(HttpStatusCode.OK, Fixture("owned-games-private.json"));

        Assert.Null(await client.GetOwnedGamesAsync(1UL, Ct));
    }

    [Fact]
    public async Task Friend_count_counts_entries()
    {
        var (client, handler) = NewClient(HttpStatusCode.OK, Fixture("friend-list.json"));

        Assert.Equal(3, await client.GetFriendCountAsync(76561197960266729UL, Ct));
        Assert.Equal(
            "https://api.steampowered.com/ISteamUser/GetFriendList/v1/?key=K-SECRET&steamid=76561197960266729&relationship=friend",
            handler.Requests.Single().ToString());
    }

    [Fact]
    public async Task Friend_list_401_returns_null()
    {
        var (client, _) = NewClient(HttpStatusCode.Unauthorized, "<html>Unauthorized</html>");

        Assert.Null(await client.GetFriendCountAsync(1UL, Ct));
    }

    [Fact]
    public async Task Realtime_parsed_from_answer()
    {
        var (client, handler) = NewClient(HttpStatusCode.OK, Fixture("realtime-strategy-ten-players.json"));

        var match = await client.GetRealtimeStatsAsync(90071996842377339UL, Ct);

        Assert.Equal(
            "https://api.steampowered.com/IDOTA2MatchStats_570/GetRealtimeStats/v1/?key=K-SECRET&server_steam_id=90071996842377339",
            handler.Requests.Single().ToString());
        Assert.Equal(10, match!.Players.Count);
    }

    [Fact]
    public async Task New_calls_never_leak_key_in_errors()
    {
        var calls = new Func<SteamWebApiClient, Task>[]
        {
            c => c.GetPlayerSummariesAsync([1UL], Ct),
            c => c.GetSteamLevelAsync(1UL, Ct),
            c => c.GetOwnedGamesAsync(1UL, Ct),
            c => c.GetFriendCountAsync(1UL, Ct),
            c => c.GetRealtimeStatsAsync(1UL, Ct),
        };

        foreach (var call in calls)
        {
            var (client, _) = NewClient(HttpStatusCode.InternalServerError, "K-SECRET");
            var error = await Assert.ThrowsAsync<SteamApiException>(() => call(client));
            Assert.Equal(500, error.StatusCode);
            Assert.DoesNotContain(Key, error.Message);
        }
    }

    [Fact]
    public async Task Key_read_on_every_request()
    {
        var key = "FIRST";
        var handler = new FakeHttpHandler()
            .Respond(HttpStatusCode.OK, Fixture("steam-level.json"))
            .Respond(HttpStatusCode.OK, Fixture("steam-level.json"));
        var client = new SteamWebApiClient(new HttpClient(handler), () => key);

        Assert.True(client.HasKey);
        await client.GetSteamLevelAsync(1UL, Ct);
        key = "SECOND";
        await client.GetSteamLevelAsync(1UL, Ct);
        key = "";

        Assert.Contains("key=FIRST&", handler.Requests[0].ToString());
        Assert.Contains("key=SECOND&", handler.Requests[1].ToString());
        Assert.False(client.HasKey);
    }
}
