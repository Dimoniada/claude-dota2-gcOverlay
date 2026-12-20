using System.Text;

namespace GcOverlay.Core.Gsi;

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

    public static string Install(string dotaFolder, GsiConfig config)
    {
        var folder = ConfigFolder(dotaFolder);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, FileName);
        File.WriteAllText(path, BuildContent(config), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }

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
