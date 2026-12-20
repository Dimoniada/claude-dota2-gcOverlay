namespace GcOverlay.Core.Dota;

/// <summary>Finds the "dota 2 beta" folder through Steam's registry entry and libraryfolders.vdf.</summary>
public sealed class DotaInstallLocator(IRegistryReader registry)
{
    public const string DotaAppId = "570";

    /// <summary>Full path of the Dota 2 folder, or null when it can't be found.</summary>
    public string? FindDotaFolder()
    {
        var steamPath = registry.ReadSteamPath();
        if (string.IsNullOrWhiteSpace(steamPath))
        {
            return null;
        }

        var libraryFile = Path.Combine(Normalize(steamPath), "steamapps", "libraryfolders.vdf");
        if (!File.Exists(libraryFile))
        {
            return null;
        }

        VdfNode root;
        try
        {
            root = VdfParser.Parse(File.ReadAllText(libraryFile));
        }
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException)
        {
            return null;
        }

        foreach (var library in SteamLibraries.FindLibrariesWithApp(root, DotaAppId))
        {
            var candidate = Path.Combine(Normalize(library), "steamapps", "common", "dota 2 beta");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static string Normalize(string path) => Path.GetFullPath(path.Replace('/', '\\'));
}
