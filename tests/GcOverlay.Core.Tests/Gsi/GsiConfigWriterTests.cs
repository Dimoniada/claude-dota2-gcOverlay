using GcOverlay.Core.Gsi;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Gsi;

public class GsiConfigWriterTests
{
    private static readonly string ExpectedContent = string.Join("\r\n",
        "\"gcOverlay\"",
        "{",
        "\t\"uri\"\t\t\"http://127.0.0.1:52790/\"",
        "\t\"timeout\"\t\"5.0\"",
        "\t\"buffer\"\t\"0.1\"",
        "\t\"throttle\"\t\"0.5\"",
        "\t\"heartbeat\"\t\"30.0\"",
        "\t\"data\"",
        "\t{",
        "\t\t\"provider\"\t\"1\"",
        "\t\t\"map\"\t\t\"1\"",
        "\t\t\"player\"\t\"1\"",
        "\t\t\"hero\"\t\t\"1\"",
        "\t\t\"draft\"\t\t\"1\"",
        "\t\t\"abilities\"\t\"0\"",
        "\t\t\"items\"\t\t\"0\"",
        "\t\t\"wearables\"\t\"0\"",
        "\t}",
        "\t\"auth\"",
        "\t{",
        "\t\t\"token\"\t\t\"abc\"",
        "\t}",
        "}",
        "");

    private static string ConfigFolder(string dota) =>
        Path.Combine(dota, "game", "dota", "cfg", "gamestate_integration");

    [Fact]
    public void BuildContent_matches_exact_format() =>
        Assert.Equal(ExpectedContent, GsiConfigWriter.BuildContent(new GsiConfig(52790, "abc")));

    [Fact]
    public void Install_creates_missing_folder_and_writes_file()
    {
        using var temp = new TempDirectory();
        var config = new GsiConfig(52790, "abc");

        var path = GsiConfigWriter.Install(temp.Path, config);

        Assert.EndsWith(@"game\dota\cfg\gamestate_integration\gamestate_integration_gcoverlay.cfg", path);
        Assert.Equal(GsiConfigWriter.BuildContent(config), File.ReadAllText(path));
    }

    [Fact]
    public void Install_overwrites_existing_file()
    {
        using var temp = new TempDirectory();
        Directory.CreateDirectory(ConfigFolder(temp.Path));
        File.WriteAllText(Path.Combine(ConfigFolder(temp.Path), GsiConfigWriter.FileName), "old");

        var path = GsiConfigWriter.Install(temp.Path, new GsiConfig(52790, "new-token"));

        Assert.Contains("new-token", File.ReadAllText(path));
    }

    [Fact]
    public void Remove_deletes_file_and_returns_true()
    {
        using var temp = new TempDirectory();
        var path = GsiConfigWriter.Install(temp.Path, new GsiConfig(52790, "abc"));

        Assert.True(GsiConfigWriter.Remove(temp.Path));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Remove_returns_false_when_absent()
    {
        using var temp = new TempDirectory();

        Assert.False(GsiConfigWriter.Remove(temp.Path));
    }

    [Fact]
    public void TryReadToken_returns_token_of_installed_config()
    {
        using var temp = new TempDirectory();
        GsiConfigWriter.Install(temp.Path, new GsiConfig(52790, "0123456789abcdef0123456789abcdef"));

        Assert.Equal("0123456789abcdef0123456789abcdef", GsiConfigWriter.TryReadToken(temp.Path));
    }

    [Fact]
    public void TryReadToken_returns_null_when_absent()
    {
        using var temp = new TempDirectory();

        Assert.Null(GsiConfigWriter.TryReadToken(temp.Path));
    }

    [Fact]
    public void TryReadToken_returns_null_for_garbled_file()
    {
        using var temp = new TempDirectory();
        Directory.CreateDirectory(ConfigFolder(temp.Path));
        File.WriteAllText(Path.Combine(ConfigFolder(temp.Path), GsiConfigWriter.FileName), "\"gcOverlay\" { \"auth\" {");

        Assert.Null(GsiConfigWriter.TryReadToken(temp.Path));
    }

    [Fact]
    public void CreateNew_makes_32_hex_token_that_differs_each_call()
    {
        var first = GsiConfig.CreateNew();
        var second = GsiConfig.CreateNew();

        Assert.Matches("^[0-9a-f]{32}$", first.Token);
        Assert.NotEqual(first.Token, second.Token);
        Assert.Equal(GsiConfig.DefaultPort, first.Port);
    }
}
