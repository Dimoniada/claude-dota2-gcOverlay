using GcOverlay.Core.Dota;
using GcOverlay.Core.Steam;
using GcOverlay.Probe;
using Microsoft.Extensions.Time.Testing;

namespace GcOverlay.Probe.Tests;

public class ProbeSessionTests
{
    private const string Key = "K-SECRET";
    private const ulong OwnId = 76561197960287930UL;
    private const ulong ServerId = 90071996842377339UL;
    private const string OwnPlayerGsi =
        "{\"map\":{\"matchid\":\"8640000123\",\"game_state\":\"DOTA_GAMERULES_STATE_STRATEGY_TIME\",\"clock_time\":-38},"
        + "\"player\":{\"steamid\":\"76561197960287930\",\"name\":\"You\"},\"auth\":{\"token\":\"t\"}}";

    private sealed class MemoryRecorder : IProbeRecorder
    {
        public List<(string Source, string Payload)> Entries { get; } = [];
        public List<string> Sources => Entries.Select(e => e.Source).ToList();
        public void Record(string source, string payload) => Entries.Add((source, payload));
    }

    private sealed class FakeSteam : ISteamWebApi
    {
        public Queue<Func<PlayerSummary?>> Summaries { get; } = new();
        public List<ulong> RealtimeCalls { get; } = [];
        public int SummaryCalls { get; private set; }

        public Task<PlayerSummary?> GetPlayerSummaryAsync(ulong steamId64, CancellationToken ct)
        {
            SummaryCalls++;
            return Task.FromResult(Summaries.Count > 0 ? Summaries.Dequeue()() : InGame());
        }

        public Task<string> GetRealtimeStatsRawAsync(ulong serverSteamId, CancellationToken ct)
        {
            RealtimeCalls.Add(serverSteamId);
            return Task.FromResult("{\"teams\":[]}");
        }

        public bool HasKey => true;

        public Task<IReadOnlyList<PlayerSummary>> GetPlayerSummariesAsync(IReadOnlyCollection<ulong> steamIds, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<int?> GetSteamLevelAsync(ulong steamId64, CancellationToken ct) => throw new NotSupportedException();

        public Task<OwnedGames?> GetOwnedGamesAsync(ulong steamId64, CancellationToken ct) => throw new NotSupportedException();

        public Task<int?> GetFriendCountAsync(ulong steamId64, CancellationToken ct) => throw new NotSupportedException();

        public Task<RealtimeMatch?> GetRealtimeStatsAsync(ulong serverSteamId, CancellationToken ct) => throw new NotSupportedException();

        public static PlayerSummary InGame(string raw = "{\"response\":{}}") =>
            new(OwnId, "You", 3, null, "570", ServerId, raw);
    }

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
    private readonly MemoryRecorder _recorder = new();

    private ProbeSession NewSession(ISteamWebApi? steam, ConsoleLogTailer? console = null) =>
        new(steam, console, _recorder, _time, Key);

