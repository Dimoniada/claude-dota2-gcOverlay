using GcOverlay.Core.Stats;

namespace GcOverlay.Core.Scoring;

/// <summary>Booster suspicion from a player's recent games and Steam account (design 6.3).</summary>
public sealed class BoosterScorer(ScoreWeights weights, TimeProvider time)
{
    /// <param name="linksToPublicPlayers">Party links between this player and public players of the match.</param>
    /// <param name="names">Nicknames by account, for reason texts.</param>
    public Score Score(
        uint accountId,
        PlayerHistory? history,
        SteamFacts? steam,
        IReadOnlyList<PartyLink> linksToPublicPlayers,
        IReadOnlyDictionary<uint, string> names)
    {
        var w = weights.Booster;
        var games = history?.Games ?? [];
        var n = games.Count;
        var enough = n >= weights.MinGames;
        var signals = new List<(Reason, double, double)>();
        void Add(Signal signal, double strength, string key, params object[] args) =>
            signals.Add((new Reason(key, args, 0), signal.Weight, strength));

        if (enough)
        {
            var wins = games.Count(g => g.Won);
            Add(w.WinRate, w.WinRate.Up((double)wins / n), "reason.record", wins, n - wins);

            var kda = games.Average(g => (double)(g.Kills + g.Assists) / Math.Max(1, g.Deaths));
            Add(w.Kda, w.Kda.Up(kda), "reason.kda", Math.Round(kda, 1));

            var inParty = games.Count(g => g.PartySize > 1 || g.PartyId is not null);
            Add(w.PartyShare, w.PartyShare.Up((double)inParty / n), "reason.partyShare", inParty, n);
        }

        var performance = games.Select(g => g.PerformancePct).OfType<int>().ToList();
        if (performance.Count >= w.Performance.MinValues && performance.Count > 0)
        {
            var avg = performance.Average();
            Add(w.Performance, w.Performance.Up(avg), "reason.performanceHigh", (int)Math.Round(avg));
        }

        if (n >= w.HeroPool.MinGames && n > 0)
        {
            var distinct = games.Select(g => g.HeroId).Distinct().Count();
            Add(w.HeroPool, w.HeroPool.Down((double)distinct / n), "reason.heroPool", distinct, n);
        }

        var medal = RankTiers.MedalKey(history?.RankTier);
        if (history?.TotalMatches is { } total && history.RankTier >= w.LowMatchCount.MinRankTier && medal is not null)
        {
            Add(w.LowMatchCount, w.LowMatchCount.Down(total), "reason.lowMatches", total, new TextKey(medal));
        }

        if (ReturnAfterBreak(games, w.ReturnAfterBreak) is { } comeback)
        {
            Add(w.ReturnAfterBreak, 1, "reason.returnAfterBreak", comeback.Days, comeback.Wins, comeback.Losses);
        }

        if (steam?.AccountCreated is { } created)
        {
            var ageDays = (int)(time.GetUtcNow() - created).TotalDays;
            Add(w.SteamNew, w.SteamNew.Down(ageDays), "reason.steamAge", ageDays);
        }

        if (steam?.Level is { } level)
        {
            Add(w.SteamLevel, w.SteamLevel.Down(level), "reason.steamLevel", level);
        }

        if (steam?.GameCount is { } count)
        {
            Add(w.FewGames, w.FewGames.Down(count), "reason.steamGames", count);
        }

        if (steam?.FriendCount is { } friends)
        {
            Add(w.FewFriends, w.FewFriends.Down(friends), "reason.steamFriends", friends);
        }

        if (steam?.DotaHours is { } hours && history?.RankTier >= w.LowDotaHours.MinRankTier && medal is not null)
        {
            Add(w.LowDotaHours, w.LowDotaHours.Down(hours), "reason.dotaHours", hours, new TextKey(medal));
        }

        var hidden = history is null || !history.IsMatchDataPublic;
        if (hidden && linksToPublicPlayers.FirstOrDefault(l => l.Involves(accountId)) is { } link)
        {
            var partner = link.Other(accountId);
            Add(w.PartnerOfPublic, 1, "reason.partnerOf", names.GetValueOrDefault(partner) ?? string.Empty);
        }

        return NoisyOr.Build(signals, limitedData: hidden || !enough);
    }

    /// <summary>The largest gap between analyzed games, when the games after it are many and mostly won.</summary>
    private static (int Days, int Wins, int Losses)? ReturnAfterBreak(IReadOnlyList<GameRecord> newestFirst, Signal rule)
    {
        var bestGap = TimeSpan.Zero;
        var bestIndex = -1;
        for (var i = 0; i < newestFirst.Count - 1; i++)
        {
            var gap = newestFirst[i].StartTime - newestFirst[i + 1].StartTime;
            if (gap > bestGap)
            {
                bestGap = gap;
                bestIndex = i;
            }
        }

        if (bestIndex < 0 || bestGap.TotalDays < rule.MinGapDays)
        {
            return null;
        }

        var after = newestFirst.Take(bestIndex + 1).ToList();
        var wins = after.Count(g => g.Won);
        return after.Count >= rule.MinGamesAfter && (double)wins / after.Count >= rule.MinWinRate
            ? ((int)bestGap.TotalDays, wins, after.Count - wins)
            : null;
    }
}
