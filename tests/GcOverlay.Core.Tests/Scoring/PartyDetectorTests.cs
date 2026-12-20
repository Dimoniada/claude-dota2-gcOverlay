using GcOverlay.Core.Scoring;
using GcOverlay.Core.Stats;
using static GcOverlay.Core.Tests.Scoring.ScoringData;

namespace GcOverlay.Core.Tests.Scoring;

public class PartyDetectorTests
{
    private static IReadOnlyList<PartyLink> Find(params PlayerHistory[] histories) =>
        PartyDetector.Find(histories.ToDictionary(h => h.AccountId), new Dictionary<uint, IReadOnlyList<Peer>>());

    [Fact]
    public void Party_found_by_shared_match_and_party_id()
    {
        var a = History(1u, [Game(10, won: true, partyId: 77), Game(11, won: false)]);
        var b = History(2u, [Game(10, won: true, partyId: 77), Game(12, won: true)]);

        Assert.Equal([new PartyLink(1u, 2u, 1, 1)], Find(a, b));
    }

    [Fact]
    public void Party_found_by_party_size()
    {
        var a = History(1u, [Game(10, won: false, partySize: 2)]);
        var b = History(2u, [Game(10, won: false, partySize: 2)]);

        Assert.Equal([new PartyLink(1u, 2u, 1, 0)], Find(a, b));
    }

    [Fact]
    public void Party_size_of_one_player_is_not_enough()
    {
        var a = History(1u, [Game(10, won: true, partySize: 2)]);
        var b = History(2u, [Game(10, won: true, partySize: 1)]);

        Assert.Empty(Find(a, b));
    }

    [Fact]
    public void Two_shared_games_needed_without_party_data()
    {
        var once = Find(History(1u, [Game(10, won: true)]), History(2u, [Game(10, won: true)]));
        var twice = Find(
            History(1u, [Game(10, won: true), Game(11, won: false)]),
            History(2u, [Game(10, won: true), Game(11, won: false)]));

        Assert.Empty(once);
        Assert.Equal([new PartyLink(1u, 2u, 2, 1)], twice);
    }

    [Fact]
    public void Opposite_sides_are_not_a_party()
    {
        var a = History(1u, [Game(10, won: true, radiant: true, partyId: 5), Game(11, won: true, radiant: true)]);
        var b = History(2u, [Game(10, won: false, radiant: false, partyId: 5), Game(11, won: false, radiant: false)]);

        Assert.Empty(Find(a, b));
    }

    [Fact]
    public void Party_found_from_peers()
    {
        var histories = new[] { History(1u, []), History(2u, [], isPublic: false), History(3u, []) }.ToDictionary(h => h.AccountId);
        var peers = new Dictionary<uint, IReadOnlyList<Peer>>
        {
            [1u] = [new Peer(2u, 6, 5), new Peer(3u, 1, 1), new Peer(999u, 9, 9)],
        };

        Assert.Equal([new PartyLink(1u, 2u, 6, 5)], PartyDetector.Find(histories, peers));
    }

    [Fact]
    public void Pair_listed_once()
    {
        var a = History(1u, [Game(10, won: true, partyId: 7)]);
        var b = History(2u, [Game(10, won: true, partyId: 7)]);
        var peers = new Dictionary<uint, IReadOnlyList<Peer>>
        {
            [1u] = [new Peer(2u, 4, 3)],
            [2u] = [new Peer(1u, 4, 3)],
        };

        var links = PartyDetector.Find(new[] { a, b }.ToDictionary(h => h.AccountId), peers);

        Assert.Equal([new PartyLink(1u, 2u, 1, 1)], links);
    }
}
