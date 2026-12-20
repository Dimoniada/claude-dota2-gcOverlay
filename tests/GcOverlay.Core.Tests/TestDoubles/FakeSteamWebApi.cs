using GcOverlay.Core.Steam;

namespace GcOverlay.Core.Tests.TestDoubles;

/// <summary>A scripted Steam Web API: queued live-match answers, per-player profile facts, and call counters.</summary>
public sealed class FakeSteamWebApi : ISteamWebApi
{
    public bool HasKey { get; set; } = true;

    /// <summary>Answers for GetRealtimeStatsAsync, in order. A null function result means "no match"; a throwing function fails the call.</summary>
    public Queue<Func<RealtimeMatch?>> Realtime { get; } = new();

    /// <summary>Answer used when <see cref="Realtime"/> is empty.</summary>
    public Func<RealtimeMatch?> DefaultRealtime { get; set; } = () => null;

    public List<ulong> RealtimeCalls { get; } = [];

    /// <summary>When true, GetRealtimeStatsAsync completes later on a thread-pool thread, like a real network call.</summary>
    public bool CompleteOnThreadPool { get; set; }

    public Dictionary<ulong, PlayerSummary> Summaries { get; } = [];

    private int _summariesCalls;
    private int _factCalls;

    public int SummariesCalls => _summariesCalls;

    public Dictionary<ulong, int?> Levels { get; } = [];

    public Dictionary<ulong, OwnedGames?> Games { get; } = [];

    public Dictionary<ulong, int?> Friends { get; } = [];

    public int FactCalls => _factCalls;

    /// <summary>When true, GetPlayerSummariesAsync fails like a bad key or a Steam outage.</summary>
    public bool FailSummaries { get; set; }

    /// <summary>The HTTP status of that failure: 403 is a rejected key, 429 the limit.</summary>
    public int SummariesFailureStatus { get; set; } = 403;

    /// <summary>When true, the level, games and friends calls fail.</summary>
    public bool FailFacts { get; set; }

    public Task<PlayerSummary?> GetPlayerSummaryAsync(ulong steamId64, CancellationToken ct) =>
        Task.FromResult(Summaries.GetValueOrDefault(steamId64));

    public Task<IReadOnlyList<PlayerSummary>> GetPlayerSummariesAsync(IReadOnlyCollection<ulong> steamIds, CancellationToken ct)
    {
        Interlocked.Increment(ref _summariesCalls);
        if (FailSummaries)
        {
            return Task.FromException<IReadOnlyList<PlayerSummary>>(new SteamApiException(SummariesFailureStatus, "Failed"));
        }

        IReadOnlyList<PlayerSummary> found = steamIds.Where(Summaries.ContainsKey).Select(id => Summaries[id]).ToList();
        return Task.FromResult(found);
    }

    public Task<int?> GetSteamLevelAsync(ulong steamId64, CancellationToken ct)
    {
        Interlocked.Increment(ref _factCalls);
        if (FailFacts)
        {
            return Task.FromException<int?>(new SteamApiException(500, "Server error"));
        }

        return Task.FromResult(Levels.GetValueOrDefault(steamId64));
    }

    public Task<OwnedGames?> GetOwnedGamesAsync(ulong steamId64, CancellationToken ct)
    {
        Interlocked.Increment(ref _factCalls);
        return Task.FromResult(Games.GetValueOrDefault(steamId64));
    }

    public Task<int?> GetFriendCountAsync(ulong steamId64, CancellationToken ct)
    {
        Interlocked.Increment(ref _factCalls);
        return Task.FromResult(Friends.GetValueOrDefault(steamId64));
    }

    public Task<string> GetRealtimeStatsRawAsync(ulong serverSteamId, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<RealtimeMatch?> GetRealtimeStatsAsync(ulong serverSteamId, CancellationToken ct)
    {
        RealtimeCalls.Add(serverSteamId);
        var answer = Realtime.Count > 0 ? Realtime.Dequeue() : DefaultRealtime;
        return CompleteOnThreadPool ? Task.Run(answer) : Task.FromResult(answer());
    }
}
