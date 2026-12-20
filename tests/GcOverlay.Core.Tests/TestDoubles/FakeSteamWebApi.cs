using GcOverlay.Core.Steam;

namespace GcOverlay.Core.Tests.TestDoubles;

public sealed class FakeSteamWebApi : ISteamWebApi
{
    public bool HasKey { get; set; } = true;

    public Queue<Func<RealtimeMatch?>> Realtime { get; } = new();

    public Func<RealtimeMatch?> DefaultRealtime { get; set; } = () => null;

    public List<ulong> RealtimeCalls { get; } = [];

    public bool CompleteOnThreadPool { get; set; }

    public Dictionary<ulong, PlayerSummary> Summaries { get; } = [];

    private int _summariesCalls;
    private int _factCalls;

    public int SummariesCalls => _summariesCalls;

    public Dictionary<ulong, int?> Levels { get; } = [];

    public Dictionary<ulong, OwnedGames?> Games { get; } = [];

    public Dictionary<ulong, int?> Friends { get; } = [];

    public int FactCalls => _factCalls;

    public bool FailSummaries { get; set; }

    public int SummariesFailureStatus { get; set; } = 403;

    public bool FailFacts { get; set; }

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

    public Task<RealtimeMatch?> GetRealtimeStatsAsync(ulong serverSteamId, CancellationToken ct)
    {
        RealtimeCalls.Add(serverSteamId);
        var answer = Realtime.Count > 0 ? Realtime.Dequeue() : DefaultRealtime;
        return CompleteOnThreadPool ? Task.Run(answer) : Task.FromResult(answer());
    }
}
