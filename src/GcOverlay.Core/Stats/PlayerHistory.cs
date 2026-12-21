namespace GcOverlay.Core.Stats;

public sealed record GameRecord(
    ulong MatchId,
    DateTimeOffset StartTime,
    int HeroId,
    bool IsRadiant,
    bool Won,
    bool IsRanked,
    int Kills,
    int Deaths,
    int Assists,
    int Gpm,
    int? PerformancePct,
    int? PartySize,
    long? PartyId);

public sealed record PlayerHistory(
    uint AccountId,
    string? Name,
    int? RankTier,
    bool IsMatchDataPublic,
    int? TotalMatches,
    IReadOnlyList<GameRecord> Games,
    HistoryProvider Provider)
{
    public bool FallbackAfterLimit { get; init; }

    public int? LeaderboardRank { get; init; }

    public int? AccountLevel { get; init; }

    public int? SmurfFlag { get; init; }
}

public sealed record Peer(uint AccountId, int WithGames, int WithWins);

public sealed record HistoryResult(uint AccountId, PlayerHistory? History, Exception? Error);
