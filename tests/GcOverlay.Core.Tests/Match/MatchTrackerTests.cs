using GcOverlay.Core.Gsi;
using GcOverlay.Core.Match;
using GcOverlay.Core.Steam;
using GcOverlay.Core.Tests.TestDoubles;
using Microsoft.Extensions.Time.Testing;

namespace GcOverlay.Core.Tests.Match;

public class MatchTrackerTests
{
    private const string MatchId = "8000000001";
    private const ulong Server = 90071996842377339UL;
    private static readonly ulong OwnSteamId = SteamIds.FromAccountId(1001u);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeSteamWebApi _steam = new();
    private readonly List<MatchRoster> _rosters = [];
    private readonly List<(MatchPhase Phase, int? Clock)> _phases = [];
    private int _ended;

    private MatchTracker NewTracker()
    {
        var tracker = new MatchTracker(_steam, _time, new CapturingLogger<MatchTracker>());
        tracker.RosterChanged += _rosters.Add;
        tracker.PhaseChanged += (phase, clock) => _phases.Add((phase, clock));
        tracker.MatchEnded += () => _ended++;
        return tracker;
    }

    private static GsiSnapshot Own(string state = "DOTA_GAMERULES_STATE_STRATEGY_TIME", string matchId = MatchId, int? hero = null, int? clock = -30) =>
        new(matchId, state, clock, OwnSteamId, hero, false, []);

    private static GsiSnapshot Spectator(int? heroOfSlot0 = null)
    {
        var players = Enumerable.Range(0, 10)
            .Select(i => new GsiPlayer(i, i < 5 ? 2 : 3, SteamIds.FromAccountId((uint)(1001 + i)), $"P{i}", i == 0 ? heroOfSlot0 : null, null))
            .ToList();
        return new GsiSnapshot(MatchId, "DOTA_GAMERULES_STATE_HERO_SELECTION", -60, null, null, true, players);
    }

    private static RealtimeMatch Live(ulong matchId = 8000000001UL, bool heroes = false, int playerCount = 10) =>
        new(matchId, 3, Enumerable.Range(0, playerCount)
            .Select(i => new RealtimePlayer((uint)(1001 + i), $"P{i}", i < 5 ? 3 : 2, i % 5, heroes ? 10 + i : 0))
            .ToList());

