using GcOverlay.Core.Stats.OpenDota;

namespace GcOverlay.Core.Tests.Stats;

public class HeroBenchmarksTests
{
    private static HeroBenchmarks Hero53() =>
        HeroBenchmarks.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "opendota", "benchmarks-hero-53.json")))!;

    [Fact]
    public void Benchmarks_interpolate_between_points()
    {
        // Hero 53 GPM: 0.5 -> 551, 0.6 -> 601.
        Assert.Equal(0.55, Hero53().PercentileOf("gold_per_min", 576)!.Value, 6);
        Assert.Equal(0.5, Hero53().PercentileOf("gold_per_min", 551)!.Value, 6);
    }

    [Fact]
    public void Benchmarks_clamp_outside_table()
    {
        var table = Hero53();

        Assert.Equal(0.99, table.PercentileOf("gold_per_min", 5000)!.Value, 6);
        Assert.Equal(0.0, table.PercentileOf("gold_per_min", 0)!.Value, 6);
        Assert.Equal(0.05, table.PercentileOf("gold_per_min", 186.5)!.Value, 6);
    }

    [Fact]
    public void Unknown_metric_returns_null() =>
        Assert.Null(Hero53().PercentileOf("tower_damage_per_minute_typo", 10));

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{\"hero_id\":1}")]
    [InlineData("{\"result\":{\"gold_per_min\":\"oops\"}}")]
    public void Unreadable_table_gives_null_or_empty(string json)
    {
        var table = HeroBenchmarks.Parse(json);

        Assert.True(table is null || table.PercentileOf("gold_per_min", 500) is null);
    }
}
