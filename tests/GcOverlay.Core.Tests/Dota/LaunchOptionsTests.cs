using GcOverlay.Core.Dota;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Dota;

public class LaunchOptionsTests
{
    private static string WriteConfig(TempDirectory temp, string launchOptions)
    {
        var folder = Path.Combine(temp.Path, "userdata", "1001", "config");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "localconfig.vdf"),
            "\"UserLocalConfigStore\"\n{\n\t\"Software\"\n\t{\n\t\t\"Valve\"\n\t\t{\n\t\t\t\"Steam\"\n\t\t\t{\n\t\t\t\t\"apps\"\n\t\t\t\t{\n"
            + "\t\t\t\t\t\"570\"\n\t\t\t\t\t{\n\t\t\t\t\t\t\"LaunchOptions\"\t\t\"" + launchOptions + "\"\n\t\t\t\t\t}\n"
            + "\t\t\t\t}\n\t\t\t}\n\t\t}\n\t}\n}\n");
        return temp.Path;
    }

    [Fact]
    public void LaunchOptions_detects_condebug()
    {
        using var temp = new TempDirectory();

        Assert.True(LaunchOptions.HasCondebug(WriteConfig(temp, "-novid -condebug"), 1001u));
    }

    [Fact]
    public void LaunchOptions_false_without_flag()
    {
        using var temp = new TempDirectory();

        Assert.False(LaunchOptions.HasCondebug(WriteConfig(temp, "-novid -condebugx"), 1001u));
    }

    [Fact]
    public void LaunchOptions_null_when_file_missing()
    {
        using var temp = new TempDirectory();

        Assert.Null(LaunchOptions.HasCondebug(temp.Path, 1001u));
    }
}
