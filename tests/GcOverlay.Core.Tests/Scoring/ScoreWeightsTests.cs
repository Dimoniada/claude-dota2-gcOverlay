using GcOverlay.Core.Scoring;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Scoring;

public class ScoreWeightsTests
{
    [Fact]
    public void Shipped_json_equals_defaults() =>
        Assert.Equal(ScoreWeights.Default, ScoreWeights.Load(Path.Combine(AppContext.BaseDirectory, "score-weights.json")));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{ broken")]
    [InlineData("[]")]
    public void Broken_weights_file_falls_back_to_defaults(string? content)
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "score-weights.json");
        if (content is not null)
        {
            File.WriteAllText(path, content);
        }

        Assert.Equal(ScoreWeights.Default, ScoreWeights.Load(path));
    }

    [Fact]
    public void Misspelled_signal_falls_back_to_its_default_and_keeps_the_rest()
    {
        // The owner edits this file by hand; a typo in one signal name must not stop all scoring.
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "score-weights.json");
        File.WriteAllText(path, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "score-weights.json"))
            .Replace("\"winRate\": { \"weight\": 0.45", "\"winrate\": { \"weight\": 0.9", StringComparison.Ordinal)
            .Replace("\"kda\": { \"weight\": 0.2", "\"kda\": { \"weight\": 0.3", StringComparison.Ordinal));

        var loaded = ScoreWeights.Load(path);

        Assert.Equal(ScoreWeights.Default.Booster.WinRate, loaded.Booster.WinRate);
        Assert.Equal(0.3, loaded.Booster.Kda.Weight);
    }

    [Fact]
    public void Min_games_below_one_is_raised_to_one()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "score-weights.json");
        File.WriteAllText(path, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "score-weights.json"))
            .Replace("\"minGames\": 5", "\"minGames\": 0", StringComparison.Ordinal));

        Assert.Equal(1, ScoreWeights.Load(path).MinGames);
    }

    [Fact]
    public void Edited_weight_is_used()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "score-weights.json");
        File.WriteAllText(path, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "score-weights.json"))
            .Replace("\"winRate\": { \"weight\": 0.45", "\"winRate\": { \"weight\": 0.5", StringComparison.Ordinal));

        Assert.Equal(0.5, ScoreWeights.Load(path).Booster.WinRate.Weight);
    }

    [Fact]
    public void NoisyOr_matches_formula()
    {
        Assert.Equal(70, NoisyOr.Combine([(0.45, 1), (0.45, 1)]));
        Assert.Equal(0, NoisyOr.Combine([]));
        Assert.Equal(45, NoisyOr.Combine([(0.45, 5)]));
        Assert.Equal(0, NoisyOr.Combine([(0.45, -1)]));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(0, null)]
    [InlineData(15, "rank.herald")]
    [InlineData(54, "rank.legend")]
    [InlineData(80, "rank.immortal")]
    [InlineData(95, null)]
    public void Rank_tier_maps_to_medal_key(int? tier, string? key) =>
        Assert.Equal(key, RankTiers.MedalKey(tier));
}
