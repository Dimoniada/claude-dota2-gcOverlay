using System.Net;
using System.Net.Http.Headers;
using GcOverlay.Core.Stats;
using GcOverlay.Core.Stats.OpenDota;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Stats;

public class OpenDotaClientTests
{
    private const string Key = "OD-SECRET";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "opendota", name));

    private static bool IsProfile(Uri u) =>
        System.Text.RegularExpressions.Regex.IsMatch(u.AbsolutePath, @"/api/players/\d+$");

    private static RoutingHttpHandler Routes(string profile = "profile-public.json", HttpStatusCode benchmarks = HttpStatusCode.OK)
    {
        var handler = new RoutingHttpHandler();
        AddRoutes(handler, profile, benchmarks);
        return handler;
    }

    private static void AddRoutes(RoutingHttpHandler handler, string profile, HttpStatusCode benchmarks) => handler
        .On(IsProfile, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture(profile)))
        .On("/matches?", HttpStatusCode.OK, Fixture("matches.json"))
        .On("/wl", HttpStatusCode.OK, Fixture("wl.json"))
        .On("/peers", HttpStatusCode.OK, Fixture("peers.json"))
        .On("benchmarks?hero_id=", benchmarks, benchmarks == HttpStatusCode.OK ? Fixture("benchmarks-hero-53.json") : "")
        .On("constants/heroes", HttpStatusCode.OK, "{\"1\":{\"localized_name\":\"Anti-Mage\"},\"53\":{\"localized_name\":\"Nature's Prophet\"}}");

    private static OpenDotaClient NewClient(RoutingHttpHandler handler, Func<string?>? key = null) =>
        new(new HttpClient(handler), key ?? (() => null), new CapturingLogger<OpenDotaClient>());

    private static async Task<List<HistoryResult>> Load(OpenDotaClient client, IReadOnlyList<uint> ids, int games = 10)
    {
        var results = new List<HistoryResult>();
        await foreach (var r in client.GetHistoriesAsync(ids, games, Ct))
        {
            results.Add(r);
        }

        return results;
    }

    private static async Task<PlayerHistory> LoadOne(OpenDotaClient client, int games = 10)
    {
        var result = Assert.Single(await Load(client, [1002u], games));
        Assert.Null(result.Error);
        return result.History!;
    }

    [Fact]
    public async Task History_filters_turbo_and_practice_and_takes_n()
    {
        var handler = Routes();

        var history = await LoadOne(NewClient(handler));

        Assert.Equal(10, history.Games.Count);
        Assert.Equal(8000000102UL, history.Games[0].MatchId);
        Assert.DoesNotContain(history.Games, g => g.MatchId is 8000000101UL or 8000000103UL or 8000000104UL);
        Assert.Equal(history.Games.OrderByDescending(g => g.StartTime), history.Games);
        Assert.Contains(handler.Urls, u => u.Contains("/api/players/1002/matches?limit=30&project=hero_id&project=kills", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Match_limit_is_capped_at_150()
    {
        var handler = Routes();

        await LoadOne(NewClient(handler), games: 50);

        Assert.Contains(handler.Urls, u => u.Contains("/matches?limit=150&", StringComparison.Ordinal));
    }

    [Fact]
    public async Task History_maps_side_result_and_ranked()
    {
        var history = await LoadOne(NewClient(Routes()));
        GameRecord Game(ulong id) => history.Games.Single(g => g.MatchId == id);

        var first = Game(8000000102UL);
        Assert.Equal(53, first.HeroId);
        Assert.True(first.IsRadiant);
        Assert.True(first.Won);
        Assert.True(first.IsRanked);
        Assert.Equal((13, 2, 16, 1025), (first.Kills, first.Deaths, first.Assists, first.Gpm));
        Assert.Equal(1, first.PartySize);
        Assert.Null(first.PartyId);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1790890789), first.StartTime);

        Assert.False(Game(8000000105UL).IsRanked);
        Assert.True(Game(8000000105UL).Won);
        Assert.False(Game(8000000106UL).Won);
        Assert.False(Game(8000000108UL).IsRadiant);
        Assert.True(Game(8000000108UL).Won);
    }

    [Fact]
    public async Task History_reads_total_matches_and_rank_tier()
    {
        var history = await LoadOne(NewClient(Routes()));

        Assert.Equal(1002u, history.AccountId);
        Assert.Equal("Pro Player", history.Name);
        Assert.Equal(80, history.RankTier);
        Assert.Equal(3145, history.TotalMatches);
        Assert.True(history.IsMatchDataPublic);
        Assert.Equal(HistoryProvider.OpenDota, history.Provider);
    }

    [Fact]
    public async Task Hidden_profile_sets_match_data_not_public()
    {
        var history = await LoadOne(NewClient(Routes("profile-hidden.json")));

        Assert.False(history.IsMatchDataPublic);
    }

    [Fact]
    public async Task Performance_is_average_of_five_benchmark_percentiles()
    {
        var history = await LoadOne(NewClient(Routes()));

        // Match 8000000102, hero 53, 2375 s: GPM 1025 -> 0.99, XPM 948 -> 0.7878, kills/min 0.3284 -> 0.8225,
        // last hits/min 16.55 -> 0.99, hero damage/min 823.3 -> 0.7205; average 0.8622.
        Assert.Equal(86, history.Games.Single(g => g.MatchId == 8000000102UL).PerformancePct);
        Assert.All(history.Games, g => Assert.NotNull(g.PerformancePct));
    }

    [Fact]
    public async Task Benchmarks_requested_once_per_hero()
    {
        var handler = Routes();

        var results = await Load(NewClient(handler), [1002u, 1003u]);

        Assert.All(results, r => Assert.Null(r.Error));
        Assert.Equal(1, handler.Count("benchmarks?hero_id=53"));
        var heroes = results[0].History!.Games.Select(g => g.HeroId).Distinct().Count();
        Assert.Equal(heroes, handler.Count("benchmarks?hero_id="));
    }

    [Fact]
    public async Task Benchmark_429_makes_player_rate_limited_and_is_not_cached()
    {
        var handler = new RoutingHttpHandler();
        handler.On(u => u.ToString().Contains("benchmarks?hero_id=", StringComparison.Ordinal), _ =>
        {
            var response = RoutingHttpHandler.Response(HttpStatusCode.TooManyRequests, "");
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(12));
            return response;
        });
        AddRoutes(handler, "profile-public.json", HttpStatusCode.OK);
        var client = NewClient(handler);

        var failed = Assert.Single(await Load(client, [1002u]));
        var limited = Assert.IsType<RateLimitedException>(failed.Error);
        Assert.Equal(TimeSpan.FromSeconds(12), limited.RetryAfter);
        Assert.Null(failed.History);

        handler.ClearRoutes();
        AddRoutes(handler, "profile-public.json", HttpStatusCode.OK);
        var retried = await LoadOne(client);

        Assert.Equal(86, retried.Games[0].PerformancePct);
        Assert.True(handler.Count("benchmarks?hero_id=53") >= 2);
    }

    [Fact]
    public async Task Rate_limit_429_gives_rate_limited_result_with_retry_after()
    {
        var handler = new RoutingHttpHandler().On("/matches?", HttpStatusCode.TooManyRequests, "");
        AddRoutes(handler, "profile-public.json", HttpStatusCode.OK);

        var result = Assert.Single(await Load(NewClient(handler), [1002u]));

        var limited = Assert.IsType<RateLimitedException>(result.Error);
        Assert.Equal(TimeSpan.FromSeconds(30), limited.RetryAfter);
        Assert.Equal(429, limited.StatusCode);
        Assert.False(limited.Daily);
    }

    [Fact]
    public async Task Daily_limit_429_is_marked_daily()
    {
        // OpenDota sends the calls left today with every answer; 0 left means waiting won't help until tomorrow.
        var handler = new RoutingHttpHandler().On(u => u.ToString().Contains("/matches?", StringComparison.Ordinal), _ =>
        {
            var response = RoutingHttpHandler.Response(HttpStatusCode.TooManyRequests, "");
            response.Headers.Add("X-Rate-Limit-Remaining-Day", "0");
            return response;
        });
        AddRoutes(handler, "profile-public.json", HttpStatusCode.OK);

        var result = Assert.Single(await Load(NewClient(handler), [1002u]));

        Assert.True(Assert.IsType<RateLimitedException>(result.Error).Daily);
    }

    [Fact]
    public async Task Error_result_for_one_player_does_not_stop_others()
    {
        var handler = new RoutingHttpHandler().On("/players/1003/matches", HttpStatusCode.InternalServerError, "");
        AddRoutes(handler, "profile-public.json", HttpStatusCode.OK);

        var results = await Load(NewClient(handler), [1002u, 1003u]);

        Assert.Equal(2, results.Count);
        Assert.NotNull(results.Single(r => r.AccountId == 1002u).History);
        var error = Assert.IsType<StatsApiException>(results.Single(r => r.AccountId == 1003u).Error);
        Assert.Equal(500, error.StatusCode);
    }

    [Fact]
    public async Task Api_key_sent_when_set_and_never_in_error_text()
    {
        var handler = new RoutingHttpHandler().On("/wl", HttpStatusCode.InternalServerError, Key);
        AddRoutes(handler, "profile-public.json", HttpStatusCode.OK);

        var result = Assert.Single(await Load(NewClient(handler, () => Key), [1002u]));

        Assert.All(handler.Urls, u => Assert.Contains("api_key=OD-SECRET", u));
        Assert.DoesNotContain(Key, result.Error!.Message);
    }

    [Fact]
    public async Task Network_failure_text_never_contains_key()
    {
        var handler = new RoutingHttpHandler().On(_ => true, request =>
            throw new HttpRequestException($"Request to {request.RequestUri} failed ({Key})"));

        var result = Assert.Single(await Load(NewClient(handler, () => Key), [1002u]));

        Assert.IsType<StatsApiException>(result.Error);
        Assert.DoesNotContain(Key, result.Error!.Message);
    }

    [Fact]
    public async Task No_api_key_parameter_without_key()
    {
        var handler = Routes();

        await LoadOne(NewClient(handler));

        Assert.All(handler.Urls, u => Assert.DoesNotContain("api_key", u));
    }

    [Fact]
    public async Task New_opendota_key_used_on_next_request()
    {
        var key = "FIRST";
        var handler = Routes();
        var client = NewClient(handler, () => key);

        await client.GetPeersAsync(1002u, 10, Ct);
        key = "SECOND";
        await client.GetPeersAsync(1002u, 10, Ct);

        Assert.Contains("api_key=FIRST", handler.Urls[0]);
        Assert.Contains("api_key=SECOND", handler.Urls[1]);
    }

    [Fact]
    public async Task Peers_parsed()
    {
        var handler = Routes();

        var peers = await NewClient(handler).GetPeersAsync(1002u, 10, Ct);

        Assert.Equal([new Peer(1003u, 8, 5), new Peer(1004u, 2, 1)], peers);
        Assert.Equal("https://api.opendota.com/api/players/1002/peers?limit=10", handler.Urls.Single());
    }

    [Fact]
    public async Task Hero_names_parsed()
    {
        var names = await NewClient(Routes()).GetHeroNamesAsync(Ct);

        Assert.Equal("Nature's Prophet", names[53]);
        Assert.Equal(2, names.Count);
    }

    [Fact]
    public async Task User_agent_names_the_app()
    {
        var handler = Routes();

        await NewClient(handler).GetPeersAsync(1002u, 10, Ct);

        Assert.StartsWith("gcOverlay/", handler.Requests.Single().Headers.UserAgent.ToString());
    }
}