    private async Task TickSeconds(MatchTracker tracker, int seconds)
    {
        for (var i = 0; i < seconds; i++)
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            await tracker.TickAsync(TestContext.Current.CancellationToken);
        }
    }

    [Theory]
    [InlineData("DOTA_GAMERULES_STATE_HERO_SELECTION", MatchPhase.HeroSelection)]
    [InlineData("DOTA_GAMERULES_STATE_STRATEGY_TIME", MatchPhase.StrategyTime)]
    [InlineData("DOTA_GAMERULES_STATE_TEAM_SHOWCASE", MatchPhase.StrategyTime)]
    [InlineData("DOTA_GAMERULES_STATE_PRE_GAME", MatchPhase.PreGame)]
    [InlineData("DOTA_GAMERULES_STATE_GAME_IN_PROGRESS", MatchPhase.InProgress)]
    [InlineData("DOTA_GAMERULES_STATE_POST_GAME", MatchPhase.PostGame)]
    [InlineData("DOTA_GAMERULES_STATE_WAIT_FOR_PLAYERS_TO_LOAD", MatchPhase.None)]
    [InlineData("DOTA_GAMERULES_STATE_WAIT_FOR_MAP_TO_LOAD", MatchPhase.None)]
    [InlineData("SOMETHING_NEW", MatchPhase.None)]
    [InlineData(null, MatchPhase.None)]
    public void Phase_mapping_covers_all_gsi_states(string? state, MatchPhase expected) =>
        Assert.Equal(expected, MatchPhases.FromGsi(state));

    [Fact]
    public void Spectator_roster_comes_from_gsi_with_heroes()
    {
        var tracker = NewTracker();

        tracker.OnGsi(Spectator(heroOfSlot0: 74));

        var roster = Assert.Single(_rosters);
        Assert.True(roster.IsSpectating);
        Assert.Null(roster.OwnTeam);
        Assert.Equal(10, roster.Players.Count);
        Assert.Equal(new RosterPlayer(1001u, "P0", 2, 0, 74, false), roster.Players[0]);
        Assert.Null(roster.Players[1].HeroId);
        Assert.Equal(TrackerStatus.Ready, tracker.Status);
    }

    [Fact]
    public async Task Spectating_makes_no_steam_calls()
    {
        var tracker = NewTracker();
        tracker.OnGsi(Spectator());
        tracker.OnServerId(Server);

        await TickSeconds(tracker, 15);

        Assert.Empty(_steam.RealtimeCalls);
    }

    [Fact]
    public async Task Own_match_polls_every_3s_until_players_appear()
    {
        var tracker = NewTracker();
        tracker.OnGsi(Own("DOTA_GAMERULES_STATE_HERO_SELECTION"));
        tracker.OnServerId(Server);
        _steam.DefaultRealtime = () => Live(playerCount: 0);

        await TickSeconds(tracker, 9);

        Assert.Equal([Server, Server, Server], _steam.RealtimeCalls);
        Assert.Equal(TrackerStatus.WaitingForPlayers, tracker.Status);
        Assert.Empty(_rosters);
    }

    [Fact]
    public async Task Own_match_roster_marks_own_player_and_team()
    {
        var tracker = NewTracker();
        tracker.OnGsi(Own());
        tracker.OnServerId(Server);
        _steam.Realtime.Enqueue(() => Live());

        await TickSeconds(tracker, 1);

        var roster = Assert.Single(_rosters);
        Assert.False(roster.IsSpectating);
        Assert.Equal(MatchId, roster.MatchId);
        Assert.Equal(3, roster.OwnTeam);
        Assert.True(roster.Players.Single(p => p.AccountId == 1001u).IsOwn);
        Assert.Single(roster.Players, p => p.IsOwn);
        Assert.All(roster.Players, p => Assert.Null(p.HeroId));
        Assert.Equal(TrackerStatus.Ready, tracker.Status);
    }

    [Fact]
    public async Task Roster_from_steam_arrives_on_the_callers_thread()
    {
        using var ui = new SingleThreadContext();
        _steam.CompleteOnThreadPool = true;
        _steam.Realtime.Enqueue(() => Live());
        var eventThreads = new List<int>();

        await ui.RunAsync(async () =>
        {
            var tracker = NewTracker();
            tracker.RosterChanged += _ => eventThreads.Add(Environment.CurrentManagedThreadId);
            tracker.StatusChanged += _ => eventThreads.Add(Environment.CurrentManagedThreadId);
            tracker.OnGsi(Own());
            tracker.OnServerId(Server);
            _time.Advance(TimeSpan.FromSeconds(1));
            await tracker.TickAsync(CancellationToken.None);
        });

        Assert.Single(_rosters);
        Assert.NotEmpty(eventThreads);
        Assert.All(eventThreads, id => Assert.Equal(ui.ThreadId, id));
    }

    [Fact]
    public async Task Own_hero_comes_from_gsi_immediately()
    {
        var tracker = NewTracker();
        tracker.OnGsi(Own());
        tracker.OnServerId(Server);
        _steam.Realtime.Enqueue(() => Live());
        await TickSeconds(tracker, 1);

        tracker.OnGsi(Own(hero: 8));

        Assert.Equal(8, _rosters[^1].Players.Single(p => p.IsOwn).HeroId);
        Assert.Equal(2, _rosters.Count);
    }

    [Fact]
    public async Task Polls_every_10s_until_heroes_then_stops()
    {
        var tracker = NewTracker();
        tracker.OnGsi(Own());
        tracker.OnServerId(Server);
        _steam.Realtime.Enqueue(() => Live());
        _steam.Realtime.Enqueue(() => Live());
        _steam.Realtime.Enqueue(() => Live(heroes: true));

        await TickSeconds(tracker, 1);
        await TickSeconds(tracker, 9);
        Assert.Single(_steam.RealtimeCalls);
        await TickSeconds(tracker, 1);
        Assert.Equal(2, _steam.RealtimeCalls.Count);
        await TickSeconds(tracker, 10);
        Assert.Equal(3, _steam.RealtimeCalls.Count);
        await TickSeconds(tracker, 60);

        Assert.Equal(3, _steam.RealtimeCalls.Count);
        Assert.All(_rosters[^1].Players, p => Assert.NotNull(p.HeroId));
        Assert.Equal(10, _rosters[^1].Players.Single(p => p.AccountId == 1001u).HeroId);
    }

    [Fact]
    public async Task Ignores_server_whose_match_id_differs_from_gsi()
    {
        var tracker = NewTracker();
        tracker.OnGsi(Own());
        tracker.OnServerId(Server);
        _steam.DefaultRealtime = () => Live(matchId: 7000000000UL);

        await TickSeconds(tracker, 7);

        Assert.Empty(_rosters);
        Assert.Equal(TrackerStatus.WaitingForPlayers, tracker.Status);
        Assert.Equal(3, _steam.RealtimeCalls.Count);
    }

    [Fact]
    public async Task Failed_call_retried_next_interval()
    {
        var tracker = NewTracker();
        tracker.OnGsi(Own());
        tracker.OnServerId(Server);
        _steam.Realtime.Enqueue(() => throw new SteamApiException(400, "GetRealtimeStats failed with HTTP 400."));
        _steam.Realtime.Enqueue(() => Live());

        await TickSeconds(tracker, 1);
        Assert.Empty(_rosters);
        await TickSeconds(tracker, 3);

        Assert.Equal(2, _steam.RealtimeCalls.Count);
        Assert.Single(_rosters);
    }

    [Fact]
    public async Task New_match_id_resets_and_raises_match_ended()
    {
        var tracker = NewTracker();
        tracker.OnGsi(Own());
        tracker.OnServerId(Server);
        _steam.Realtime.Enqueue(() => Live());
        await TickSeconds(tracker, 1);

        tracker.OnGsi(Own(matchId: "8000000002"));

        Assert.Equal(1, _ended);
        Assert.Equal(TrackerStatus.WaitingForPlayers, tracker.Status);
        _steam.Realtime.Enqueue(() => Live(matchId: 8000000002UL));
        await TickSeconds(tracker, 1);
        Assert.Equal("8000000002", _rosters[^1].MatchId);
    }

    [Fact]
    public async Task Rejected_key_and_steam_limit_are_reported_until_a_call_works()
    {
        var tracker = NewTracker();
        tracker.OnGsi(Own());
        tracker.OnServerId(Server);

        _steam.Realtime.Enqueue(() => throw new SteamApiException(403, "Forbidden"));
        await TickSeconds(tracker, 1);
        Assert.Equal(TrackerStatus.SteamKeyRejected, tracker.Status);

        tracker.OnGsi(Own(clock: -28));
        await TickSeconds(tracker, 1);
        Assert.Equal(TrackerStatus.SteamKeyRejected, tracker.Status);

        _steam.Realtime.Enqueue(() => throw new SteamApiException(429, "Too Many Requests"));
        await TickSeconds(tracker, 2);
        Assert.Equal(TrackerStatus.SteamLimited, tracker.Status);

        _steam.Realtime.Enqueue(() => null);
        await TickSeconds(tracker, 3);
        Assert.Equal(TrackerStatus.WaitingForPlayers, tracker.Status);

        _steam.Realtime.Enqueue(() => Live());
        await TickSeconds(tracker, 3);
        Assert.Equal(TrackerStatus.Ready, tracker.Status);
    }

    [Fact]
    public async Task Loading_state_inside_the_same_match_changes_nothing()
    {
        var tracker = NewTracker();
        tracker.OnGsi(Own("DOTA_GAMERULES_STATE_GAME_IN_PROGRESS", clock: 300));
        tracker.OnServerId(Server);
        _steam.Realtime.Enqueue(() => Live(heroes: true));
        await TickSeconds(tracker, 1);
        var phases = _phases.Count;

        tracker.OnGsi(Own("DOTA_GAMERULES_STATE_WAIT_FOR_MAP_TO_LOAD", clock: null));

        Assert.Equal(0, _ended);
        Assert.Single(_rosters);
        Assert.Equal(phases, _phases.Count);
        Assert.Equal(TrackerStatus.Ready, tracker.Status);
    }

    [Fact]
    public void Leaving_the_match_raises_match_ended()
    {
        var tracker = NewTracker();
        tracker.OnGsi(Own());

        tracker.OnGsi(GsiSnapshot.Empty);

        Assert.Equal(1, _ended);
        Assert.Equal(TrackerStatus.Idle, tracker.Status);
    }

    [Fact]
    public async Task Own_match_without_steam_reports_needs_key()
    {
        _steam.HasKey = false;
        var tracker = NewTracker();
        tracker.OnGsi(Own());
        tracker.OnServerId(Server);

        await TickSeconds(tracker, 10);

        Assert.Equal(TrackerStatus.NeedsSteamKey, tracker.Status);
        Assert.Empty(_steam.RealtimeCalls);
    }

    [Fact]
    public async Task Steam_key_added_mid_match_starts_polling()
    {
        _steam.HasKey = false;
        var tracker = NewTracker();
        tracker.OnGsi(Own());
        tracker.OnServerId(Server);
        await TickSeconds(tracker, 5);

        _steam.HasKey = true;
        _steam.Realtime.Enqueue(() => Live());
        await TickSeconds(tracker, 1);

        Assert.Single(_steam.RealtimeCalls);
        Assert.Single(_rosters);
    }

    [Fact]
    public void Roster_changed_not_raised_when_nothing_changed()
    {
        var tracker = NewTracker();

        tracker.OnGsi(Spectator());
        tracker.OnGsi(Spectator());
        tracker.OnGsi(Spectator(heroOfSlot0: 74));

        Assert.Equal(2, _rosters.Count);
    }

    [Fact]
    public void Phase_changes_reported_once_each()
    {
        var tracker = NewTracker();

        tracker.OnGsi(Own(clock: -30));
        tracker.OnGsi(Own(clock: -30));
        tracker.OnGsi(Own("DOTA_GAMERULES_STATE_PRE_GAME", clock: -5));

        Assert.Equal([(MatchPhase.StrategyTime, -30), (MatchPhase.PreGame, -5)], _phases);
    }

    [Fact]
    public async Task Custom_game_without_a_player_list_says_so_and_never_asks_steam()
    {
        var tracker = NewTracker();

        tracker.OnGsi(Own(state: "DOTA_GAMERULES_STATE_GAME_IN_PROGRESS", clock: 300) with { CustomGame = "dark_carnival" });
        tracker.OnServerId(Server);
        await TickSeconds(tracker, 10);

        Assert.Equal(TrackerStatus.CustomGameNoPlayers, tracker.Status);
        Assert.Empty(_steam.RealtimeCalls);
        Assert.Empty(_rosters);
    }

    [Fact]
    public async Task Custom_game_needs_no_steam_key_to_say_so()
    {
        _steam.HasKey = false;
        var tracker = NewTracker();

        tracker.OnGsi(Own(state: "DOTA_GAMERULES_STATE_GAME_IN_PROGRESS", clock: 300) with { CustomGame = "dark_carnival" });
        await TickSeconds(tracker, 5);

        Assert.Equal(TrackerStatus.CustomGameNoPlayers, tracker.Status);
    }

    [Fact]
    public void Spectated_custom_game_with_players_still_shows_them()
    {
        var tracker = NewTracker();

        tracker.OnGsi(Spectator() with { CustomGame = "dark_carnival" });

        Assert.Equal(TrackerStatus.Ready, tracker.Status);
        Assert.Equal(10, _rosters[^1].Players.Count);
    }
}
