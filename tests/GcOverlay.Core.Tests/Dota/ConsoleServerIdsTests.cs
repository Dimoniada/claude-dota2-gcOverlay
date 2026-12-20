using GcOverlay.Core.Dota;

namespace GcOverlay.Core.Tests.Dota;

public class ConsoleServerIdsTests
{
    [Fact]
    public void ConsoleServerIds_finds_own_match_line() =>
        Assert.Equal(
            90071996842377339UL,
            ConsoleServerIds.FindIn("LOBBY STATE RUN: lobby 1: Player AccountID 1001 connecting to MatchID 8000000001 at ServerID [A:1:123:1] =[A:1:123:1]"));

    [Fact]
    public void ConsoleServerIds_finds_spectate_line() =>
        Assert.Equal(
            90071996842377339UL,
            ConsoleServerIds.FindIn("StartWatchingGame request SteamID: [A:1:123:1], watching SteamID: [I:0:0]"));

    [Theory]
    [InlineData("")]
    [InlineData("unrelated line")]
    [InlineData("Some other text [A:1:123:1]")]
    [InlineData("connecting to MatchID 1 at ServerID [U:1:22202]")]
    public void ConsoleServerIds_ignores_other_lines(string line) =>
        Assert.Null(ConsoleServerIds.FindIn(line));
}
