using System.Text;
using GcOverlay.Core.Dota;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Dota;

public class ConsoleLogTailerTests
{
    private static void Append(string path, string text) => File.AppendAllText(path, text);

    [Fact]
    public void Returns_appended_lines()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("console.log");
        File.WriteAllText(path, "");
        var tailer = new ConsoleLogTailer(path);

        Append(path, "first\r\nsecond\n");

        Assert.Equal(["first", "second"], tailer.ReadNewLines());
        Assert.Empty(tailer.ReadNewLines());
    }

    [Fact]
    public void Holds_partial_line_until_newline()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("console.log");
        File.WriteAllText(path, "");
        var tailer = new ConsoleLogTailer(path);

        Append(path, "abc");
        Assert.Empty(tailer.ReadNewLines());

        Append(path, "def\n");
        Assert.Equal(["abcdef"], tailer.ReadNewLines());
    }

    [Fact]
    public void Restarts_after_truncation()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("console.log");
        File.WriteAllText(path, "");
        var tailer = new ConsoleLogTailer(path);
        Append(path, "aaaaaaaa\nbbbbbbbb\n");
        tailer.ReadNewLines();

        File.WriteAllText(path, "c\n");

        Assert.Equal(["c"], tailer.ReadNewLines());
    }

    [Fact]
    public void Missing_file_returns_empty_then_reads_when_created()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("console.log");
        var tailer = new ConsoleLogTailer(path);

        Assert.Empty(tailer.ReadNewLines());

        File.WriteAllText(path, "created later\n");
        Assert.Equal(["created later"], tailer.ReadNewLines());
    }

    [Fact]
    public void Reads_while_another_writer_holds_file_open()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("console.log");
        using var writer = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        var tailer = new ConsoleLogTailer(path);

        writer.Write(Encoding.UTF8.GetBytes("Connecting to [A:1:123:1]\n"));
        writer.Flush();

        Assert.Equal(["Connecting to [A:1:123:1]"], tailer.ReadNewLines());
    }

    [Fact]
    public void StartAtEnd_skips_existing_content()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("console.log");
        File.WriteAllText(path, "old session\n");
        var fromEnd = new ConsoleLogTailer(path, startAtEnd: true);
        var fromStart = new ConsoleLogTailer(path, startAtEnd: false);

        Append(path, "new line\n");

        Assert.Equal(["new line"], fromEnd.ReadNewLines());
        Assert.Equal(["old session", "new line"], fromStart.ReadNewLines());
    }

    [Fact]
    public void DefaultPath_points_into_game_dota()
    {
        Assert.Equal(@"C:\Dota\game\dota\console.log", ConsoleLogTailer.DefaultPath(@"C:\Dota"));
    }
}
