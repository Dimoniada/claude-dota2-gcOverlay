using GcOverlay.Core.Scoring;

namespace GcOverlay.Core.Tests.Scoring;

public class RankTiersTests
{
    [Theory]
    [InlineData(11, 0, 153, 80)]
    [InlineData(15, 616, 769, 690)]
    [InlineData(21, 770, 923, 850)]
    [InlineData(54, 3542, 3695, 3620)]
    [InlineData(65, 4466, 4619, 4540)]
    [InlineData(71, 4620, 4819, 4720)]
    [InlineData(75, 5420, 5619, 5520)]
    public void Ranked_medal_gives_an_mmr_range_and_its_rounded_middle(int tier, int low, int high, int middle)
    {
        var estimate = RankTiers.Estimate(tier);

        Assert.NotNull(estimate);
        Assert.Equal(low, estimate.Low);
        Assert.Equal(high, estimate.High);
        Assert.Equal(middle, estimate.Middle);
    }

    [Fact]
    public void Immortal_has_no_upper_bound()
    {
        var estimate = RankTiers.Estimate(80);

        Assert.NotNull(estimate);
        Assert.Equal(5620, estimate.Low);
        Assert.Null(estimate.High);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(56)]
    [InlineData(81)]
    [InlineData(90)]
    public void Unranked_or_unknown_tier_gives_no_estimate(int? tier) => Assert.Null(RankTiers.Estimate(tier));

    [Theory]
    [InlineData(54, "rank_icon_5.png", "rank_star_4.png")]
    [InlineData(80, "rank_icon_8.png", null)]
    [InlineData(null, "rank_icon_0.png", null)]
    [InlineData(56, "rank_icon_0.png", null)]
    public void Medal_images_follow_the_tier_and_stars(int? tier, string icon, string? star)
    {
        Assert.Equal(icon, RankTiers.IconName(tier, null));
        Assert.Equal(star, RankTiers.StarName(tier));
    }

    [Theory]
    [InlineData(1, "rank_icon_8c.png")]
    [InlineData(10, "rank_icon_8c.png")]
    [InlineData(11, "rank_icon_8b.png")]
    [InlineData(100, "rank_icon_8b.png")]
    [InlineData(101, "rank_icon_8.png")]
    public void Top_immortals_get_the_top_medals(int place, string icon) => Assert.Equal(icon, RankTiers.IconName(80, place));
}
