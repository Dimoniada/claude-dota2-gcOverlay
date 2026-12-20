using GcOverlay.Presentation.Overlay;

namespace GcOverlay.Presentation.Tests.Overlay;

public class PerformanceScaleTests
{
    [Theory]
    [InlineData(0, "#B02A20")]
    [InlineData(30, "#E05252")]
    [InlineData(50, "#D4931F")]
    [InlineData(70, "#6FBF4A")]
    [InlineData(100, "#1FAE4B")]
    public void Anchor_values_get_their_exact_colors(int percent, string color) =>
        Assert.Equal(color, PerformanceScale.ColorOf(percent));

    [Fact]
    public void Values_between_anchors_blend_evenly()
    {
        // Halfway between 30% (#E05252) and 50% (#D4931F).
        Assert.Equal("#DA7339", PerformanceScale.ColorOf(40));
    }

    [Theory]
    [InlineData(-5, "#B02A20")]
    [InlineData(130, "#1FAE4B")]
    public void Values_outside_0_to_100_use_the_ends(int percent, string color) =>
        Assert.Equal(color, PerformanceScale.ColorOf(percent));

    [Fact]
    public void Unknown_performance_has_no_color() =>
        Assert.Null(PerformanceScale.ColorOf(null));
}
