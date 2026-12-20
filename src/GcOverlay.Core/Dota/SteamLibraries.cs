namespace GcOverlay.Core.Dota;

/// <summary>Reads Steam's libraryfolders.vdf structure.</summary>
public static class SteamLibraries
{
    /// <summary>Paths of the Steam libraries whose "apps" block lists <paramref name="appId"/>.</summary>
    public static IReadOnlyList<string> FindLibrariesWithApp(VdfNode root, string appId)
    {
        if (!root.Children.TryGetValue("libraryfolders", out var folders))
        {
            return [];
        }

        var result = new List<string>();
        foreach (var library in folders.Children.Values)
        {
            if (library.Children.TryGetValue("path", out var path)
                && !string.IsNullOrWhiteSpace(path.Value)
                && library.Children.TryGetValue("apps", out var apps)
                && apps.Children.ContainsKey(appId))
            {
                result.Add(path.Value);
            }
        }

        return result;
    }
}
