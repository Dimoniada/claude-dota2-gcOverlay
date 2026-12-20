using GcOverlay.Core.Scoring;
using static GcOverlay.Core.Tests.Scoring.ScoringData;

namespace GcOverlay.Core.Tests.Scoring;

public class CarriedScorerTests
{
    private static readonly Dictionary<uint, string> Names = new() { [1u] = "papich", [2u] = "x1", [3u] = "other" };
    private readonly CarriedScorer _scorer = new(ScoreWeights.Default);

    private static Score Booster(int percent) => new(percent, [], false);

    [Fact]
    public void Carried_by_high_booster_partner()
    {
        var score = _scorer.Score(1u, null, [new PartyLink(1u, 2u, 3, 3)], new Dictionary<uint, Score> { [2u] = Booster(90) }, Names);

        Assert.True(score.Percent >= 54, $"got {score.Percent}");
        Assert.Equal("reason.queuesWith", score.Reasons[0].Key);
        Assert.Equal(["x1", 90], score.Reasons[0].Args);
    }

    [Fact]
    public void Highest_booster_partner_is_used()
    {
        var links = new[] { new PartyLink(1u, 2u, 3, 3), new PartyLink(1u, 3u, 3, 3) };
        var boosters = new Dictionary<uint, Score> { [2u] = Booster(40), [3u] = Booster(80) };

        var score = _scorer.Score(1u, null, links, boosters, Names);

        Assert.Equal(["other", 80], score.Reasons[0].Args);
        Assert.Equal(48, score.Percent);
    }

    [Fact]
    public void Fewer_games_together_weaken_the_signal()
    {
        var score = _scorer.Score(1u, null, [new PartyLink(2u, 1u, 1, 1)], new Dictionary<uint, Score> { [2u] = Booster(90) }, Names);

        Assert.Equal(18, score.Percent);
    }

    [Fact]
    public void Wins_with_partner_signal()
    {
        var together = Enumerable.Range(0, 4).Select(i => Game((ulong)(10 + i), won: true, hero: i + 1, daysAgo: i + 1, partyId: 9));
        var alone = Enumerable.Range(0, 6).Select(i => Game((ulong)(20 + i), won: i < 2, hero: i + 5, daysAgo: i + 5));
        var history = History(1u, together.Concat(alone));

        var score = _scorer.Score(1u, history, [new PartyLink(1u, 2u, 4, 4)], new Dictionary<uint, Score> { [2u] = Booster(0) }, Names);

        var reason = Assert.Single(score.Reasons, r => r.Key == "reason.winsWith");
        Assert.Equal([100, "x1", 33], reason.Args);
        Assert.Equal(30, score.Percent);
    }

    [Fact]
    public void Low_performance_signal()
    {
        var score = _scorer.Score(1u, History(1u, Record(5, 5, perf: 20)), [], new Dictionary<uint, Score>(), Names);

        var reason = Assert.Single(score.Reasons);
        Assert.Equal("reason.performanceLow", reason.Key);
        Assert.Equal([20], reason.Args);
        Assert.Equal(25, score.Percent);
    }

    [Fact]
    public void No_links_no_carried_score_from_partners()
    {
        var score = _scorer.Score(1u, History(1u, Record(5, 5)), [], new Dictionary<uint, Score>(), Names);

        Assert.Equal(0, score.Percent);
        Assert.Empty(score.Reasons);
    }
}
