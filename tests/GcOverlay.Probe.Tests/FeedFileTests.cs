using GcOverlay.Core.Gsi;
using GcOverlay.Probe;

namespace GcOverlay.Probe.Tests;

public class FeedFileTests : IDisposable
{
    private readonly string _dota = Path.Combine(Path.GetTempPath(), "gco-feedfile-" + Guid.NewGuid().ToString("N"));

    public FeedFileTests() => Directory.CreateDirectory(_dota);

    public void Dispose() => Directory.Delete(_dota, recursive: true);

    [Fact]
    public void TryInstall_returns_path_on_success()
    {
        Assert.True(FeedFile.TryInstall(_dota, new GsiConfig(52790, "t"), out var path, out var error));

        Assert.EndsWith(GsiConfigWriter.FileName, path);
        Assert.Null(error);
    }

    [Fact]
    public void TryInstall_reports_plain_message_when_folder_cannot_be_written()
    {
        // A file named "game" where Dota's "game" folder should be makes creating the folder fail.
        File.WriteAllText(Path.Combine(_dota, "game"), "blocks the folder");

        Assert.False(FeedFile.TryInstall(_dota, new GsiConfig(52790, "t"), out var path, out var error));

        Assert.Null(path);
        Assert.StartsWith("Can't write the game data feed file into Dota's folder:", error);
    }
}
