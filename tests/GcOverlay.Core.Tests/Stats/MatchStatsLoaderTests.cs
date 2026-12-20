using GcOverlay.Core.Match;
using GcOverlay.Core.Scoring;
using GcOverlay.Core.Stats;
using GcOverlay.Core.Steam;
using GcOverlay.Core.Tests.TestDoubles;
using Microsoft.Extensions.Time.Testing;
using static GcOverlay.Core.Tests.Scoring.ScoringData;

namespace GcOverlay.Core.Tests.Stats;

public class MatchStatsLoaderTests
{
    private const uint Own = 1001u;
    private static readonly IReadOnlyList<uint> Ids = Enumerable.Range(1001, 10).Select(i => (uint)i).ToList();

    private readonly FakeTimeProvider _time = new(Now);
    private readonly FakeHistoryClientFactory _factory = new();
    private readonly FakeSteamWebApi _steam = new();
    private readonly FakeOpenDotaApi _openDota = new();
    private readonly RecordingProgress _progress = new();
    private readonly PlayerDataCache _cache;
    private readonly MatchStatsLoader _loader;

    public MatchStatsLoaderTests()
    {
        _cache = new PlayerDataCache(_time);
        _loader = new MatchStatsLoader(
            _factory, _steam, _openDota,
            new BoosterScorer(ScoreWeights.Default, _time), new CarriedScorer(ScoreWeights.Default),
            _cache, _time, new CapturingLogger<MatchStatsLoader>());
    }

    private sealed class RecordingProgress : IProgress<PlayerStats>
    {
        private readonly Lock _gate = new();
        private readonly List<PlayerStats> _reports = [];

        public IReadOnlyList<PlayerStats> Reports
        {
            get
            {
                lock (_gate)
                {
                    return [.. _reports];
                }
            }
        }

        public void Report(PlayerStats value)
        {
            lock (_gate)
            {
                _reports.Add(value);
            }
        }

        public PlayerStats? Last(uint id) => Reports.LastOrDefault(r => r.AccountId == id);
    }

    private static MatchRoster Roster() => new("8000000001", false, 2,
        Ids.Select((id, i) => new RosterPlayer(id, $"P{id}", i < 5 ? 2 : 3, i % 5, null, id == Own)).ToList());

    private static LoadRequest Request(HistorySite site = HistorySite.OpenDota, bool token = false) =>
        new(Roster(), 10, site, token);

