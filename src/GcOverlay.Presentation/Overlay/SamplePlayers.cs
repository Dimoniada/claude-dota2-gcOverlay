using GcOverlay.Core.Match;
using GcOverlay.Core.Scoring;
using GcOverlay.Core.Stats;

namespace GcOverlay.Presentation.Overlay;

public static class SamplePlayers
{
    public const string MatchId = "sample";

    private static readonly int[] Heroes = [8, 90, 44, 53, 74, 1, 2, 5, 14, 129];
    private static readonly int[] Boosters = [8, 12, 91, 34, 5, 22, 64, 15, 41, 9];
    private static readonly int?[] Ranks = [54, 72, 31, 80, 45, 65, null, 22, 75, 80];
    private static readonly int[] Levels = [212, 96, 18, 340, 157, 128, 9, 61, 275, 402];

    public static MatchRoster Roster { get; } = new(MatchId, true, null,
        Enumerable.Range(0, 10)
            .Select(i => new RosterPlayer((uint)(900001 + i), $"Player {i + 1}", i < 5 ? 2 : 3, i % 5, Heroes[i], false))
            .ToList());

    public static IReadOnlyList<PlayerStats> Stats(DateTimeOffset now, int gamesPerPlayer)
    {
        var party = new PartyLink(900003u, 900004u, 6, 6);
        return Roster.Players.Select((p, i) =>
        {
            var hidden = i == 6;
            var games = hidden
                ? new List<GameRecord>()
                : Enumerable.Range(0, gamesPerPlayer).Select(g => new GameRecord(
                    (ulong)(7000000000L + (i * 100) + g), now.AddHours(-(g * 5) - 1), p.HeroId ?? 1, p.Team == 2,
                    (g + i) % 3 != 0, g % 2 == 0, 4 + ((g * 7) % 11), 2 + (g % 6), 6 + ((g * 3) % 10), 420 + (g * 37 % 300),
                    35 + ((g * 17 + i * 9) % 60), 1, null)).ToList();
            var history = new PlayerHistory(p.AccountId, p.Name, Ranks[i], !hidden, 1500 + (i * 300), games, HistoryProvider.OpenDota)
            {
                LeaderboardRank = i == 3 ? 1240 : null,
                AccountLevel = Levels[i],
            };
            var links = p.AccountId is 900003u or 900004u ? new[] { party } : [];
            Reason reason = hidden
                ? new Reason("reason.steamAge", [400 + (i * 90)], 0.2)
                : new Reason("reason.record", [games.Count(g => g.Won), games.Count(g => !g.Won)], 0.3);
            var booster = new Score(Boosters[i], [reason], hidden);
            var carried = new Score(p.AccountId == 900004u ? 78 : (i * 7) % 25, [], hidden);
            var steam = new SteamFacts(!hidden, now.AddDays(-400 - (i * 90)), 5 + i, 10 + i, 2000 + (i * 300), 20 + i);
            return new PlayerStats(p.AccountId, LoadStage.Complete, history, steam, booster, carried, links, null, null, null);
        }).ToList();
    }
}
