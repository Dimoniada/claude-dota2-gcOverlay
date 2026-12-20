using System.Globalization;

namespace GcOverlay.Core.Stats;

/// <summary>Profile and match links (design 6.2). Brand names stay as they are; they aren't translated.</summary>
public static class SiteLinks
{
    public static string SteamProfile(ulong steamId64) => $"https://steamcommunity.com/profiles/{Number(steamId64)}";

    public static string DotabuffPlayer(uint accountId) => $"https://www.dotabuff.com/players/{Number(accountId)}";

    public static string OpenDotaPlayer(uint accountId) => $"https://www.opendota.com/players/{Number(accountId)}";

    public static string Match(HistorySite site, ulong matchId) => site switch
    {
        HistorySite.OpenDota => $"https://www.opendota.com/matches/{Number(matchId)}",
        HistorySite.Stratz => $"https://stratz.com/matches/{Number(matchId)}",
        _ => $"https://www.dotabuff.com/matches/{Number(matchId)}",
    };

    public static string SiteName(HistorySite site) => site switch
    {
        HistorySite.OpenDota => "OpenDota",
        HistorySite.Stratz => "STRATZ",
        _ => "Dotabuff",
    };

    private static string Number(ulong value) => value.ToString(CultureInfo.InvariantCulture);
}
