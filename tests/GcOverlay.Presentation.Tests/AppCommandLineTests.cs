namespace GcOverlay.Presentation.Tests;

public class AppCommandLineTests
{
    [Fact]
    public void Command_line_parses_flags()
    {
        Assert.Equal(new AppCommandLine(Autostart: true, RemoveFeed: false), AppCommandLine.Parse(["--autostart"]));
        Assert.Equal(new AppCommandLine(Autostart: false, RemoveFeed: true), AppCommandLine.Parse(["--REMOVE-FEED"]));
        Assert.Equal(new AppCommandLine(Autostart: false, RemoveFeed: false), AppCommandLine.Parse([]));
    }

    [Fact]
    public void Command_line_ignores_unknown() =>
        Assert.Equal(new AppCommandLine(Autostart: true, RemoveFeed: false), AppCommandLine.Parse(["--what", "--autostart", "x"]));
}
