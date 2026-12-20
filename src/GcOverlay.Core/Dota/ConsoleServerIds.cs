using System.Text.RegularExpressions;
using GcOverlay.Core.Steam;

namespace GcOverlay.Core.Dota;

/// <summary>Finds the game server's ID in the two console.log lines Dota writes when joining or spectating a match.</summary>
public static partial class ConsoleServerIds
{
    /// <summary>The server's SteamID64, or null when <paramref name="line"/> isn't one of those lines.</summary>
    public static ulong? FindIn(string line)
    {
        var match = ServerLine().Match(line);
        return match.Success && SteamIds.TryParseBracketed(match.Groups["id"].Value, out var id) ? id : null;
    }

    [GeneratedRegex(
        @"(?:connecting to MatchID \d+ at ServerID|StartWatchingGame request SteamID:)\s*(?<id>\[A:1:\d+:\d+\])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ServerLine();
}
