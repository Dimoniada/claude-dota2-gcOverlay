using System.Globalization;
using GcOverlay.Core.Steam;

namespace GcOverlay.Core.Dota;

public sealed record ReconnectInfo(ulong ServerSteamId, long Timestamp);

public static class ReconnectFile
{
    public static string PathFor(string steamFolder, uint accountId) => Path.Combine(
        steamFolder, "userdata", accountId.ToString(CultureInfo.InvariantCulture), "570", "remote", "scripts",
        "dota_local_disk_lobby_data.txt");

    public static ReconnectInfo? TryRead(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            var root = VdfParser.Parse(reader.ReadToEnd());
            if (!root.Children.TryGetValue("lobby", out var lobby)
                || !lobby.Children.TryGetValue("connect", out var connect)
                || !SteamIds.TryParseBracketed(connect.Value?.TrimStart('='), out var serverId))
            {
                return null;
            }

            var timestamp = lobby.Children.TryGetValue("timestamp", out var t)
                && long.TryParse(t.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var ts) ? ts : 0;
            return new ReconnectInfo(serverId, timestamp);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
        {
            return null;
        }
    }
}
