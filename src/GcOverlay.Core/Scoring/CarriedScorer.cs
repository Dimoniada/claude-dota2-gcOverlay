using GcOverlay.Core.Stats;

namespace GcOverlay.Core.Scoring;

/// <summary>
/// Suspicion that a player is carried by a booster in this match (design 6.3). Rank history isn't in any call the app
/// makes, so "rank rising fast" is left out.
/// </summary>
public sealed class CarriedScorer(ScoreWeights weights)
{
    public Score Score(
        uint accountId,
        PlayerHistory? history,
        IReadOnlyList<PartyLink> links,
        IReadOnlyDictionary<uint, Score> boosterScores,
        IReadOnlyDictionary<uint, string> names)
    {
        var w = weights.Carried;
        var games = history?.Games ?? [];
        var signals = new List<(Reason, double, double)>();
        void Add(Signal signal, double strength, string key, params object[] args) =>
            signals.Add((new Reason(key, args, 0), signal.Weight, strength));

        var partner = links
            .Where(l => l.Involves(accountId))
            .Select(l => (Link: l, Booster: boosterScores.GetValueOrDefault(l.Other(accountId))?.Percent ?? 0))
            .OrderByDescending(p => p.Booster)
            .ThenByDescending(p => p.Link.GamesTogether)
            .FirstOrDefault();

        if (partner.Link is { } link)
        {
            var other = link.Other(accountId);
            var name = names.GetValueOrDefault(other) ?? string.Empty;
            var share = w.QueuesWithBooster.FullAtGames > 0 ? Signal.Clamp((double)link.GamesTogether / w.QueuesWithBooster.FullAtGames) : 1;
            Add(w.QueuesWithBooster, partner.Booster / 100.0 * share, "reason.queuesWith", name, partner.Booster);

            var without = games.Count - link.GamesTogether;
            if (link.GamesTogether >= w.WinsWithPartner.MinGames && without >= w.WinsWithPartner.MinGames)
            {
                var withRate = (double)link.WinsTogether / link.GamesTogether;
                var withoutRate = (double)(games.Count(g => g.Won) - link.WinsTogether) / without;
                Add(w.WinsWithPartner, w.WinsWithPartner.Up(withRate - withoutRate), "reason.winsWith",
                    (int)Math.Round(100 * withRate), name, (int)Math.Round(100 * withoutRate));
            }
        }

        var performance = games.Select(g => g.PerformancePct).OfType<int>().ToList();
        if (performance.Count >= w.PerformanceLow.MinValues && performance.Count > 0)
        {
            var avg = performance.Average();
            Add(w.PerformanceLow, w.PerformanceLow.Down(avg), "reason.performanceLow", (int)Math.Round(avg));
        }

        var limited = history is null || !history.IsMatchDataPublic || games.Count < weights.MinGames;
        return NoisyOr.Build(signals, limited);
    }
}
