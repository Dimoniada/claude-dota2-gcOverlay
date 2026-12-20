using GcOverlay.Core.Stats;

namespace GcOverlay.Core.Tests.Scoring;

/// <summary>Builders for scoring tests.</summary>
internal static class ScoringData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    public static GameRecord Game(
        ulong matchId,
        bool won,
        int hero = 1,
        int? perf = null,
        bool radiant = true,
        int daysAgo = 1,
        int kills = 5,
        int deaths = 5,
        int assists = 5,
        int? partySize = null,
        long? partyId = null) =>
        new(matchId, Now.AddDays(-daysAgo).AddMinutes(-(int)(matchId % 1000)), hero, radiant, won, true, kills, deaths, assists, 500, perf, partySize, partyId);

    public static PlayerHistory History(uint id, IEnumerable<GameRecord> games, bool isPublic = true, int? rankTier = 45, int? total = 3000) =>
        new(id, $"P{id}", rankTier, isPublic, total, games.ToList(), HistoryProvider.OpenDota);

    /// <summary><paramref name="wins"/> wins then losses, newest first, each on a different hero, 50% performance.</summary>
    public static List<GameRecord> Record(int wins, int losses, int? perf = 50) =>
        Enumerable.Range(0, wins + losses)
            .Select(i => Game((ulong)(100 + i), won: i < wins, hero: i + 1, perf: perf, daysAgo: i + 1, kills: 4, deaths: 6, assists: 6))
            .ToList();
}
