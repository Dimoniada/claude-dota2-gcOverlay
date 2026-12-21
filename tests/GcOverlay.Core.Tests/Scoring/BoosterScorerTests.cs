using GcOverlay.Core.Scoring;
using GcOverlay.Core.Stats;
using Microsoft.Extensions.Time.Testing;
using static GcOverlay.Core.Tests.Scoring.ScoringData;

namespace GcOverlay.Core.Tests.Scoring;

public class BoosterScorerTests
{
    private static readonly Dictionary<uint, string> Names = new() { [2u] = "x1" };
    private readonly BoosterScorer _scorer = new(ScoreWeights.Default, new FakeTimeProvider(Now));

    private Score ScoreOf(PlayerHistory? history, SteamFacts? steam = null, IReadOnlyList<PartyLink>? links = null) =>
        _scorer.Score(1u, history, steam, links ?? [], Names);

    [Fact]
    public void Ten_wins_in_ten_scores_high_with_record_reason()
    {
        var score = ScoreOf(History(1u, Record(10, 0, perf: null)));

        Assert.True(score.Percent >= 45, $"got {score.Percent}");
        Assert.Equal("reason.record", score.Reasons[0].Key);
        Assert.Equal([10, 0], score.Reasons[0].Args);
        Assert.False(score.LimitedData);
    }

    [Fact]
    public void Win_rate_ignored_below_min_games()
    {
        var score = ScoreOf(History(1u, Record(4, 0, perf: null)));

        Assert.DoesNotContain(score.Reasons, r => r.Key == "reason.record");
        Assert.True(score.LimitedData);
    }

    [Fact]
    public void Stratz_smurf_flag_adds_a_strong_reason()
    {
        var plain = ScoreOf(History(1u, Record(5, 5)));
        var flagged = ScoreOf(History(1u, Record(5, 5)) with { SmurfFlag = 2 });

        Assert.Equal("reason.smurfFlag", flagged.Reasons[0].Key);
        Assert.True(flagged.Percent >= plain.Percent + 35, $"plain {plain.Percent}, flagged {flagged.Percent}");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(null)]
    public void No_smurf_flag_adds_nothing(int? flag) =>
        Assert.DoesNotContain(ScoreOf(History(1u, Record(5, 5)) with { SmurfFlag = flag }).Reasons, r => r.Key == "reason.smurfFlag");

    [Fact]
    public void Average_player_scores_low()
    {
        var score = ScoreOf(History(1u, Record(5, 5)));

        Assert.True(score.Percent < 10, $"got {score.Percent}");
    }

    [Fact]
    public void High_performance_adds_reason()
    {
        var score = ScoreOf(History(1u, Record(5, 5, perf: 90)));

        Assert.Contains(score.Reasons, r => r.Key == "reason.performanceHigh" && Equals(r.Args[0], 90));
    }

    [Fact]
    public void Reasons_capped_at_three_strongest_first()
    {
        var games = Enumerable.Range(0, 10)
            .Select(i => Game((ulong)(100 + i), won: true, hero: 1 + (i % 2), perf: 95, daysAgo: i + 1, kills: 15, deaths: 1, assists: 10, partySize: 2))
            .ToList();
        var steam = new SteamFacts(true, Now.AddDays(-30), 0, 1, 50, 0);

        var score = ScoreOf(History(1u, games, rankTier: 75, total: 200), steam);

        Assert.Equal(3, score.Reasons.Count);
        Assert.Equal(score.Reasons.OrderByDescending(r => r.Strength), score.Reasons);
        Assert.True(score.Percent >= 90, $"got {score.Percent}");
    }

    [Fact]
    public void Low_match_count_names_the_medal()
    {
        var score = ScoreOf(History(1u, Record(5, 5), rankTier: 61, total: 300));

        var reason = Assert.Single(score.Reasons, r => r.Key == "reason.lowMatches");
        Assert.Equal([300, new TextKey("rank.ancient")], reason.Args);
    }

    [Fact]
    public void Hidden_profile_uses_steam_facts_and_marks_limited()
    {
        var steam = new SteamFacts(false, Now.AddDays(-100), 1, 2, null, 3);

        var score = ScoreOf(History(1u, [], isPublic: false), steam);

        Assert.True(score.LimitedData);
        Assert.Equal(36, score.Percent);
        Assert.Equal(["reason.steamAge", "reason.steamLevel", "reason.steamGames"], score.Reasons.Select(r => r.Key));
        Assert.Equal([100], score.Reasons[0].Args);
    }

    [Fact]
    public void Hidden_profile_partner_of_public_player()
    {
        var score = ScoreOf(History(1u, [], isPublic: false), links: [new PartyLink(1u, 2u, 4, 3)]);

        var reason = Assert.Single(score.Reasons);
        Assert.Equal("reason.partnerOf", reason.Key);
        Assert.Equal(["x1"], reason.Args);
        Assert.Equal(20, score.Percent);
    }

    [Fact]
    public void Low_dota_hours_at_high_rank()
    {
        var score = ScoreOf(History(1u, Record(5, 5), rankTier: 72), new SteamFacts(true, null, null, null, 300, null));

        var reason = Assert.Single(score.Reasons, r => r.Key == "reason.dotaHours");
        Assert.Equal([300, new TextKey("rank.divine")], reason.Args);
    }

    [Fact]
    public void Return_after_break_detected()
    {
        var recent = Enumerable.Range(0, 5).Select(i => Game((ulong)(200 + i), won: true, hero: i + 1, daysAgo: i + 1));
        var older = Enumerable.Range(0, 5).Select(i => Game((ulong)(300 + i), won: i % 2 == 0, hero: i + 10, daysAgo: 70 + i));

        var score = ScoreOf(History(1u, recent.Concat(older)));

        var reason = Assert.Single(score.Reasons, r => r.Key == "reason.returnAfterBreak");
        Assert.Equal(65, reason.Args[0]);
        Assert.Equal([5, 0], reason.Args.Skip(1));
    }

    [Fact]
    public void No_history_and_no_steam_gives_zero_limited()
    {
        var score = ScoreOf(null);

        Assert.Equal(0, score.Percent);
        Assert.Empty(score.Reasons);
        Assert.True(score.LimitedData);
    }
}
