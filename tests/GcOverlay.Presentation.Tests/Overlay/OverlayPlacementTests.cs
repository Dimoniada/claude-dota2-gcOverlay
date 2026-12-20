using GcOverlay.Presentation.Overlay;

namespace GcOverlay.Presentation.Tests.Overlay;

public class OverlayPlacementTests
{
    private static readonly ScreenRect FullHd = new(0, 0, 1920, 1040);
    private static readonly ScreenRect SecondMonitor = new(1920, 0, 2560, 1400);

    [Fact]
    public void Default_is_centered_at_13_percent_and_37_percent_wide()
    {
        var rect = OverlayPlacement.Default(FullHd, scale: 1.0);

        Assert.Equal(710.4, rect.Width, 3);
        Assert.Equal((1920 - 710.4) / 2, rect.X, 3);
        Assert.Equal(135.2, rect.Y, 3);
    }

    [Fact]
    public void Default_follows_the_monitor_it_is_on()
    {
        var rect = OverlayPlacement.Default(SecondMonitor, scale: 1.0);

        Assert.Equal(1920 + ((2560 - (0.37 * 2560)) / 2), rect.X, 3);
        Assert.Equal(0.13 * 1400, rect.Y, 3);
    }

    [Fact]
    public void Scale_enlarges_default()
    {
        var rect = OverlayPlacement.Default(FullHd, scale: 1.5);

        Assert.Equal(710.4 * 1.5, rect.Width, 3);
        Assert.Equal((1920 - (710.4 * 1.5)) / 2, rect.X, 3);
    }

    [Fact]
    public void Wide_scale_is_capped_to_the_work_area()
    {
        var rect = OverlayPlacement.Default(new ScreenRect(0, 0, 1000, 800), scale: 5);

        Assert.Equal(1000, rect.Width, 3);
        Assert.Equal(0, rect.X, 3);
    }

    [Fact]
    public void Saved_position_round_trips()
    {
        var size = new ScreenSize(600, 400);
        var (left, top) = OverlayPlacement.ToSaved(SecondMonitor, new ScreenPoint(2200, 300));

        var rect = OverlayPlacement.FromSaved(SecondMonitor, left, top, size);

        Assert.Equal(2200, rect.X, 3);
        Assert.Equal(300, rect.Y, 3);
        Assert.Equal(600, rect.Width, 3);
    }

    [Fact]
    public void Saved_position_clamped_on_smaller_monitor()
    {
        var rect = OverlayPlacement.FromSaved(new ScreenRect(0, 0, 1280, 720), 0.95, 0.9, new ScreenSize(600, 400));

        Assert.Equal(1280 - 600, rect.X, 3);
        Assert.Equal(720 - 400, rect.Y, 3);
    }

    [Fact]
    public void Saved_fractions_stay_between_0_and_1()
    {
        var (left, top) = OverlayPlacement.ToSaved(FullHd, new ScreenPoint(-50, 5000));

        Assert.Equal(0, left);
        Assert.Equal(1, top);
    }
}
