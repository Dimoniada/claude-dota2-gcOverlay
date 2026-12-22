using GcOverlay.Core.Dota;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Dota;

public class DotaInstallLocatorTests
{
    private sealed class FakeRegistry(string? steamPath) : IRegistryReader
    {
        public string? ReadSteamPath() => steamPath;

        public uint? ReadActiveUserAccountId() => null;
    }

    private static string VdfEscape(string path) => path.Replace("\\", "\\\\");

    private static void WriteLibraryFolders(string steamDir, string lib0, string lib1)
    {
        Directory.CreateDirectory(Path.Combine(steamDir, "steamapps"));
        File.WriteAllText(Path.Combine(steamDir, "steamapps", "libraryfolders.vdf"), $$"""
            "libraryfolders"
            {
            	"0"
            	{
            		"path"		"{{VdfEscape(lib0)}}"
            		"apps"
            		{
            			"228980"		"1"
            		}
            	}
            	"1"
            	{
            		"path"		"{{VdfEscape(lib1)}}"
            		"apps"
            		{
            			"570"		"2"
            		}
            	}
            }
            """);
    }

    [Fact]
    public void Finds_dota_in_second_library()
    {
        using var temp = new TempDirectory();
        var steamDir = temp.Combine("Steam");
        var lib1 = temp.Combine("Steam Library 2");
        var dota = Path.Combine(lib1, "steamapps", "common", "dota 2 beta");
        Directory.CreateDirectory(dota);
        WriteLibraryFolders(steamDir, steamDir, lib1);
        var locator = new DotaInstallLocator(new FakeRegistry(steamDir.Replace('\\', '/')));

        Assert.Equal(Path.GetFullPath(dota), locator.FindDotaFolder());
    }

    [Fact]
    public void Returns_null_when_registry_has_no_steam()
    {
        var locator = new DotaInstallLocator(new FakeRegistry(null));

        Assert.Null(locator.FindDotaFolder());
    }

    [Fact]
    public void Returns_null_when_libraryfolders_missing()
    {
        using var temp = new TempDirectory();
        var locator = new DotaInstallLocator(new FakeRegistry(temp.Path));

        Assert.Null(locator.FindDotaFolder());
    }

    [Fact]
    public void Returns_null_when_listed_folder_does_not_exist()
    {
        using var temp = new TempDirectory();
        var steamDir = temp.Combine("Steam");
        WriteLibraryFolders(steamDir, steamDir, temp.Combine("Missing Library"));
        var locator = new DotaInstallLocator(new FakeRegistry(steamDir));

        Assert.Null(locator.FindDotaFolder());
    }

    [Fact]
    public void Folder_chosen_by_hand_wins_while_dota_is_there()
    {
        using var temp = new TempDirectory();
        var chosen = temp.Combine("My Dota");
        Directory.CreateDirectory(Path.Combine(chosen, "game", "dota"));

        Assert.Equal(chosen, new DotaInstallLocator(new FakeRegistry(null)).Resolve(chosen));
    }

    [Fact]
    public void Folder_chosen_by_hand_is_ignored_once_dota_moved_away()
    {
        using var temp = new TempDirectory();
        var steamDir = temp.Combine("Steam");
        var library = temp.Combine("New Library");
        var moved = Path.Combine(library, "steamapps", "common", "dota 2 beta");
        Directory.CreateDirectory(moved);
        WriteLibraryFolders(steamDir, steamDir, library);
        var locator = new DotaInstallLocator(new FakeRegistry(steamDir));

        Assert.Equal(Path.GetFullPath(moved), locator.Resolve(temp.Combine("Old place")));
        Assert.Equal(Path.GetFullPath(moved), locator.Resolve(null));
    }
}