    private Task Load(LoadRequest? request = null, CancellationToken? ct = null) =>
        _loader.LoadAsync(request ?? Request(), _progress, ct ?? TestContext.Current.CancellationToken);

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var i = 0; i < 300 && !condition(); i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(condition(), "condition not reached in time");
    }

    /// <summary>Waits until <paramref name="id"/> reports a retry due 30 s from the fake clock's now, then lets that time pass.</summary>
    private async Task PassOneRetry(uint id)
    {
        var due = _time.GetUtcNow().AddSeconds(30);
        await WaitUntil(() => _progress.Last(id) is { Stage: LoadStage.Failed } s && s.RetryAt == due);
        _time.Advance(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task Reports_known_for_all_then_games_loaded_then_complete()
    {
        await Load();

        foreach (var id in Ids)
        {
            var stages = _progress.Reports.Where(r => r.AccountId == id).Select(r => r.Stage).ToList();
            Assert.Equal(LoadStage.Known, stages[0]);
            Assert.Contains(LoadStage.GamesLoaded, stages);
            Assert.Equal(LoadStage.Complete, stages[^1]);
            Assert.True(stages.IndexOf(LoadStage.GamesLoaded) < stages.LastIndexOf(LoadStage.Complete));
        }

        Assert.Equal(10, _progress.Reports.Take(10).Select(r => r.AccountId).Distinct().Count());
    }

    [Fact]
    public async Task Own_player_gets_no_scores()
    {
        await Load();

        var own = _progress.Last(Own)!;
        Assert.NotNull(own.History);
        Assert.Null(own.Booster);
        Assert.Null(own.Carried);
        Assert.NotNull(_progress.Last(1002u)!.Booster);
        Assert.NotNull(_progress.Last(1002u)!.Carried);
    }

    [Fact]
    public async Task One_summaries_call_for_all_players()
    {
        _steam.Summaries[SteamIds.FromAccountId(1002u)] = new PlayerSummary(SteamIds.FromAccountId(1002u), "P", 1, null, null, null, "{}");

        await Load();

        Assert.Equal(1, _steam.SummariesCalls);
        Assert.False(_progress.Last(1002u)!.Steam!.ProfilePublic);
    }

    [Fact]
    public async Task Failed_summaries_call_leaves_steam_unknown_and_retries_next_load()
    {
        // A mistyped key or a Steam outage must not show every profile as hidden for 30 minutes.
        _steam.FailSummaries = true;
        await Load();
        Assert.Null(_progress.Last(1002u)!.Steam);
        Assert.Equal(0, _steam.FactCalls);

        _steam.FailSummaries = false;
        _steam.Summaries[SteamIds.FromAccountId(1002u)] = new PlayerSummary(SteamIds.FromAccountId(1002u), "P", 3, null, null, null, "{}");
        await Load();

        Assert.Equal(2, _steam.SummariesCalls);
        Assert.True(_progress.Last(1002u)!.Steam!.ProfilePublic);
    }

    [Fact]
    public async Task Failed_profile_calls_are_not_cached()
    {
        _steam.FailFacts = true;
        await Load();
        Assert.Null(_progress.Last(1003u)!.Steam!.Level);
        var callsAfterFirstLoad = _steam.FactCalls;

        _steam.FailFacts = false;
        _steam.Levels[SteamIds.FromAccountId(1003u)] = 0;
        await Load();

        Assert.True(_steam.FactCalls > callsAfterFirstLoad);
        Assert.Equal(0, _progress.Last(1003u)!.Steam!.Level);
    }

    [Fact]
    public async Task Steam_facts_fetched_for_every_player_but_owner()
    {
        _steam.Levels[SteamIds.FromAccountId(1003u)] = 0;
        _steam.Games[SteamIds.FromAccountId(1003u)] = new OwnedGames(1, 600);
        _steam.Friends[SteamIds.FromAccountId(1003u)] = 2;

        await Load();

        Assert.Equal(9 * 3, _steam.FactCalls);
        var facts = _progress.Last(1003u)!.Steam!;
        Assert.Equal((0, 1, 10, 2), (facts.Level, facts.GameCount, facts.DotaHours, facts.FriendCount));
        Assert.Contains(_progress.Last(1003u)!.Booster!.Reasons, r => r.Key == "reason.steamLevel");
    }

    [Fact]
    public async Task Hidden_player_gets_limited_score()
    {
        _factory.OpenDota.Answers[1004u] = () => new HistoryResult(1004u, History(1004u, [], isPublic: false), null);

        await Load();

        Assert.True(_progress.Last(1004u)!.Booster!.LimitedData);
    }

    [Fact]
    public async Task Peer_lists_are_cached_like_histories()
    {
        // A reload (e.g. "Games to analyze" changed and then Cancel) must not ask OpenDota for every peer list again.
        _factory.OpenDota.Answers[1004u] = () => new HistoryResult(1004u, History(1004u, [], isPublic: false), null);
        _openDota.Peers[1002u] = [new Peer(1004u, 5, 4)];

        await Load();
        await Load();

        Assert.Equal(9, _openDota.PeerCalls.Count);
        Assert.Contains(_progress.Last(1004u)!.Booster!.Reasons, r => r.Key == "reason.partnerOf");
    }

    [Fact]
    public async Task Peers_fetched_only_when_someone_is_hidden()
    {
        await Load();
        Assert.Empty(_openDota.PeerCalls);

        _factory.OpenDota.Answers[1004u] = () => new HistoryResult(1004u, History(1004u, [], isPublic: false), null);
        _openDota.Peers[1002u] = [new Peer(1004u, 5, 4)];
        _cache.Clear();
        await Load();

        Assert.Equal(9, _openDota.PeerCalls.Count);
        Assert.DoesNotContain(1004u, _openDota.PeerCalls);
        Assert.Contains(_progress.Last(1004u)!.Booster!.Reasons, r => r.Key == "reason.partnerOf");
    }

    [Fact]
    public async Task Carried_reported_after_first_round()
    {
        var together = Enumerable.Range(0, 5).Select(i => Game((ulong)(500 + i), won: true, hero: i + 1, daysAgo: i + 1, partyId: 9)).ToList();
        _factory.OpenDota.Answers[1002u] = () => new HistoryResult(1002u, History(1002u, together.Select(g => g with { Kills = 20, Deaths = 1 })), null);
        _factory.OpenDota.Answers[1003u] = () => new HistoryResult(1003u, History(1003u, together), null);

        await Load();

        var carried = _progress.Last(1003u)!;
        Assert.Equal(LoadStage.Complete, carried.Stage);
        Assert.Contains(carried.Party, l => l.Involves(1002u));
        Assert.Contains(carried.Carried!.Reasons, r => r.Key == "reason.queuesWith");
        Assert.DoesNotContain(_progress.Reports, r => r.Stage == LoadStage.Complete && r.Carried is null && r.AccountId != Own);
    }

    [Fact]
    public async Task Rate_limited_player_retries_after_delay()
    {
        var attempts = 0;
        _factory.OpenDota.Answers[1005u] = () => ++attempts == 1
            ? new HistoryResult(1005u, null, new RateLimitedException("OpenDota", TimeSpan.FromSeconds(30)))
            : new HistoryResult(1005u, History(1005u, Record(3, 3)), null);

        var load = Load();
        await WaitUntil(() => _progress.Last(1005u)?.Stage == LoadStage.Failed);
        var failed = _progress.Last(1005u)!;
        Assert.Equal("error.rateLimited", failed.ErrorKey);
        Assert.Equal("OpenDota", failed.ErrorSource);
        Assert.Equal(Now.AddSeconds(30), failed.RetryAt);

        await PassOneRetry(1005u);
        await load;

        Assert.NotNull(_progress.Last(1005u)!.History);
        Assert.Equal(LoadStage.Complete, _progress.Last(1005u)!.Stage);
    }

    [Fact]
    public async Task Daily_limit_stops_retrying_and_says_so()
    {
        _factory.OpenDota.Answers[1005u] = () =>
            new HistoryResult(1005u, null, new RateLimitedException("OpenDota", TimeSpan.FromSeconds(30), daily: true));

        var load = Load();
        await WaitUntil(() => _progress.Last(1005u)?.Stage == LoadStage.Failed);

        var failed = _progress.Last(1005u)!;
        Assert.Equal(("error.dailyLimit", "OpenDota"), (failed.ErrorKey, failed.ErrorSource));
        Assert.Null(failed.RetryAt);
        await load.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(1, _factory.OpenDota.Calls.Count(c => c.Contains(1005u)));
    }

    [Fact]
    public async Task Rejected_steam_key_or_limit_travels_with_the_stats()
    {
        _steam.FailSummaries = true;
        await Load();
        Assert.Equal(SteamIssue.KeyRejected, _progress.Last(1002u)!.SteamIssue);

        _steam.SummariesFailureStatus = 429;
        await Load();
        Assert.Equal(SteamIssue.Limited, _progress.Last(1002u)!.SteamIssue);
    }

    [Fact]
    public async Task Other_players_finish_while_one_fails()
    {
        _factory.OpenDota.Answers[1005u] = () => new HistoryResult(1005u, null, new StatsApiException("boom", 500));

        var load = Load();
        await WaitUntil(() => _progress.Reports.Count(r => r.Stage == LoadStage.Complete) >= 9);

        Assert.All(Ids.Where(id => id != 1005u), id => Assert.Equal(LoadStage.Complete, _progress.Last(id)!.Stage));
        Assert.Equal("error.loadFailed", _progress.Last(1005u)!.ErrorKey);
        Assert.False(load.IsCompleted);
        for (var i = 0; i < 5; i++)
        {
            await PassOneRetry(1005u);
        }

        await load;
    }

    [Fact]
    public async Task Gives_up_after_five_retries()
    {
        var attempts = 0;
        _factory.OpenDota.Answers[1005u] = () =>
        {
            attempts++;
            return new HistoryResult(1005u, null, new StatsApiException("boom", 500));
        };

        var load = Load();
        for (var i = 0; i < 5; i++)
        {
            await PassOneRetry(1005u);
        }

        await load;

        Assert.Equal(6, attempts);
        Assert.Equal(LoadStage.Failed, _progress.Last(1005u)!.Stage);
        Assert.Null(_progress.Last(1005u)!.RetryAt);
    }

    [Fact]
    public async Task Carried_computed_after_first_round_and_updated_late()
    {
        var together = Enumerable.Range(0, 5).Select(i => Game((ulong)(500 + i), won: true, hero: i + 1, daysAgo: i + 1, partyId: 9)).ToList();
        var attempts = 0;
        _factory.OpenDota.Answers[1002u] = () => ++attempts == 1
            ? new HistoryResult(1002u, null, new StatsApiException("boom", 500))
            : new HistoryResult(1002u, History(1002u, together.Select(g => g with { Kills = 20, Deaths = 1 })), null);
        _factory.OpenDota.Answers[1003u] = () => new HistoryResult(1003u, History(1003u, together), null);

        var load = Load();
        await WaitUntil(() => _progress.Last(1003u)?.Stage == LoadStage.Complete);
        Assert.DoesNotContain(_progress.Last(1003u)!.Carried!.Reasons, r => r.Key == "reason.queuesWith");

        await PassOneRetry(1002u);
        await load;

        Assert.Contains(_progress.Last(1003u)!.Carried!.Reasons, r => r.Key == "reason.queuesWith");
    }

    [Fact]
    public async Task Results_for_a_replaced_roster_are_dropped()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        _factory.OpenDota.Answers[1005u] = () => new HistoryResult(1005u, null, new StatsApiException("boom", 500));

        var load = Load(ct: cts.Token);
        await WaitUntil(() => _progress.Last(1005u)?.Stage == LoadStage.Failed);
        cts.Cancel();
        var countAtCancel = _progress.Reports.Count;
        _factory.OpenDota.Answers[1005u] = () => new HistoryResult(1005u, History(1005u, Record(3, 3)), null);
        _time.Advance(TimeSpan.FromMinutes(5));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => load);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal(countAtCancel, _progress.Reports.Count);
    }

    [Fact]
    public async Task Cached_history_used_within_30_minutes()
    {
        await Load();
        _time.Advance(TimeSpan.FromMinutes(29));

        await Load();

        Assert.Single(_factory.OpenDota.Calls);
    }

    [Fact]
    public async Task Cache_expires_after_30_minutes()
    {
        await Load();
        _time.Advance(TimeSpan.FromMinutes(31));

        await Load();

        Assert.Equal(2, _factory.OpenDota.Calls.Count);
    }

    [Fact]
    public async Task Fallback_history_found_in_cache_on_reload()
    {
        foreach (var id in Ids)
        {
            _factory.Stratz.Answers[id] = () => new HistoryResult(id, History(id, Record(3, 3)), null);
        }

        await Load(Request(HistorySite.Stratz, token: true));
        await Load(Request(HistorySite.Stratz, token: true));

        Assert.Single(_factory.Stratz.Calls);
        Assert.All(_factory.Sources, s => Assert.Equal(HistoryProvider.Stratz, s.Provider));
    }

    [Fact]
    public async Task Works_without_steam_key()
    {
        _steam.HasKey = false;

        await Load();

        Assert.Equal(0, _steam.SummariesCalls);
        Assert.Equal(0, _steam.FactCalls);
        Assert.All(Ids.Where(id => id != Own), id => Assert.NotNull(_progress.Last(id)!.Booster));
        Assert.Null(_progress.Last(1002u)!.Steam);
    }
}