    private async Task TickAfter(ProbeSession session, int seconds)
    {
        _time.Advance(TimeSpan.FromSeconds(seconds));
        await session.TickAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Records_gsi_then_summary_then_realtime()
    {
        var steam = new FakeSteam();
        var session = NewSession(steam);

        session.OnGsiPayload(OwnPlayerGsi);
        await TickAfter(session, 1);
        await TickAfter(session, 1);

        Assert.Equal(["gsi", "steam.summary", "steam.realtime"], _recorder.Sources.Take(3));
        Assert.Equal([ServerId], steam.RealtimeCalls);
    }

    [Fact]
    public async Task Summary_repeats_every_5_seconds()
    {
        var steam = new FakeSteam();
        var session = NewSession(steam);
        session.OnGsiPayload(OwnPlayerGsi);
        await TickAfter(session, 1);

        for (var i = 0; i < 4; i++)
        {
            await TickAfter(session, 1);
        }

        Assert.Equal(1, steam.SummaryCalls);

        await TickAfter(session, 1);
        Assert.Equal(2, steam.SummaryCalls);
    }

    [Fact]
    public async Task No_steam_calls_without_key()
    {
        var session = NewSession(steam: null);

        session.OnGsiPayload(OwnPlayerGsi);
        await TickAfter(session, 1);
        await TickAfter(session, 10);

        Assert.Equal(["gsi"], _recorder.Sources);
    }

    [Fact]
    public async Task Steam_error_is_recorded_and_probing_continues()
    {
        var steam = new FakeSteam();
        steam.Summaries.Enqueue(() => throw new SteamApiException(403, "GetPlayerSummaries failed with HTTP 403 Forbidden."));
        var session = NewSession(steam);

        session.OnGsiPayload(OwnPlayerGsi);
        await TickAfter(session, 1);
        await TickAfter(session, 5);

        var errorAt = _recorder.Sources.IndexOf("error");
        Assert.True(errorAt > 0);
        Assert.Contains("403", _recorder.Entries[errorAt].Payload);
        Assert.True(_recorder.Sources.IndexOf("steam.summary") > errorAt);
    }

    [Fact]
    public async Task Key_never_reaches_recorder()
    {
        var steam = new FakeSteam();
        steam.Summaries.Enqueue(() => FakeSteam.InGame("{\"echo\":\"key=K-SECRET\"}"));
        var session = NewSession(steam);

        session.OnGsiPayload(OwnPlayerGsi);
        await TickAfter(session, 1);

        Assert.Contains("steam.summary", _recorder.Sources);
        Assert.All(_recorder.Entries, e => Assert.DoesNotContain(Key, e.Payload));
    }

    [Fact]
    public async Task Realtime_stops_after_summary_shows_no_server()
    {
        var steam = new FakeSteam();
        steam.Summaries.Enqueue(() => FakeSteam.InGame());
        for (var i = 0; i < 4; i++)
        {
            steam.Summaries.Enqueue(() => FakeSteam.InGame() with { GameServerSteamId = null });
        }

        var session = NewSession(steam);
        session.OnGsiPayload(OwnPlayerGsi);

        for (var second = 1; second <= 21; second++)
        {
            await TickAfter(session, 1);
        }

        Assert.Equal(5, steam.SummaryCalls);
        Assert.Equal([ServerId], steam.RealtimeCalls);
    }

    [Fact]
    public async Task Console_server_keeps_being_polled_when_summary_shows_no_server()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gco-probe-console-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "console.log");
            File.WriteAllText(path, "");
            var steam = new FakeSteam();
            for (var i = 0; i < 5; i++)
            {
                steam.Summaries.Enqueue(() => FakeSteam.InGame() with { GameServerSteamId = null });
            }

            var session = NewSession(steam, new ConsoleLogTailer(path));
            session.OnGsiPayload(OwnPlayerGsi);
            File.AppendAllText(path, "connecting to MatchID 1 at ServerID [A:1:123:1]\n");

            for (var second = 1; second <= 21; second++)
            {
                await TickAfter(session, 1);
            }

            Assert.Equal(5, steam.SummaryCalls);
            Assert.Equal([ServerId, ServerId, ServerId], steam.RealtimeCalls);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static string Gsi(string matchId, string state, int clock) =>
        $"{{\"map\":{{\"matchid\":\"{matchId}\",\"game_state\":\"{state}\",\"clock_time\":{clock}}},"
        + "\"player\":{\"steamid\":\"76561197960287930\"}}";

    [Fact]
    public void Gsi_after_two_minutes_is_recorded_only_when_state_or_match_changes()
    {
        var session = NewSession(steam: null);

        session.OnGsiPayload(Gsi("M1", "DOTA_GAMERULES_STATE_GAME_IN_PROGRESS", 30));
        session.OnGsiPayload(Gsi("M1", "DOTA_GAMERULES_STATE_GAME_IN_PROGRESS", 130));
        session.OnGsiPayload(Gsi("M1", "DOTA_GAMERULES_STATE_GAME_IN_PROGRESS", 131));
        session.OnGsiPayload(Gsi("M1", "DOTA_GAMERULES_STATE_POST_GAME", 2400));
        session.OnGsiPayload(Gsi("M2", "DOTA_GAMERULES_STATE_GAME_IN_PROGRESS", 500));

        Assert.Equal(3, _recorder.Entries.Count);
        Assert.Contains("\"clock_time\":30", _recorder.Entries[0].Payload);
        Assert.Contains("POST_GAME", _recorder.Entries[1].Payload);
        Assert.Contains("\"M2\"", _recorder.Entries[2].Payload);
    }

    [Fact]
    public async Task Console_server_id_triggers_realtime_call()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gco-probe-console-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "console.log");
            File.WriteAllText(path, "");
            var steam = new FakeSteam();
            var session = NewSession(steam, new ConsoleLogTailer(path));

            File.AppendAllText(path, "connecting to MatchID 1 at ServerID [A:1:123:1]\nunrelated line\n");
            await TickAfter(session, 1);

            Assert.Equal([ServerId], steam.RealtimeCalls);
            Assert.Equal(["console", "steam.realtime"], _recorder.Sources);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
