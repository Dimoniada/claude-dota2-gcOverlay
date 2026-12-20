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
}
