using GcOverlay.Core.Stats;

namespace GcOverlay.Core.Scoring;

/// <summary>
/// Finds players of this match who recently played together on the same side. Valve doesn't tell outside apps who
/// is in a party right now, so "party" means "played together recently" (design 6.3).
/// </summary>
public static class PartyDetector
{
    private const int GamesNeededWithoutPartyData = 2;
    private const int MinPeerGames = 2;

    public static IReadOnlyList<PartyLink> Find(
        IReadOnlyDictionary<uint, PlayerHistory> histories,
        IReadOnlyDictionary<uint, IReadOnlyList<Peer>> peers)
    {
        var links = new Dictionary<(uint, uint), PartyLink>();
        var ids = histories.Keys.Order().ToList();
        for (var i = 0; i < ids.Count; i++)
        {
            for (var j = i + 1; j < ids.Count; j++)
            {
                if (FromHistories(histories[ids[i]], histories[ids[j]]) is { } link)
                {
                    links[(link.A, link.B)] = link;
                }
            }
        }

        var roster = histories.Keys.Concat(peers.Keys).ToHashSet();
        foreach (var (owner, list) in peers)
        {
            foreach (var peer in list.Where(p => p.WithGames >= MinPeerGames && p.AccountId != owner && roster.Contains(p.AccountId)))
            {
                var key = (Math.Min(owner, peer.AccountId), Math.Max(owner, peer.AccountId));
                links.TryAdd(key, new PartyLink(key.Item1, key.Item2, peer.WithGames, peer.WithWins));
            }
        }

        return links.Values.OrderBy(l => l.A).ThenBy(l => l.B).ToList();
    }

    private static PartyLink? FromHistories(PlayerHistory a, PlayerHistory b)
    {
        var bGames = b.Games.ToDictionary(g => g.MatchId);
        var proven = new List<GameRecord>();
        var unknown = new List<GameRecord>();
        foreach (var ga in a.Games)
        {
            if (!bGames.TryGetValue(ga.MatchId, out var gb) || ga.IsRadiant != gb.IsRadiant)
            {
                continue;
            }

            if ((ga.PartyId is not null && ga.PartyId == gb.PartyId) || (ga.PartySize > 1 && gb.PartySize > 1))
            {
                proven.Add(ga);
            }
            else if (ga.PartyId is null && gb.PartyId is null && ga.PartySize is null && gb.PartySize is null)
            {
                unknown.Add(ga);
            }
        }

        var together = unknown.Count >= GamesNeededWithoutPartyData ? proven.Concat(unknown).ToList() : proven;
        if (together.Count == 0)
        {
            return null;
        }

        var (low, high) = a.AccountId < b.AccountId ? (a.AccountId, b.AccountId) : (b.AccountId, a.AccountId);
        return new PartyLink(low, high, together.Count, together.Count(g => g.Won));
    }
}
