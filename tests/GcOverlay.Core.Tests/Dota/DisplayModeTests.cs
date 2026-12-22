using GcOverlay.Core.Dota;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Dota;

public class DisplayModeTests
{
    private static string WriteVideo(TempDirectory temp, string fullscreen, string coop, string noBorder)
    {
        var folder = Path.Combine(temp.Path, "userdata", "1001", "570", "local", "cfg");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "video.txt"),
            "\"video.cfg\"\n{\n\t\"Version\"\t\t\"0\"\n\t\"setting.defaultres\"\t\t\"2560\"\n"
            + $"\t\"setting.fullscreen\"\t\t\"{fullscreen}\"\n\t\"setting.coop_fullscreen\"\t\t\"{coop}\"\n"
            + $"\t\"setting.nowindowborder\"\t\t\"{noBorder}\"\n\t\"setting.r_fullscreen_gamma\"\t\t\"2.2\"\n}}\n");
        return temp.Path;
    }

    [Theory]
    [InlineData("1", "0", "0", DisplayMode.ExclusiveFullscreen)]
    [InlineData("0", "0", "1", DisplayMode.Borderless)]
    [InlineData("0", "0", "0", DisplayMode.Windowed)]
    [InlineData("1", "1", "0", DisplayMode.Unknown)]
    public void Reads_the_mode_dota2_saved(string fullscreen, string coop, string noBorder, DisplayMode expected)
    {
        using var temp = new TempDirectory();

        Assert.Equal(expected, DotaDisplayMode.Read(WriteVideo(temp, fullscreen, coop, noBorder), 1001u));
    }

    [Fact]
    public void Missing_or_broken_file_is_unknown()
    {
        using var temp = new TempDirectory();
        Assert.Equal(DisplayMode.Unknown, DotaDisplayMode.Read(temp.Path, 1001u));

        var folder = Path.Combine(temp.Path, "userdata", "1001", "570", "local", "cfg");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "video.txt"), "\"video.cfg\"\n{\n\t\"setting.fullscreen\"");
        Assert.Equal(DisplayMode.Unknown, DotaDisplayMode.Read(temp.Path, 1001u));
    }
}
