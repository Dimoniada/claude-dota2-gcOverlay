using System.Globalization;
using GcOverlay.Core.Steam;

namespace GcOverlay.Core.Dota;

/// <summary>The game server named in Dota's reconnect file, and when Dota wrote it.</summary>
public sealed record ReconnectInfo(ulong ServerSteamId, long Timestamp);

/// <summary>
/// Dota's reconnect file. Dota writes it the moment it joins a match, with the game server's ID,
/// so the app learns the server without the -condebug launch option (design 6.1).
/// </summary>
public static class ReconnectFile
{
    public static string PathFor(string steamFolder, uint accountId) => Path.Combine(
        steamFolder, "userdata", accountId.ToString(CultureInfo.InvariantCulture), "570", "remote", "scripts",
        "dota_local_disk_lobby_data.txt");

    /// <summary>The server and timestamp, or null for a missing, locked or malformed file. Never throws.</summary>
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
