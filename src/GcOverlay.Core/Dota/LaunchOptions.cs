using System.Globalization;

namespace GcOverlay.Core.Dota;

/// <summary>Reads Dota's launch options from Steam's per-user localconfig.vdf (read-only, for display).</summary>
public static class LaunchOptions
{
    private static readonly string[] KeyPath = ["UserLocalConfigStore", "Software", "Valve", "Steam", "apps", "570", "LaunchOptions"];

    /// <summary>True when Dota's launch options contain -condebug; null when the file can't be read.</summary>
    public static bool? HasCondebug(string steamFolder, uint accountId)
    {
        var path = Path.Combine(steamFolder, "userdata", accountId.ToString(CultureInfo.InvariantCulture), "config", "localconfig.vdf");
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            var node = VdfParser.Parse(reader.ReadToEnd());
            foreach (var key in KeyPath)
            {
                if (!node.Children.TryGetValue(key, out var child))
                {
                    return false;
                }

                node = child;
            }

            return (node.Value ?? string.Empty)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Contains("-condebug", StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
        {
            return null;
        }
    }
}
