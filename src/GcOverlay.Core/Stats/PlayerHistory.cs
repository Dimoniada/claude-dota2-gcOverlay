namespace GcOverlay.Core.Stats;

/// <summary>One analyzed game of a player.</summary>
/// <param name="PerformancePct">0–100 compared with players on the same hero (and rank with STRATZ); null when unknown.</param>
/// <param name="PartySize">Size of the player's party in that game, when the source knows it.</param>
/// <param name="PartyId">STRATZ's party ID; the same value for players who queued together.</param>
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

/// <summary>A player's profile facts and recent normal games, newest first.</summary>
/// <param name="IsMatchDataPublic">False when the player's Dota "Expose public match data" setting is off.</param>
/// <param name="Provider">The service that actually supplied this history (it can differ from the one chosen, after a fallback).</param>
public sealed record PlayerHistory(
    uint AccountId,
    string? Name,
    int? RankTier,
    bool IsMatchDataPublic,
    int? TotalMatches,
    IReadOnlyList<GameRecord> Games,
    HistoryProvider Provider)
{
    /// <summary>True when this history came from the fallback because the chosen service's limit was reached.</summary>
    public bool FallbackAfterLimit { get; init; }
}

/// <summary>Someone a player has played with, from OpenDota's peers list.</summary>
public sealed record Peer(uint AccountId, int WithGames, int WithWins);

/// <summary>One player's history, or the error that kept it from loading.</summary>
public sealed record HistoryResult(uint AccountId, PlayerHistory? History, Exception? Error);
