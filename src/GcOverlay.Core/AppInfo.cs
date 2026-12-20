using System.Reflection;

namespace GcOverlay.Core;

public static class AppInfo
{
    public static string Version { get; } =
        (typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0")
        .Split('+')[0];

    public static string UserAgent { get; } = $"gcOverlay/{Version}";

    public const string ProjectUrl = "https://github.com/Dimoniada/claude-dota2-gcOverlay";

    public const string SteamKeyPage = "https://steamcommunity.com/dev/apikey";

    public const string StratzTokenPage = "https://stratz.com/api";

    public const string OpenDotaKeyPage = "https://www.opendota.com/api-keys";
}
