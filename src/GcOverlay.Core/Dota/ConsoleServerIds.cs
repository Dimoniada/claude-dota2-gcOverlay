using System.Text.RegularExpressions;
using GcOverlay.Core.Steam;

namespace GcOverlay.Core.Dota;

public static partial class ConsoleServerIds
{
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
