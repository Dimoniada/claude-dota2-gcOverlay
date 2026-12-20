using System.Reflection;

namespace GcOverlay.Core;

/// <summary>Facts about this build.</summary>
public static class AppInfo
{
    /// <summary>The informational version without any "+commit" suffix, e.g. "1.0".</summary>
    public static string Version { get; } =
        (typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0")
        .Split('+')[0];

    /// <summary>The User-Agent sent to outside services.</summary>
    public static string UserAgent { get; } = $"gcOverlay/{Version}";

    /// <summary>The only official home and download page (design: proving a download is genuine).</summary>
    public const string ProjectUrl = "https://github.com/Dimoniada/claude-dota2-gcOverlay";

    public const string SteamKeyPage = "https://steamcommunity.com/dev/apikey";

    public const string StratzTokenPage = "https://stratz.com/api";

    public const string OpenDotaKeyPage = "https://www.opendota.com/api-keys";
}
