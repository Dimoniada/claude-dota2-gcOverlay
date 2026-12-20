using GcOverlay.Core.Dota;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Dota;

public class ServerIdWatcherTests
{
    private static string Lobby(string connect) =>
        $"\"lobby\"\n{{\n\t\"timestamp\"\t\"1\"\n\t\"connect\"\t\"={connect}\"\n}}\n";

    [Fact]
    public void Watcher_returns_server_from_reconnect_file()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "lobby.txt");
        File.WriteAllText(path, Lobby("[A:1:123:1]"));

        var watcher = new ServerIdWatcher(path, console: null);

        Assert.Equal(90071996842377339UL, watcher.Poll());
        Assert.Equal(90071996842377339UL, watcher.Poll());
    }

    [Fact]
    public void Watcher_picks_up_rewritten_file()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "lobby.txt");
        File.WriteAllText(path, Lobby("[A:1:123:1]"));
        var watcher = new ServerIdWatcher(path, console: null);
        watcher.Poll();

        File.WriteAllText(path, Lobby("[A:1:124:1]"));
        File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddMinutes(1));

        Assert.Equal(90071996842377340UL, watcher.Poll());
    }

    [Fact]
    public void Watcher_falls_back_to_console_line()
    {
        using var temp = new TempDirectory();
        var log = Path.Combine(temp.Path, "console.log");
        File.WriteAllText(log, "");
        var watcher = new ServerIdWatcher(Path.Combine(temp.Path, "missing.txt"), new ConsoleLogTailer(log));
        File.AppendAllText(log, "connecting to MatchID 8000000001 at ServerID [A:1:123:1]\n");

        Assert.Equal(90071996842377339UL, watcher.Poll());
    }

    [Fact]
    public void Watcher_without_sources_returns_null() =>
        Assert.Null(new ServerIdWatcher(null, null).Poll());
}
