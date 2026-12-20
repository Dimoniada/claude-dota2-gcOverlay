using System.Text;

namespace GcOverlay.Core.Gsi;

/// <summary>Writes and removes the Dota 2 Game State Integration config file.</summary>
public static class GsiConfigWriter
{
    public const string FileName = "gamestate_integration_gcoverlay.cfg";

    public static string BuildContent(GsiConfig config)
    {
        string[] lines =
        [
            "\"gcOverlay\"",
            "{",
            $"\t\"uri\"\t\t\"http://127.0.0.1:{config.Port}/\"",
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
            $"\t\t\"token\"\t\t\"{config.Token}\"",
            "\t}",
            "}",
            "",
        ];
        return string.Join("\r\n", lines);
    }

    /// <summary>Writes the config into Dota's gamestate_integration folder (created if missing). Returns the file path.</summary>
    public static string Install(string dotaFolder, GsiConfig config)
    {
        var folder = ConfigFolder(dotaFolder);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, FileName);
        File.WriteAllText(path, BuildContent(config), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }

    /// <summary>
    /// The token of an already installed config, or null when there is none or it can't be read.
    /// Reusing it means a Dota that is already running keeps sending payloads we accept.
    /// </summary>
    public static string? TryReadToken(string dotaFolder)
    {
        var path = Path.Combine(ConfigFolder(dotaFolder), FileName);
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var root = Dota.VdfParser.Parse(File.ReadAllText(path));
            return root.Children.TryGetValue("gcOverlay", out var config)
                   && config.Children.TryGetValue("auth", out var auth)
                   && auth.Children.TryGetValue("token", out var token)
                   && !string.IsNullOrWhiteSpace(token.Value)
                ? token.Value
                : null;
        }
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Deletes the config file. Returns false when there was none.</summary>
    public static bool Remove(string dotaFolder)
    {
        var path = Path.Combine(ConfigFolder(dotaFolder), FileName);
        if (!File.Exists(path))
        {
            return false;
        }

        File.Delete(path);
        return true;
    }

    private static string ConfigFolder(string dotaFolder) =>
        Path.Combine(dotaFolder, "game", "dota", "cfg", "gamestate_integration");
}
