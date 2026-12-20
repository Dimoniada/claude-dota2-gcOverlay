using GcOverlay.Core.Dota;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Dota;

public class ReconnectFileTests
{
    internal const string Sample = "\"lobby\"\n{\n\t\"version\"\t\t\"1\"\n\t\"timestamp\"\t\t\"1797760000\"\n\t\"connect\"\t\t\"=[A:1:123:1]\"\n}\n";

    [Fact]
    public void ReconnectFile_reads_server_and_timestamp()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "lobby.txt");
        File.WriteAllText(path, Sample);

        var info = ReconnectFile.TryRead(path);

        Assert.Equal(new ReconnectInfo(90071996842377339UL, 1797760000L), info);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\"lobby\" { \"connect\" ")]
    [InlineData("\"lobby\" { \"connect\" \"=[X:1:2]\" }")]
    [InlineData("\"other\" { \"connect\" \"=[A:1:123:1]\" }")]
    public void ReconnectFile_returns_null_for_missing_malformed_or_bad_id(string? content)
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "lobby.txt");
        if (content is not null)
        {
            File.WriteAllText(path, content);
        }

        Assert.Null(ReconnectFile.TryRead(path));
    }

    [Fact]
    public void ReconnectFile_path_uses_account_folder() =>
        Assert.Equal(
            @"C:\Steam\userdata\1001\570\remote\scripts\dota_local_disk_lobby_data.txt",
            ReconnectFile.PathFor(@"C:\Steam", 1001u));
}
