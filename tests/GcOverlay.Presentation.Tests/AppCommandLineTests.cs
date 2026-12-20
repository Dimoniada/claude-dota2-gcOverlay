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
    public void Updated_start_is_quiet_and_says_so()
    {
        var command = AppCommandLine.Parse(["--updated"]);

        Assert.True(command.Updated);
        Assert.False(command.ShowOptions);
        Assert.True(AppCommandLine.Parse([]).ShowOptions);
        Assert.False(AppCommandLine.Parse(["--autostart"]).ShowOptions);
    }

    [Fact]
    public void Command_line_ignores_unknown() =>
        Assert.Equal(new AppCommandLine(Autostart: true, RemoveFeed: false), AppCommandLine.Parse(["--what", "--autostart", "x"]));
}
