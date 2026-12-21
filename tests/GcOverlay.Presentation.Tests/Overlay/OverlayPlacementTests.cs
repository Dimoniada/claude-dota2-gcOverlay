using GcOverlay.Presentation.Overlay;

namespace GcOverlay.Presentation.Tests.Overlay;

public class OverlayPlacementTests
{
    private static readonly ScreenRect FullHd = new(0, 0, 1920, 1040);
    private static readonly ScreenRect SecondMonitor = new(1920, 0, 2560, 1400);

    [Fact]
    public void Default_is_centered_at_13_percent_with_the_given_width()
    {
        var rect = OverlayPlacement.Default(FullHd, OverlayPlacement.BaseWidth);

        Assert.Equal(660, rect.Width, 3);
        Assert.Equal((1920 - 660) / 2.0, rect.X, 3);
        Assert.Equal(135.2, rect.Y, 3);
    }

    [Fact]
    public void Default_follows_the_monitor_it_is_on()
    {
        var rect = OverlayPlacement.Default(SecondMonitor, 990);

        Assert.Equal(1920 + ((2560 - 990) / 2.0), rect.X, 3);
        Assert.Equal(0.13 * 1400, rect.Y, 3);
    }

    [Fact]
    public void Overlay_is_as_wide_as_the_options_window()
    {
        Assert.Equal(660, OverlayPlacement.BaseWidth);
    }

    [Fact]
    public void Wide_overlay_is_capped_to_the_work_area()
    {
        var rect = OverlayPlacement.Default(new ScreenRect(0, 0, 1000, 800), 5000);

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
    public void Saved_window_spot_is_kept_inside_the_work_area()
    {
        var size = new ScreenSize(990, 540);

        Assert.Equal(new ScreenPoint(300, 200), OverlayPlacement.KeepOnScreen(FullHd, new ScreenPoint(300, 200), size));
        Assert.Equal(new ScreenPoint(1920 - 990, 1040 - 540), OverlayPlacement.KeepOnScreen(FullHd, new ScreenPoint(5000, 3000), size));
        Assert.Equal(new ScreenPoint(0, 0), OverlayPlacement.KeepOnScreen(FullHd, new ScreenPoint(-800, -50), size));
    }

    [Fact]
    public void First_options_open_centers_overlay_and_options_as_one_group()
    {
        var screen = new ScreenRect(0, 0, 2560, 1368);

        var group = OverlayPlacement.CenteredStack(screen, new ScreenSize(990, 639), new ScreenSize(990, 542), gap: 16);

        Assert.Equal((new ScreenPoint(785, 85.5), new ScreenPoint(785, 85.5 + 639 + 16)), group);
    }

    [Fact]
    public void Centered_group_follows_the_monitor_it_is_on()
    {
        var group = OverlayPlacement.CenteredStack(SecondMonitor, new ScreenSize(1000, 600), new ScreenSize(800, 500), gap: 20);

        Assert.Equal((new ScreenPoint(1920 + 780, 140), new ScreenPoint(1920 + 880, 760)), group);
    }

    [Fact]
    public void Group_too_tall_for_the_screen_gives_no_spot()
    {
        Assert.Null(OverlayPlacement.CenteredStack(FullHd, new ScreenSize(990, 639), new ScreenSize(990, 542), gap: 16));
    }

    [Fact]
    public void Beside_prefers_the_right_side()
    {
        var spot = OverlayPlacement.Beside(new ScreenRect(800, 180, 950, 630), new ScreenSize(960, 550), SecondMonitor, gap: 16);

        Assert.Equal(new ScreenPoint(1766, 180), spot);
    }

    [Fact]
    public void Beside_uses_the_left_side_when_the_right_is_full()
    {
        var spot = OverlayPlacement.Beside(new ScreenRect(1200, 100, 600, 500), new ScreenSize(500, 300), FullHd, gap: 16);

        Assert.Equal(new ScreenPoint(684, 100), spot);
    }

    [Fact]
    public void Beside_goes_below_and_stays_on_screen_when_no_side_fits()
    {
        var spot = OverlayPlacement.Beside(new ScreenRect(605, 135, 710, 600), new ScreenSize(640, 365), FullHd, gap: 16);

        Assert.Equal(1040 - 365, spot.Y);
        Assert.Equal((1920 - 640) / 2.0, spot.X);
    }

    [Fact]
    public void Saved_fractions_stay_between_0_and_1()
    {
        var (left, top) = OverlayPlacement.ToSaved(FullHd, new ScreenPoint(-50, 5000));

        Assert.Equal(0, left);
        Assert.Equal(1, top);
    }

    [Fact]
    public void Full_screen_dota_lets_the_overlay_use_the_whole_screen()
    {
        var monitor = new ScreenRect(0, 0, 1920, 1080);

        Assert.Equal(monitor, OverlayPlacement.UsableArea(FullHd, monitor, dota: monitor));
    }

    [Fact]
    public void Windowed_or_missing_dota_keeps_the_taskbar_free()
    {
        var monitor = new ScreenRect(0, 0, 1920, 1080);

        Assert.Equal(FullHd, OverlayPlacement.UsableArea(FullHd, monitor, dota: new ScreenRect(200, 100, 1280, 720)));
        Assert.Equal(FullHd, OverlayPlacement.UsableArea(FullHd, monitor, dota: null));
        Assert.Equal(FullHd, OverlayPlacement.UsableArea(FullHd, monitor, dota: new ScreenRect(-32000, -32000, 160, 28)));
    }

    [Fact]
    public void Dota_window_reaching_into_the_taskbar_area_is_usable_but_not_past_the_screen()
    {
        var monitor = new ScreenRect(0, 0, 1920, 1080);

        Assert.Equal(new ScreenRect(0, 0, 1920, 1080), OverlayPlacement.UsableArea(FullHd, monitor, dota: new ScreenRect(-8, 100, 1936, 1100)));
    }
}
